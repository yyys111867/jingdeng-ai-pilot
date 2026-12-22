// 房间内 / 井台常驻 HUD：灯油 5 格、背篓 4 格（顶件角标 + 选中框）、灯匣 1 格、左下情境提示条、
// 灯灵气泡与首趟引导。只读 GameController 状态并订阅事件；房间内的操作仍由 GameController 处理。

using System.Collections.Generic;
using JingDeng.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using PhysicsRules = JingDeng.Core.Physics;

namespace JingDeng.Game
{
    public sealed class HudView : MonoBehaviour
    {
        public static HudView Instance { get; private set; }

        private GameController _gc;
        private bool _bound;
        private Canvas _canvas;
        private OilStrip _oil;
        private PackStrip _pack;
        private BoxCell _box;

        private RectTransform _sparkPanel;
        private TextMeshProUGUI _sparkLabel;
        private Image _sparkTimer;
        private string _sparkNotice;
        private float _sparkNoticeUntil;

        private RectTransform _bubble;
        private TextMeshProUGUI _bubbleText;
        private float _bubbleUntil;

        private bool _dangerVisible;
        private string _tutorialLine;
        private float _tutorialUntil;

        private HintBar _hintBar;
        private string _hintSig = "";

        // 危险喊话：每间处于危险中的房间只喊一次（按房间实例去重，换房复位）。
        private RoomInstance _dangerRoom;

        private string _highlight;
        private float _highlightUntil;

        // 灯灵闲聊（设计 8.4）：安静时每隔 15/20/25 秒（话痨/正常/安静）最多一句；
        // 任一灯灵发言后的全局间隔，以及上一次闲聊的时刻（<0 表示本趟开始后还没闲聊过）。
        private const float SpiritSpeakGap = 7f;

        // 文本显示时长（秒）：2026-12-17 第二轮试玩反馈「文本显示时间也短点」（气泡原 3.5、引导与高亮原 5）。
        private const float BubbleSeconds = 2.2f;
        private const float TutorialSeconds = 3.2f;
        private float _lastSpiritAt = -100f;
        private float _lastChatAt = -1f;

        // 供井台界面读取的引导高亮与引导句（井台没有 HUD 气泡）。
        public string ActiveHighlight
        {
            get { return !string.IsNullOrEmpty(_highlight) && Time.time < _highlightUntil ? _highlight : null; }
        }

        public string CurrentTutorialLine
        {
            get { return !string.IsNullOrEmpty(_tutorialLine) && Time.time < _tutorialUntil ? _tutorialLine : null; }
        }

        private void Awake()
        {
            Instance = this;
            Build();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Unbind();
        }

        private void Build()
        {
            _canvas = UiFactory.CreateCanvas("HudCanvas", 10);
            var root = (RectTransform)_canvas.transform;

            // 顶部左侧：灯油 5 格
            UiFactory.Text(root, "OilLabel", "灯油", 8f, UiFactory.TextDim, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -3f), new Vector2(26f, 14f));
            _oil = new OilStrip(root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -4f), 12f, 2f);

