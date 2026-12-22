// 游戏流程控制器：屏幕状态机 + 固定步长推进规则层。
// 规则层（Assets/Scripts/Core）只被它调用；表现层的 RoomView / PlayerView / LightMask / 各个 UI
// 只读这里的状态、订阅这里的事件，不直接改规则状态。

using System;
using System.Collections.Generic;
using JingDeng.Core;
using UnityEngine;
using TripRules = JingDeng.Core.Trip;
using PhysicsRules = JingDeng.Core.Physics;
using OilRules = JingDeng.Core.Oil;

namespace JingDeng.Game
{
    [DefaultExecutionOrder(-100)]
    public sealed class GameController : MonoBehaviour
    {
        public static GameController Instance { get; private set; }

        public SaveData Save { get; private set; }
        public TripState Trip { get; private set; }
        public TripPlan Plan { get; private set; }
        public PlayerBody Player { get; private set; }
        public Rng Rng { get; private set; }

        /// "hub" | "room" | "platform" | "result" | "ending"
        public string Screen { get; private set; } = "hub";
        public bool Veiled { get; private set; }
        public bool BoxOpen { get; private set; }
        public bool ScoutPreviewOn { get; private set; }
        /// 设置面板打开期间为 true：房间模拟冻结、其他界面输入被全局挂起。
        public bool Paused { get; private set; }

        public RoomInstance CurrentRoom => Trip != null ? Trip.Room : null;
        public int Oil => Trip != null ? Trip.Oil : 0;
        public bool IsFirstTrip => Save != null && Save.Trips == 0 && Save.Failures == 0;
        /// 旧灯能否点亮：三枚灯芯都已入架且尚未点亮（规则在 Core.Ending.CanLight）。
        public bool CanLightLamp => Save != null && Ending.CanLight(Save);
        public float LightRadius => OilRules.LightRadius(Trip != null ? Trip.Oil : 0, false, Veiled);

        /// 进入了新房间（RoomView 重建场景）。
        public event Action RoomChanged;
        /// 灯油 / 背篓 / 灯匣 / 选中格 / 面板开关等状态变了（HUD 刷新）。
        public event Action StateChanged;
        /// 规则层记了一条新日志（灯灵气泡、引导消费）。
        public event Action<LogEntry> LogAdded;
        /// 屏幕切换。
        public event Action ScreenChanged;
        /// 灯灵要直接说一句话（背篓满了之类没有日志事件的提示）。
        public event Action<string> Hint;
        /// 追萤进度变化：触碰序号（超时为 -1）与实际回油量。
        public event Action<int, int> SparkChanged;

        private const float Step = 1f / 60f;
        private const float DiscardHoldSeconds = 0.6f;

        private float _acc;
        private int _logCursor;
        private float _discardHold;
        private readonly HashSet<string> _roomFlags = new HashSet<string>();
        private readonly HashSet<int> _fallingIds = new HashSet<int>();
        private float _oilCrackleTimer;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Save = SaveStore.Load();
            InputBindings.Instance.Load(Save);
            Rng = new Rng(Environment.TickCount);
            EnsureViews();
            AudioFx.Ensure();
        }

        /// 把表现层组件挂到本物体上（运行时创建，不依赖编辑器里搭的场景）。
        private void EnsureViews()
        {
            if (GetComponent<RoomView>() == null) gameObject.AddComponent<RoomView>();
            if (GetComponent<PlayerView>() == null) gameObject.AddComponent<PlayerView>();
            if (GetComponent<LightMask>() == null) gameObject.AddComponent<LightMask>();
            if (GetComponent<HudView>() == null) gameObject.AddComponent<HudView>();
            if (GetComponent<PlatformUI>() == null) gameObject.AddComponent<PlatformUI>();
            if (GetComponent<BoxPanelUI>() == null) gameObject.AddComponent<BoxPanelUI>();
            if (GetComponent<HubUI>() == null) gameObject.AddComponent<HubUI>();
            if (GetComponent<SettingsUI>() == null) gameObject.AddComponent<SettingsUI>();
        }

        private void Update()
        {
            InputBindings.Instance.Poll();
            if (!Paused && Screen == "room") StepRoomFrame();
            FlushLog();
            UpdateAudio(Time.deltaTime);
        }

        // 危险环境音与灯油低噼啪：只在房间内、未暂停且灯匣面板关闭时响；换房 / 离开房间自动停。
        private void UpdateAudio(float dt)
        {
            if (Paused || BoxOpen || Screen != "room" || Trip == null || Trip.Room == null)
            {
                AudioFx.StopAllLoops();
                _fallingIds.Clear();
                _oilCrackleTimer = 0f;
                return;
            }
            var room = Trip.Room;
            var rocks = Rooms.RocksAt(room, room.Elapsed);
            var telegraph = false;
            for (var i = 0; i < rocks.Count; i++)
            {
                if (!rocks[i].Falling)
                {
                    telegraph = true;
                    continue;
                }
                if (_fallingIds.Add(rocks[i].Id)) AudioFx.Play("rock_fall", 0.55f, 0.9f + 0.1f * (rocks[i].LaneIndex % 3));
            }
            if (rocks.Count == 0) _fallingIds.Clear();
            AudioFx.SetLoop("rock_telegraph", telegraph, 0.42f);
            var waterRising = room.Water != null && room.Awake;
            AudioFx.SetLoop("water", waterRising, 0.5f);
            if (Trip.Oil <= 1 && Trip.Oil > 0)
            {
                _oilCrackleTimer -= dt;
                if (_oilCrackleTimer <= 0f)
                {
                    AudioFx.Play("oil_low", 0.55f, 0.95f + 0.1f * Mathf.PingPong(Time.time, 1f));
                    _oilCrackleTimer = 0.85f;
                }
            }
            else
            {
                _oilCrackleTimer = 0f;
            }
        }

        /// 暂停 / 恢复（由 SettingsUI 调用）：暂停时挂起全局输入并跳过房间推进，恢复后从原状态继续。
        public void SetPaused(bool paused)
        {
            if (Paused == paused) return;
            Paused = paused;
            InputBindings.Instance.SetSuspended(paused);
        }

        /// 让订阅了 StateChanged 的界面重刷（设置改动键位 / 开关后由 SettingsUI 调用）。
        public void NotifyStateChanged()
        {
            StateChanged?.Invoke();
        }

        // —— 出发与房间推进 ——

        public void StartTrip()
        {
            if (Screen != "hub") return;
            var seed = Environment.TickCount;
            Plan = Levels.PlanTrip(Save, seed, IsFirstTrip);
            Trip = TripRules.Start(Save, seed);
            _logCursor = 0;
            EnterRoom(Plan.Levels[0].Rooms[0]);
        }

        private void EnterRoom(RoomInstance room)
        {
            TripRules.EnterRoom(Trip, room);
            if (Trip.Oil <= 0)
            {
                Fail("oil_out");
                return;
            }
            Player = PhysicsRules.CreatePlayer(room.Spawn);
            _roomFlags.Clear();
            _discardHold = 0f;
            Veiled = false;
            BoxOpen = false;
            SetScreen("room");
            RoomChanged?.Invoke();
            StateChanged?.Invoke();
        }

        /// 走出当前房间：下一间，或踏上井台。单向，回不去。
        public void LeaveRoom()
        {
            if (Screen != "room" || Trip == null) return;
            LogEvent("room_exit");
            var level = Plan.Levels[Trip.LevelIndex];
            var next = Trip.RoomIndex + 1;
            if (next < level.Rooms.Count) EnterRoom(level.Rooms[next]);
            else ReachPlatform();
        }

        private void ReachPlatform()
        {
            TripRules.ReachPlatform(Trip, Save);
            ScoutPreviewOn = false;
            SetScreen("platform");
            StateChanged?.Invoke();
        }

        // —— 房间内的离散输入与交互 ——