            // 顶部右侧：背篓 4 格 + 灯匣 1 格
            _box = new BoxCell(root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-6f, -4f), 18f, 7f);
            UiFactory.Text(root, "BoxLabel", "灯匣", 8f, UiFactory.TextDim, TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -3f), new Vector2(20f, 20f));
            _pack = new PackStrip(root, "PackStrip", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-52f, -4f), 18f, 2f, 7f);
            UiFactory.Text(root, "PackLabel", "背篓", 8f, UiFactory.TextDim, TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-134f, -3f), new Vector2(22f, 20f));

            var top = new Vector2(0.5f, 1f);
            var left = new Vector2(0f, 1f);
            _sparkPanel = UiFactory.Panel(root, "Fireflies", UiFactory.WithAlpha(UiFactory.PanelBg, 0.82f),
                left, left, left, new Vector2(106f, -4f), new Vector2(50f, 14f)).rectTransform;
            _sparkLabel = UiFactory.FillText(_sparkPanel, "Progress", "", 7.2f, UiFactory.Cyan, TextAlignmentOptions.Center, 0f);
            _sparkTimer = UiFactory.Panel(_sparkPanel, "Time", UiFactory.Cyan, Vector2.zero, Vector2.zero,
                Vector2.zero, Vector2.zero, new Vector2(50f, 1.5f));
            _sparkPanel.gameObject.SetActive(false);

            _bubble = UiFactory.Panel(root, "SpiritBubble", UiFactory.WithAlpha(UiFactory.PanelBg, 0.7f),
                top, top, top, new Vector2(0f, -24f), new Vector2(248f, 16f)).rectTransform;
            _bubbleText = UiFactory.FillText(_bubble, "Text", "", 7.6f, UiFactory.TextMain, TextAlignmentOptions.Center, 2f);
            _bubbleText.textWrappingMode = TextWrappingModes.NoWrap;
            _bubbleText.enableAutoSizing = true;
            _bubbleText.fontSizeMin = 5.5f;
            _bubbleText.fontSizeMax = 7.6f;
            _bubble.gameObject.SetActive(false);

            // 左下角情境提示条：键帽芯片 + 说明文字 + 物品图标，宽度随内容自适应（设计 18.1）。
            _hintBar = new HintBar(root, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(6f, 6f), 7.2f, false, true);

            _canvas.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_gc == null)
            {
                _gc = GameController.Instance;
                if (_gc != null) Bind();
            }
            if (_gc == null || !_bound) return;

            var screen = _gc.Screen;
            var show = screen == "room" || screen == "platform";
            if (_canvas.gameObject.activeSelf != show) _canvas.gameObject.SetActive(show);
            if (!show) return;

            if (Time.time >= _bubbleUntil) _dangerVisible = false;
            var visible = screen == "room" && !_gc.BoxOpen && Time.time < _bubbleUntil;
            if (_bubble.gameObject.activeSelf != visible) _bubble.gameObject.SetActive(visible);
            if (Time.time >= _tutorialUntil) _tutorialLine = null;
            if (!string.IsNullOrEmpty(_highlight) && Time.time >= _highlightUntil) _highlight = null;

            RefreshResources();
            RefreshSparks();
            RefreshHint();
            if (screen == "room")
            {
                TryDangerCall();
                UpdateIdleChat();
            }
        }

        // 安静时闲聊：走规则层的 Spirit.Say，由 SaveData.SpiritFreq 决定最小间隔；
        // 落石 / 水屋醒来期间视为危险进行中，不说无关闲话；气泡正在显示时也不打断。
        private void UpdateIdleChat()
        {
            if (_gc == null || _gc.Save == null || _gc.Paused || _gc.BoxOpen) return;
            if (_bubble.gameObject.activeSelf) return;
            if (Time.time - _lastSpiritAt < SpiritSpeakGap) return;
            var room = _gc.CurrentRoom;
            if (room == null) return;
            if (IsDanger(room)) return;
            if (room.RockLanes != null && room.RockLanes.Count > 0) return;
            var since = _lastChatAt < 0f ? Time.time : Time.time - _lastChatAt;
            var line = _gc.SaySpirit("chat", new LineContext(), since);
            if (string.IsNullOrEmpty(line)) return;
            _lastChatAt = Time.time;
            ShowBubble(line);
        }

        private void Bind()
        {
            if (_bound || _gc == null) return;
            _bound = true;
            _gc.StateChanged += OnStateChanged;
            _gc.ScreenChanged += OnScreenChanged;
            _gc.RoomChanged += OnRoomChanged;
            _gc.SparkChanged += OnSparkChanged;
            _gc.LogAdded += OnLog;
            _gc.Hint += OnHint;
            OnScreenChanged();
        }

        private void Unbind()
        {
            if (!_bound || _gc == null) return;
            _bound = false;
            _gc.StateChanged -= OnStateChanged;
            _gc.ScreenChanged -= OnScreenChanged;
            _gc.RoomChanged -= OnRoomChanged;
            _gc.SparkChanged -= OnSparkChanged;
            _gc.LogAdded -= OnLog;
            _gc.Hint -= OnHint;
        }

        private void OnStateChanged()
        {
            Refresh();
        }

        private void OnSparkChanged(int count, int gain)
        {
            if (count == 3 || count < 0)
            {
                _sparkNotice = count < 0 ? "可重试" : gain > 0 ? "灯油 +1" : "灯油已满";
                _sparkNoticeUntil = _gc.CurrentRoom.Elapsed + 1.6f;
            }
            else _sparkNoticeUntil = 0f;
        }

        private void RefreshSparks()
        {
            var room = _gc.CurrentRoom;
            var show = _gc.Screen == "room" && !_gc.BoxOpen && Fireflies.Route(room).Count > 0;
            if (_sparkPanel.gameObject.activeSelf != show) _sparkPanel.gameObject.SetActive(show);
            if (!show) return;

            var narrow = ((RectTransform)_canvas.transform).rect.width < 314f;
            _sparkPanel.anchoredPosition = narrow ? new Vector2(6f, -21f) : new Vector2(106f, -4f);
            var notice = room.Elapsed < _sparkNoticeUntil;
            var count = room.SparkCount;
            _sparkLabel.text = notice ? _sparkNotice : count == 0 ? "追萤 0/3" :
                count == 1 ? "追萤 1/3" : count == 2 ? "追萤 2/3" : "追萤 3/3";
            _sparkLabel.color = count == 3 ? UiFactory.Gold : UiFactory.Cyan;
            _sparkTimer.color = room.SparkTime < 1f ? UiFactory.Gold : UiFactory.Cyan;
            _sparkTimer.rectTransform.sizeDelta = new Vector2(50f * room.SparkTime / Fireflies.Window, 1.5f);
        }

        private void OnRoomChanged()
        {
            _sparkNoticeUntil = 0f;
            _dangerRoom = null;
            _dangerVisible = false;
            _bubbleUntil = 0f;
            _tutorialLine = null;
            _bubble.gameObject.SetActive(false);
        }

        private void OnScreenChanged()
        {
            if (_gc == null) return;
            var screen = _gc.Screen;
            if (screen != "room" && screen != "platform")
            {
                _bubbleUntil = 0f;
                _bubble.gameObject.SetActive(false);
                _tutorialLine = null;
                _tutorialUntil = 0f;
                _dangerVisible = false;
                _highlight = null;
                _highlightUntil = 0f;
                _dangerRoom = null;
            }
            Refresh();
        }

        private void OnLog(LogEntry entry)
        {
            if (entry == null || _gc == null) return;
            var step = Tutorial.Next(_gc.Trip, _gc.Save, entry.Event);
            if (step != null) ShowTutorial(step);
            if (_gc.Screen != "room") return;
            TryDangerCall();
            if (_dangerVisible || CurrentTutorialLine != null) return;
            ShowBubble(_gc.SaySpirit(entry.Event, BuildContext(entry)));
        }

        private void OnHint(string text)
        {
            if (_dangerVisible || _gc.Screen != "room") return;
            ShowBubble(text);
        }

        private void ShowBubble(string text, bool tutorial = false)
        {
            if (_bubble == null || string.IsNullOrEmpty(text)) return;
            _bubbleText.text = text;
            _bubbleText.color = tutorial || _dangerVisible ? UiFactory.Gold : UiFactory.TextMain;
            _bubble.sizeDelta = new Vector2(Mathf.Clamp(_bubbleText.GetPreferredValues(text).x + 15f, 72f, 270f), 16f);
            _bubble.gameObject.SetActive(!_gc.BoxOpen);
            _bubbleUntil = Time.time + (tutorial ? TutorialSeconds : BubbleSeconds);
            _lastSpiritAt = Time.time;
        }

        private void ShowTutorial(TutorialStep step)
        {
            if (step == null) return;
            _tutorialLine = step.Line;
            _tutorialUntil = Time.time + TutorialSeconds;
            if (_gc.Screen == "room" && !_dangerVisible) ShowBubble(step.Line, true);
            if (!string.IsNullOrEmpty(step.HudHighlight))
            {
                _highlight = step.HudHighlight;
                _highlightUntil = Time.time + TutorialSeconds;
            }
        }

        // 调试探针也使用这些查询。房间内只在触发危险的那一刻显示短句。
        public string CurrentObjective() => ObjectiveFor(_gc?.CurrentRoom);

        public static string ObjectiveFor(RoomInstance room)
        {
            if (room == null) return "";
            if (IsDanger(room)) return EscapeHint(room);
            return room.Wick != null && !room.Wick.Taken ? "取灯芯，或继续前行" : "找到出口";
        }

        public static string EscapeHint(RoomInstance room)
        {
            if (!IsDanger(room)) return "";
            return room.Water != null ? "水涨起来了，快往上爬！" : "头顶有动静，小心落石！";
        }

        public static bool IsDanger(RoomInstance room)
        {
            return room != null && room.Awake && (room.Water != null || room.Wake == "rock");
        }

        private void TryDangerCall()
        {
            var room = _gc.CurrentRoom;
            if (!IsDanger(room) || ReferenceEquals(_dangerRoom, room)) return;
            _dangerRoom = room;
            _dangerVisible = true;
            ShowBubble(EscapeHint(room));
        }

        private void Refresh()
        {
            if (_gc == null || !_bound) return;
            if (_gc.Screen != "room" && _gc.Screen != "platform") return;
            RefreshResources();
            RefreshHint();
        }

        private void RefreshResources()
        {
            var trip = _gc.Trip;
            if (trip == null)
            {
                _oil.Render(0, false, -1, false);
                _pack.Render(null, -1, false, false);
                _box.Render(null, false);
                return;
            }
            var hl = ActiveHighlight;
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 8f);
            _oil.Render(trip.Oil, trip.Oil <= 1, -1, hl == "oil");
            _pack.Render(trip.Pack, trip.Selected, RockTelegraph(), hl == "pack" || hl == "pack_top");
            _box.Render(trip.Box, hl == "box");
            // 引导指向出口 / 光圈时，HUD 没有对应部件，改亮情境提示条。
            var hintHighlight = hl == "room_exit" || hl == "exit_door" || hl == "light";
            _hintBar.SetHighlight(hintHighlight, pulse);
        }

        // 左下角情境提示条：只显示此刻可用的操作 + 键位 + 物品图标（设计 18.1）。
        private struct NearHint { public int Kind; public Item Item; }
        private const int NearNone = 0, NearDrop = 1, NearPickup = 2, NearWick = 3, NearExit = 4;

        private bool NearFirstSpark()
        {
            var room = _gc.CurrentRoom;
            var route = Fireflies.Route(room);
            if (_gc.Player == null || route.Count == 0 || room.SparkCount != 0) return false;
            var g = PhysicsRules.PlayerGrid(_gc.Player);
            return Mathf.Abs(g.Tx - route[0].Tx) <= 6 && Mathf.Abs(g.Ty - route[0].Ty) <= 4;
        }

        private bool HintOnRight()
        {
            return _gc.Player != null && _gc.Player.X < 7f * Tuning.Tile;
        }

        private string BuildHintSignature()
        {
            var trip = _gc.Trip;
            if (trip == null) return "none";
            var input = InputBindings.Instance;
            var sb = new System.Text.StringBuilder(96);
            sb.Append(input.UsingGamepad ? "G" : "K");
            sb.Append(_gc.BoxOpen ? "B" : "R").Append(HintOnRight());
            sb.Append('|').Append(input.GetKey("menu_left")).Append(input.GetKey("menu_right")).Append(input.GetKey("confirm"))
              .Append(input.GetKey("toggle_box")).Append(input.GetKey("interact")).Append(input.GetKey("climb_up"))
              .Append(input.GetKey("climb_down")).Append(input.GetKey("select_slot")).Append(input.GetKey("use_item"))
              .Append(input.GetKey("discard"));
            if (!_gc.BoxOpen)
            {
                sb.Append('|').Append(input.GetKey("jump")).Append(NearFirstSpark()).Append(_gc.Player?.SparkJump);
                var near = GetNear();
                sb.Append('|').Append(near.Kind);
                if (near.Item != null) sb.Append(':').Append(near.Item.Id);
                sb.Append('|').Append(_gc.Player != null && _gc.Player.OnLadder ? 1 : 0);
                sb.Append('|').Append(trip.Pack.Count).Append(':').Append(trip.Selected);
                if (trip.Selected >= 0 && trip.Selected < trip.Pack.Count && trip.Pack[trip.Selected] != null && ItemCatalog.IsTool(trip.Pack[trip.Selected]))
                {
                    sb.Append(':').Append(trip.Pack[trip.Selected].Id);
                }
            }
            return sb.ToString();
        }

        private void RefreshHint()
        {
            var sig = BuildHintSignature();
            if (sig == _hintSig) return;
            _hintSig = sig;
            _hintBar.Clear();
            var trip = _gc.Trip;
            if (trip == null) return;
            if (_gc.BoxOpen)
            {
                _hintBar.AddAction("menu_left");
                _hintBar.AddText("/");
                _hintBar.AddAction("menu_right");
                _hintBar.AddText("选格");
                _hintBar.AddAction("confirm");
                _hintBar.AddText("放入/取出");
                _hintBar.AddAction("toggle_box");
                _hintBar.AddText("关闭");
                return;
            }
            // 左侧出生时把提示放到另一边，留出角色脚下的落点。
            var rightSide = HintOnRight();
            var corner = rightSide ? Vector2.right : Vector2.zero;
            _hintBar.Root.anchorMin = _hintBar.Root.anchorMax = _hintBar.Root.pivot = corner;
            _hintBar.Root.anchoredPosition = new Vector2(rightSide ? -6f : 6f, 6f);
            var near = GetNear();
            if (near.Kind == NearDrop || near.Kind == NearPickup)
            {
                _hintBar.AddAction("interact");
                _hintBar.AddText("拾取");
                _hintBar.AddItem(near.Item);
            }
            else if (near.Kind == NearWick)
            {
                _hintBar.AddAction("interact");
                _hintBar.AddText("拿灯芯");
                _hintBar.AddItem(near.Item);
            }
            else if (near.Kind == NearExit)
            {
                _hintBar.AddAction("interact");
                _hintBar.AddText("离开房间");
            }
            if (_gc.Player != null && _gc.Player.OnLadder)
            {
                _hintBar.AddAction("climb_up");
                _hintBar.AddText("/");
                _hintBar.AddAction("climb_down");
                _hintBar.AddText("爬");
            }
            if (trip.Pack.Count > 0)
            {
                _hintBar.AddAction("select_slot");
                _hintBar.AddText("选格");
            }
            if (trip.Selected >= 0 && trip.Selected < trip.Pack.Count && trip.Pack[trip.Selected]?.Id == "oil_pot")
            {
                _hintBar.AddAction("use_item");
                _hintBar.AddText("用油壶");
                _hintBar.AddItem(trip.Pack[trip.Selected]);
            }
            if (trip.Pack.Count > 0)
            {
                _hintBar.AddText("长按");
                _hintBar.AddAction("discard");
                _hintBar.AddText("丢弃");
            }
            _hintBar.AddAction("toggle_box");
            _hintBar.AddText("灯匣");
            if (_gc.Player?.SparkJump == true)
            {
                _hintBar.AddAction("jump");
                _hintBar.AddText("空中再跳", UiFactory.Cyan);
            }
            else if (near.Kind == NearNone && NearFirstSpark())
            {
                _hintBar.AddAction("jump");
                _hintBar.AddText("跳向亮萤，连碰三只 +1 油", UiFactory.Cyan);
            }
        }

        private NearHint GetNear()
        {
            var res = new NearHint();
            var trip = _gc.Trip;
            var room = trip != null ? trip.Room : null;
            var player = _gc.Player;
            if (room == null || player == null) return res;
            var g = PhysicsRules.PlayerGrid(player);
            for (var i = 0; i < room.Drops.Count; i++)
            {
                var d = room.Drops[i];
                if (d != null && d.Item != null && Near(g, d.Tx, d.Ty)) { res.Kind = NearDrop; res.Item = d.Item; return res; }
            }
            if (room.Wick != null && !room.Wick.Taken && room.Wick.Item != null && Near(g, room.Wick.Tx, room.Wick.Ty))
            {
                res.Kind = NearWick; res.Item = room.Wick.Item; return res;
            }
            for (var i = 0; i < room.Pickups.Count; i++)
            {
                var p = room.Pickups[i];
                if (p == null || p.Taken || p.Item == null) continue;
                if (!Rooms.IsPickupVisible(p, trip.Oil)) continue;
                if (Near(g, p.Tx, p.Ty)) { res.Kind = NearPickup; res.Item = p.Item; return res; }
            }
            if (Near(g, room.Exit.Tx, room.Exit.Ty)) { res.Kind = NearExit; return res; }
            return res;
        }

        private static bool Near(GridPos a, int tx, int ty)
        {
            return Mathf.Abs(a.Tx - tx) <= 1 && Mathf.Abs(a.Ty - ty) <= 1;
        }

        // 落石前兆期：顶件「顶」角标闪烁（只读查询 Rooms.RocksAt）。
        private bool RockTelegraph()
        {
            var room = _gc.CurrentRoom;
            if (room == null) return false;
            var rocks = Rooms.RocksAt(room, room.Elapsed);
            for (var i = 0; i < rocks.Count; i++)
            {
                if (!rocks[i].Falling) return true;
            }
            return false;
        }

        private static LineContext BuildContext(LogEntry entry)
        {
            var ctx = new LineContext();
            var detail = entry.Detail ?? "";
            switch (entry.Event)
            {
                case "pick_up":
                case "tool_found":
                    ctx.ItemId = detail;
                    break;
                case "memory":
                    ctx.Memory = detail;
                    break;
                case "fail":
                    ctx.Reason = DetailValue(detail, "reason");
                    break;
                case "scout":
                    ctx.Rejected = detail.Contains("rejected=true");
                    break;
                case "group_done":
                    ctx.Group = DetailValue(detail, "group");
                    break;
            }
            return ctx;
        }

        private static string DetailValue(string detail, string key)
        {
            if (string.IsNullOrEmpty(detail)) return null;
            var parts = detail.Split(',');
            var prefix = key + "=";
            for (var i = 0; i < parts.Length; i++)
            {
                var p = parts[i].Trim();
                if (p.StartsWith(prefix)) return p.Substring(prefix.Length);
            }
            return null;
        }
    }
}