        private void HandleDiscreteInput()
        {
            var input = InputBindings.Instance;
            if (input.Pressed("toggle_box")) ToggleBox();
            if (BoxOpen)
            {
                if (input.Pressed("interact")) BoxSwap();
                return;
            }

            var digit = input.PressedSlotDigit();
            if (digit >= 0) SelectSlot(digit);
            if (input.Pressed("select_slot")) CycleSlot();
            if (input.Pressed("use_item")) UseSelected();
            if (input.Pressed("interact")) TryInteract();

            if (input.Held("discard") && _discardHold >= 0f)
            {
                _discardHold += Time.deltaTime;
                if (_discardHold >= DiscardHoldSeconds)
                {
                    DiscardSelected();
                    _discardHold = -1f; // 要松开才能再丢
                }
            }
            else if (!input.Held("discard"))
            {
                _discardHold = 0f;
            }

            Veiled = input.Held("veil");
        }

        private void TryInteract()
        {
            var room = Trip.Room;
            if (room == null || Player == null) return;
            var g = PhysicsRules.PlayerGrid(Player);

            for (var i = 0; i < room.Drops.Count; i++)
            {
                if (Near(g, room.Drops[i].Tx, room.Drops[i].Ty)) { PickUpDrop(i); return; }
            }
            if (room.Wick != null && !room.Wick.Taken && Near(g, room.Wick.Tx, room.Wick.Ty))
            {
                TakeWick();
                return;
            }
            for (var i = 0; i < room.Pickups.Count; i++)
            {
                var p = room.Pickups[i];
                if (p.Taken || !Rooms.IsPickupVisible(p, Trip.Oil)) continue;
                if (Near(g, p.Tx, p.Ty)) { PickUp(i); return; }
            }
            if (Near(g, room.Exit.Tx, room.Exit.Ty)) LeaveRoom();
        }

        private static bool Near(GridPos a, int tx, int ty)
        {
            return Mathf.Abs(a.Tx - tx) <= 1 && Mathf.Abs(a.Ty - ty) <= 1;
        }

        public void PickUp(int index)
        {
            if (Trip == null) return;
            var r = TripRules.PickUp(Trip, index);
            if (!r.Ok) RaiseHint("pack_full");
            else AudioFx.Play("pickup", 0.65f);
            StateChanged?.Invoke();
        }

        public void PickUpDrop(int index)
        {
            if (Trip == null) return;
            var r = TripRules.PickUpDrop(Trip, index);
            if (!r.Ok) RaiseHint("pack_full");
            else AudioFx.Play("pickup", 0.65f);
            StateChanged?.Invoke();
        }

        public void TakeWick()
        {
            if (Trip == null) return;
            var r = TripRules.TakeWick(Trip);
            if (!r.Ok) RaiseHint("pack_full");
            else AudioFx.Play("wick", 0.7f);
            StateChanged?.Invoke();
        }

        public void SelectSlot(int index)
        {
            if (Trip == null || index < 0 || index >= Trip.Pack.Count) return;
            Trip.Selected = index;
            StateChanged?.Invoke();
        }

        public void CycleSlot()
        {
            if (Trip == null || Trip.Pack.Count == 0) return;
            Trip.Selected = (Trip.Selected + 1) % Trip.Pack.Count;
            StateChanged?.Invoke();
        }

        public void UseSelected()
        {
            if (Trip == null) return;
            TripRules.UseSelected(Trip);
            StateChanged?.Invoke();
        }

        public void DiscardSelected()
        {
            if (Trip == null || Player == null) return;
            TripRules.DiscardSelected(Trip, PhysicsRules.PlayerGrid(Player));
            StateChanged?.Invoke();
        }

        public void BoxSwap()
        {
            if (Trip == null) return;
            var r = TripRules.BoxSwapSelected(Trip);
            if (!r.Ok) RaiseHint("box_reject");
            StateChanged?.Invoke();
        }

        public void ToggleBox()
        {
            if (Trip == null) return;
            BoxOpen = !BoxOpen;
            if (BoxOpen)
            {
                // 打开灯匣面板即暂停房间：清掉步进累加、长按丢弃与掩灯，关闭后从原处继续。
                _acc = 0f;
                _discardHold = 0f;
                Veiled = false;
                LogEvent("box_open");
            }
            AudioFx.Play(BoxOpen ? "box_open" : "box_close", 0.6f);
            StateChanged?.Invoke();
        }

        // —— 房间模拟（固定步长）——

        private void StepRoomFrame()
        {
            if (Trip == null || Trip.Room == null) return;
            HandleDiscreteInput();
            // 灯匣面板打开期间房间冻结（不推进物理 / 水位 / 落石 / 危险判定 / 灯油），离散输入照常处理。
            if (Screen != "room" || BoxOpen)
            {
                _acc = 0f;
                return;
            }

            _acc += Time.deltaTime;
            var guard = 0;
            while (_acc >= Step && guard++ < 8)
            {
                _acc -= Step;
                StepRoom(Step);
                if (Screen != "room") break;
            }
        }

        private void StepRoom(float dt)
        {
            var room = Trip.Room;
            var input = InputBindings.Instance.ReadPlayerInput();
            var jumps = Player.SparkJumpsUsed;
            PhysicsRules.Step(Player, room, input, dt, ItemCatalog.HeavyCount(Trip.Pack));
            if (Player.SparkJumpsUsed != jumps) AudioFx.Play("jump", 0.48f, 1.45f);
            Rooms.Update(room, dt);

            var hazard = Rooms.HazardAt(room, Player);
            if (hazard == "rock")
            {
                var hit = TripRules.HitByRock(Trip, PhysicsRules.PlayerGrid(Player));
                if (hit.Ok) AudioFx.Play("rock_hit", 0.8f);
                StateChanged?.Invoke();
            }
            else if (hazard == "water")
            {
                Fail("water");
                return;
            }

            if (Trip.Oil <= 0)
            {
                Fail("oil_out");
                return;
            }

            var oilBefore = Trip.Oil;
            var spark = Fireflies.Step(Trip, Player, dt);
            if (spark != 0)
            {
                if (spark > 0)
                    AudioFx.Play("spark", 0.65f, spark == 1 ? 1f : spark == 2 ? 1.25f : 1.5f);
                if (spark == 3) AudioFx.Play("pickup", 0.45f, 1.6f);
                SparkChanged?.Invoke(spark, Trip.Oil - oilBefore);
                if (Trip.Oil != oilBefore) StateChanged?.Invoke();
            }

            // 每间房只说一次的提示
            if (Trip.Oil <= 3 && _roomFlags.Add("dark_hint"))
            {
                if (room.Pickups.Exists(p => p.Hidden && !p.Taken)) LogEvent("dark_hint");
            }
            if (!_roomFlags.Contains("rock_seen"))
            {
                var rocks = Rooms.RocksAt(room, room.Elapsed);
                for (var i = 0; i < rocks.Count; i++)
                {
                    if (rocks[i].Falling) continue;
                    _roomFlags.Add("rock_seen");
                    LogEvent("rock_seen");
                    break;
                }
            }
        }

        private void Fail(string reason)
        {
            TripRules.Fail(Trip, Save, reason);
            SaveStore.Write(Save);
            AudioFx.Play("fail", 0.7f);
            SetScreen("result");
            StateChanged?.Invoke();
        }

        // —— 井台 ——

        public int NextRoomCount()
        {
            if (Trip == null || Plan == null) return 0;
            var next = Trip.LevelIndex + 1;
            return next < Plan.Levels.Count ? Plan.Levels[next].Rooms.Count : 0;
        }

        public LevelPlan NextLevelPlan()
        {
            if (Trip == null || Plan == null) return null;
            var next = Trip.LevelIndex + 1;
            return next < Plan.Levels.Count ? Plan.Levels[next] : null;
        }

        /// 井台界面数据（绘制层不自己算余量）。
        public PlatformData GetPlatformData()
        {
            if (Trip == null) return null;
            return PlatformView.Build(Trip, Save, NextLevelPlan());
        }

        public ScoutPreview GetScoutPreview()
        {
            if (Trip == null) return null;
            return PlatformView.Preview(Trip, NextLevelPlan());
        }

        public OpResult UseOilPotOnPlatform()
        {
            if (Screen != "platform" || Trip == null || ScoutPreviewOn || Paused)
                return new OpResult { Ok = false, Reason = "not_available", Oil = Oil };

            var result = TripRules.UseOilPotOnPlatform(Trip);
            if (result.Ok)
            {
                AudioFx.Play("pickup", 0.65f);
                StateChanged?.Invoke();
            }
            return result;
        }

        /// 井台三选一：return / descend / scout。看前路是两段式，选中只进预览。
        public void Choose(string option)
        {
            if (Screen != "platform" || Trip == null || Paused || ScoutPreviewOn) return;
            if (option != "return" && NextLevelPlan() == null) return;
            if (Trip.Scouted && option != "descend") return;
            if (option == "return")
            {
                TripRules.ReturnToHub(Trip, Save);
                SaveStore.Write(Save);
                SetScreen("result");
            }
            else if (option == "descend")
            {
                Descend();
            }
            else if (option == "scout")
            {
                if (TripRules.CanScout(Trip, NextRoomCount()))
                {
                    ScoutPreviewOn = true;
                }
                else
                {
                    LogEvent("scout", "rejected");
                }
            }
            StateChanged?.Invoke();
        }

        public void ConfirmScout()
        {
            if (!ScoutPreviewOn || Trip == null) return;
            ScoutPreviewOn = false;
            TripRules.Scout(Trip, NextRoomCount());
            StateChanged?.Invoke();
        }

        public void CancelScout()
        {
            ScoutPreviewOn = false;
            StateChanged?.Invoke();
        }

        private void Descend()
        {
            TripRules.Descend(Trip);
            EnterRoom(Plan.Levels[Trip.LevelIndex].Rooms[0]);
        }

        /// 点亮旧灯（三枚灯芯都已入架且尚未点亮）：写存档并切到结局屏 "ending"。由 HubUI 在井口触发。
        public bool LightLamp()
        {
            if (Screen != "hub" || Save == null) return false;
            if (!Ending.CanLight(Save)) return false;
            Save.LampLit = true;
            SaveStore.Write(Save);
            AudioFx.Play("ui_confirm", 0.6f);
            SetScreen("ending");
            StateChanged?.Invoke();
            return true;
        }

        /// 结算画面 / 结局画面回井口。
        public void BackToHub()
        {
            Trip = null;
            Plan = null;
            Player = null;
            BoxOpen = false;
            ScoutPreviewOn = false;
            Veiled = false;
            _logCursor = 0;
            AudioFx.Play("return_hub", 0.65f);
            SetScreen("hub");
            StateChanged?.Invoke();
        }

        // —— 杂项 ——

        private void SetScreen(string screen)
        {
            // 交互和确认共用 E。离开房间或井台的这次按键不能再触发下一屏。
            InputBindings.Instance.ConsumePresses();
            Screen = screen;
            ScreenChanged?.Invoke();
        }

        private void LogEvent(string eventName, string detail = null)
        {
            if (Trip == null) return;
            Trip.Log.Add(new LogEntry { T = Trip.Log.Count, Event = eventName, Detail = detail });
        }

        /// 灯灵说话频率（设置面板三档：quiet / normal / chatty）；空值按 normal。
        public string SpiritFrequency
        {
            get { return Save == null || string.IsNullOrEmpty(Save.SpiritFreq) ? "normal" : Save.SpiritFreq; }
        }

        /// 带频率的灯灵取词：非 chat 事件与 PickLine 一致；chat 还要看 sinceLastChat（秒，负值表示无记录）。
        public string SaySpirit(string eventKey, LineContext ctx, float sinceLastChat = -1f)
        {
            return Spirit.Say(eventKey, ctx, Rng, SpiritFrequency, sinceLastChat);
        }

        private void RaiseHint(string eventKey)
        {
            var text = SaySpirit(eventKey, new LineContext());
            if (!string.IsNullOrEmpty(text)) Hint?.Invoke(text);
        }

        private void FlushLog()
        {
            if (Trip == null)
            {
                _logCursor = 0;
                return;
            }
            while (_logCursor < Trip.Log.Count)
            {
                LogAdded?.Invoke(Trip.Log[_logCursor]);
                _logCursor++;
            }
        }
    }
}
