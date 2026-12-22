// 井口小屋、单趟结算与点灯后的结局画面。

using System.Collections.Generic;
using JingDeng.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JingDeng.Game
{
    public sealed class HubUI : MonoBehaviour
    {
        private GameController _gc;
        private bool _bound;
        private string _lastScreen;
        private bool _lastGamepad;
        private Canvas _canvas;
        private RectTransform _hubRoot;
        private RectTransform _resultRoot;
        private RectTransform _endingRoot;

        // —— 井口小屋 ——
        private readonly Image[,] _shelfFrames = new Image[3, 4];
        private readonly Image[,] _shelfFills = new Image[3, 4];
        private readonly Image[,] _shelfIcons = new Image[3, 4];
        private readonly TextMeshProUGUI[,] _shelfTexts = new TextMeshProUGUI[3, 4];
        private readonly Image[] _groupLamps = new Image[3];
        private readonly TextMeshProUGUI[] _groupLabels = new TextMeshProUGUI[3];
        private readonly Image[] _wickCells = new Image[Tuning.LevelCount];
        private Image _lampFrame;
        private TextMeshProUGUI _wickCountText;
        private TextMeshProUGUI _wickStatusText;
        private TextMeshProUGUI _lampRelicsText;
        private TextMeshProUGUI _hubObjectiveText;
        private Image _departFrame;
        private HintBar _departHintBar;
        private TextMeshProUGUI _talkText;
        private HintBar _hubHintBar;
        private string _lastTalk;
        private string _hubHintSig;
        private string _departHintSig;

        // 井口开场固定台词（设计 12.2）：仅本次会话、第一趟且开着引导时逐句显示，Q 翻页；不写存档。
        private const float IntroFontSize = 6.5f;
        private static readonly string[] IntroLines =
        {
            "……你醒了。我是灯灵阿灯，陪着你看这口井。",
            "这口井会忘事。井里的东西，得有人替它记着。",
            "井里有三枚灯芯。都带回来了，就能点亮这盏旧灯。",
            "一直往前走到出口门，走完这层的房间就到井台；过了门回不了头。",
            "灯油五格，每进一间房耗一格。灯油耗尽，这趟就没了。",
            "背篓四格，灯匣一格。背篓里的小件可存进灯匣，下一趟还在。",
            "准备好了就出发。我跟着你。",
        };
        private int _introIndex;
        private bool _introDone;

        // —— 结算画面 ——
        private TextMeshProUGUI _resTitle;
        private TextMeshProUGUI _resSub;
        private TextMeshProUGUI _resTutorial;
        private HintBar _resHintBar;
        private string _resHintSig;
        private readonly TextMeshProUGUI[] _resValues = new TextMeshProUGUI[5];

        private TextMeshProUGUI _endingTitle;
        private TextMeshProUGUI _endingStats;
        private TextMeshProUGUI _endingBody;
        private TextMeshProUGUI _endingClosing;
        private HintBar _endingHintBar;
        private string _endingHintSig;

        private static readonly string[] GroupKeys = { "tea", "sewing", "toy" };
        private static readonly string[] GroupNames = { "茶具", "针线", "玩物" };

        private void Awake()
        {
            Build();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Build()
        {
            _canvas = UiFactory.CreateCanvas("HubCanvas", 25);
            var root = (RectTransform)_canvas.transform;
            BuildHub(root);
            BuildResult(root);
            BuildEnding(root);
            _canvas.gameObject.SetActive(false);
        }

        private void BuildHub(RectTransform root)
        {
            _hubRoot = UiFactory.Fill(root, "HubRoot", 0f);
            var bg = _hubRoot.gameObject.AddComponent<Image>();
            bg.color = UiFactory.Bg;
            bg.raycastTarget = false;

            var topLeft = new Vector2(0f, 1f);

            // 顶栏
            UiFactory.Panel(_hubRoot, "TitleBar", UiFactory.PanelBg, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 22f));
            UiFactory.Panel(_hubRoot, "TitleLine", UiFactory.Border, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(0f, 1f));
            UiFactory.Text(_hubRoot, "Title", "井口小屋", 12f, UiFactory.Gold, TextAlignmentOptions.Left, topLeft, topLeft, topLeft, new Vector2(8f, -3f), new Vector2(90f, 16f));
            _hubObjectiveText = UiFactory.Text(_hubRoot, "Objective", "", 7.5f, UiFactory.Cyan, TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -4f), new Vector2(200f, 14f));

            // 失物架 12 格（3 组 × 4）
            UiFactory.Text(_hubRoot, "ShelfTitle", "失物架（12 格 · 3 组）", 8.5f, UiFactory.TextDim, TextAlignmentOptions.Left, topLeft, topLeft, topLeft, new Vector2(8f, -25f), new Vector2(190f, 12f));
            for (var g = 0; g < 3; g++)
            {
                var rowY = 40f + g * 28f;
                _groupLamps[g] = UiFactory.Panel(_hubRoot, "Lamp" + g, UiFactory.Border, topLeft, topLeft, topLeft, new Vector2(8f, -(rowY + 7f)), new Vector2(7f, 7f));
                _groupLabels[g] = UiFactory.Text(_hubRoot, "Group" + g, GroupNames[g], 8.5f, UiFactory.TextDim, TextAlignmentOptions.Left, topLeft, topLeft, topLeft, new Vector2(18f, -rowY), new Vector2(28f, 22f));
                for (var i = 0; i < 4; i++)
                {
                    var slot = UiFactory.Rect(_hubRoot, "Shelf_" + g + "_" + i, topLeft, topLeft, topLeft, new Vector2(48f + i * 41f, -rowY), new Vector2(38f, 22f));
                    _shelfFrames[g, i] = slot.gameObject.AddComponent<Image>();
                    _shelfFrames[g, i].color = UiFactory.Border;
                    _shelfFrames[g, i].raycastTarget = false;
                    _shelfFills[g, i] = UiFactory.FillPanel(slot, "Bg", UiFactory.PanelBg, 1f);
                    _shelfTexts[g, i] = UiFactory.FillText(slot, "Name", "空", 7f, UiFactory.TextDim, TextAlignmentOptions.Center, 1f);
                    var iconRt = UiFactory.Rect(slot, "Icon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16f, 16f));
                    _shelfIcons[g, i] = iconRt.gameObject.AddComponent<Image>();
                    _shelfIcons[g, i].raycastTarget = false;
                    _shelfIcons[g, i].preserveAspect = true;
                    _shelfIcons[g, i].enabled = false;
                }
            }

            // 旧灯进度
            // 右列三块（旧灯 / 出发口 / 灯灵）整体上移：编辑器画布约 370×156，底部条从 y≈140 起，
            // 原布局灯灵框落在 130..162 会被底部条盖住、开场台词看不全。
            var lamp = UiFactory.Box(_hubRoot, "OldLamp", UiFactory.PanelBg, UiFactory.Border, topLeft, topLeft, topLeft, new Vector2(216f, -24f), new Vector2(98f, 46f));
            _lampFrame = lamp.GetComponent<Image>();
            UiFactory.Text(lamp, "Title", "旧灯", 9f, UiFactory.Gold, TextAlignmentOptions.Left, topLeft, topLeft, topLeft, new Vector2(5f, -3f), new Vector2(60f, 12f));
            for (var i = 0; i < _wickCells.Length; i++)
            {
                _wickCells[i] = UiFactory.Panel(lamp, "Wick" + i, UiFactory.OilEmpty, topLeft, topLeft, topLeft, new Vector2(6f + i * 15f, -19f), new Vector2(12f, 12f));
            }
            _wickCountText = UiFactory.Text(lamp, "Count", "灯芯 0/3", 7.2f, UiFactory.TextMain, TextAlignmentOptions.Left, topLeft, topLeft, topLeft, new Vector2(54f, -18f), new Vector2(42f, 12f));
            _wickStatusText = UiFactory.Text(lamp, "Status", "", 7.2f, UiFactory.TextDim, TextAlignmentOptions.Left, topLeft, topLeft, topLeft, new Vector2(5f, -33f), new Vector2(90f, 11f));
            _lampRelicsText = UiFactory.Text(_hubRoot, "LampRelics", "", 7.2f, UiFactory.Gold, TextAlignmentOptions.Left, topLeft, topLeft, topLeft, new Vector2(8f, -121f), new Vector2(198f, 13f));

            // 出发口
            var depart = UiFactory.Rect(_hubRoot, "Depart", topLeft, topLeft, topLeft, new Vector2(216f, -72f), new Vector2(98f, 32f));
            _departFrame = depart.gameObject.AddComponent<Image>();
            _departFrame.color = UiFactory.Gold;
            _departFrame.raycastTarget = false;
            UiFactory.FillPanel(depart, "Bg", UiFactory.PanelBg, 1f);
            UiFactory.Text(depart, "Title", "出发口", 10f, UiFactory.TextMain, TextAlignmentOptions.Left, topLeft, topLeft, topLeft, new Vector2(6f, -3f), new Vector2(60f, 15f));
            // 副行：趟数说明 + 确认键帽 + 出发（键帽条左对齐，留在标题下方、框内）。
            _departHintBar = new HintBar(depart, topLeft, topLeft, topLeft, new Vector2(6f, -18f), 6.5f, false, false, true);

            // 灯灵 / 和灯灵说话
            var spirit = UiFactory.Box(_hubRoot, "Spirit", UiFactory.PanelBg, UiFactory.Border, topLeft, topLeft, topLeft, new Vector2(216f, -106f), new Vector2(98f, 32f));
            UiFactory.SpiritPortrait(spirit, "Face", new Vector2(3f, -4f), 16f);
            _talkText = UiFactory.Text(spirit, "Talk", "", 7f, UiFactory.TextMain, TextAlignmentOptions.TopLeft, topLeft, topLeft, topLeft, new Vector2(21f, -3f), new Vector2(74f, 26f));

            // 底部提示条：键帽 + 说明居中落在条内（条高 16）。
            var bottomBar = UiFactory.Panel(_hubRoot, "BottomBar", UiFactory.Hex("0A0E13"), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 16f));
            _hubHintBar = new HintBar(bottomBar.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, 6.5f, true, false, true);
        }

        private void BuildResult(RectTransform root)
        {
            _resultRoot = UiFactory.Fill(root, "ResultRoot", 0f);
            var bg = _resultRoot.gameObject.AddComponent<Image>();
            bg.color = UiFactory.Bg;
            bg.raycastTarget = false;

            _resTitle = UiFactory.Text(_resultRoot, "Title", "", 13f, UiFactory.Gold, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(300f, 18f));
            _resSub = UiFactory.Text(_resultRoot, "Sub", "", 8f, UiFactory.TextDim, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(300f, 12f));

            var labels = new[] { "入架旧物", "带回灯芯", "灯匣保住", "丢失", "想起的记忆" };
            var colors = new[] { UiFactory.Gold, UiFactory.Gold, UiFactory.Teal, UiFactory.Red, UiFactory.Cyan };
            var topLeft = new Vector2(0f, 1f);
            for (var i = 0; i < 5; i++)
            {
                var y = -43f - i * 15f;
                UiFactory.Text(_resultRoot, "Label" + i, labels[i], 8.2f, UiFactory.TextDim, TextAlignmentOptions.Right, topLeft, topLeft, topLeft, new Vector2(20f, y), new Vector2(79f, 12f));
                _resValues[i] = UiFactory.Text(_resultRoot, "Value" + i, "", 8.2f, colors[i], TextAlignmentOptions.TopLeft, topLeft, topLeft, topLeft, new Vector2(105f, y), new Vector2(200f, i == 4 ? 28f : 14f));
            }

            var bottom = new Vector2(0.5f, 0f);
            _resTutorial = UiFactory.Text(_resultRoot, "Tutorial", "", 7.5f, UiFactory.Gold, TextAlignmentOptions.Center, bottom, bottom, bottom, new Vector2(0f, 14f), new Vector2(300f, 10f));
            // 底部键帽提示：确认键帽 + 金色「回井口」，居中贴底。
            _resHintBar = new HintBar(_resultRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), 8.5f, true, false, true);
        }

        private void BuildEnding(RectTransform root)
        {
            _endingRoot = UiFactory.Fill(root, "EndingRoot", 0f);
            UiFactory.FillPanel(_endingRoot, "Background", UiFactory.Bg, 0f);

            var center = new Vector2(0.5f, 0.5f);
            var top = new Vector2(0.5f, 1f);
            var bottom = new Vector2(0.5f, 0f);
            var card = UiFactory.Box(_endingRoot, "EndingCard", UiFactory.PanelBg, UiFactory.Gold, center, center, center, Vector2.zero, new Vector2(288f, 140f));
            _endingTitle = UiFactory.Text(card, "Title", "", 15f, UiFactory.Gold, TextAlignmentOptions.Center, top, top, top, new Vector2(0f, -8f), new Vector2(260f, 20f));
            _endingStats = UiFactory.Text(card, "Stats", "", 7.5f, UiFactory.TextDim, TextAlignmentOptions.Center, top, top, top, new Vector2(0f, -29f), new Vector2(260f, 12f));
            UiFactory.Panel(card, "Divider", UiFactory.Border, top, top, top, new Vector2(0f, -44f), new Vector2(248f, 1f));
            _endingBody = UiFactory.Text(card, "Story", "", 8.5f, UiFactory.TextMain, TextAlignmentOptions.TopLeft, top, top, top, new Vector2(0f, -51f), new Vector2(248f, 51f));
            _endingClosing = UiFactory.Text(card, "Closing", "", 7.5f, UiFactory.Gold, TextAlignmentOptions.Center, top, top, top, new Vector2(0f, -103f), new Vector2(260f, 11f));
            _endingHintBar = new HintBar(card, bottom, bottom, center, new Vector2(0f, 13f), 8.5f, true, false, true);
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
            var hub = screen == "hub";
            var result = screen == "result";
            var active = hub || result || screen == "ending";
            if (_canvas.gameObject.activeSelf != active) _canvas.gameObject.SetActive(active);
            if (!active)
            {
                _lastScreen = screen;
                return;
            }
            if (_lastScreen != screen)
            {
                _lastScreen = screen;
                ShowRoot(screen);
                Refresh();
            }
            // 输入设备切换后刷新文字键位提示（ActionKey 会跟着变）。
            var gamepadNow = InputBindings.Instance.UsingGamepad;
            if (gamepadNow != _lastGamepad)
            {
                _lastGamepad = gamepadNow;
                Refresh();
            }
            if (hub)
            {
                HandleHubInput();
                UpdateHubDynamic();
            }
            else if (result)
            {
                HandleResultInput();
                UpdateResultDynamic();
            }
            else if (InputBindings.Instance.Pressed("confirm"))
            {
                _gc.BackToHub();
            }
        }

        private void Bind()
        {
            if (_bound || _gc == null) return;
            _bound = true;
            _gc.StateChanged += OnStateChanged;
            _gc.ScreenChanged += OnScreenChanged;
            OnScreenChanged();
        }

        private void Unbind()
        {
            if (!_bound || _gc == null) return;
            _bound = false;
            _gc.StateChanged -= OnStateChanged;
            _gc.ScreenChanged -= OnScreenChanged;
        }

        private void OnStateChanged()
        {
            Refresh();
        }

        private void OnScreenChanged()
        {
            if (_gc == null) return;
            var screen = _gc.Screen;
            _lastScreen = screen;
            var active = screen == "hub" || screen == "result" || screen == "ending";
            if (_canvas.gameObject.activeSelf != active) _canvas.gameObject.SetActive(active);
            if (!active) return;
            ShowRoot(screen);
            Refresh();
        }

        private void ShowRoot(string screen)
        {
            _hubRoot.gameObject.SetActive(screen == "hub");
            _resultRoot.gameObject.SetActive(screen == "result");
            _endingRoot.gameObject.SetActive(screen == "ending");
        }

        private void Refresh()
        {
            if (_gc == null) return;
            if (_gc.Screen == "hub") RefreshHub();
            else if (_gc.Screen == "result") RefreshResult();
            else if (_gc.Screen == "ending") RefreshEnding();
        }

        private void RefreshHub()
        {
            var save = _gc.Save;
            if (save == null) return;
            var shelf = save.Shelf ?? new List<string>();

            // 失物架：已入架点亮并显示名字；每组集齐点亮一盏小灯
            for (var g = 0; g < 3; g++)
            {
                string[] ids = null;
                if (!ItemCatalog.ShelfGroups.TryGetValue(GroupKeys[g], out ids) || ids == null) ids = new string[0];
                var done = ids.Length > 0;
                for (var i = 0; i < 4; i++)
                {
                    var id = i < ids.Length ? ids[i] : null;
                    var has = id != null && shelf.Contains(id);
                    var iconSprite = has ? ArtLibrary.Get("item_" + id) : null;
                    if (!has) done = false;
                    ItemDef def = null;
                    if (id != null) ItemCatalog.All.TryGetValue(id, out def);
                    // 有图标就显示图标（暗底 + 金框表示已入架）；缺图退回文字。
                    _shelfFills[g, i].color = UiFactory.PanelBg;
                    _shelfFrames[g, i].color = has ? UiFactory.Gold : UiFactory.Border;
                    _shelfIcons[g, i].enabled = iconSprite != null;
                    _shelfIcons[g, i].sprite = iconSprite;
                    if (iconSprite != null)
                    {
                        _shelfIcons[g, i].rectTransform.sizeDelta = new Vector2(iconSprite.rect.width, iconSprite.rect.height);
                    }
                    if (has) _shelfTexts[g, i].text = iconSprite != null ? "" : (def != null ? def.Name : id);
                    else _shelfTexts[g, i].text = "空";
                    _shelfTexts[g, i].color = UiFactory.TextDim;
                }
                _groupLamps[g].color = done ? UiFactory.Gold : UiFactory.Border;
                _groupLabels[g].color = done ? UiFactory.Gold : UiFactory.TextDim;
            }

            // 旧灯与三枚灯芯的进度。
            var wick = save.WickDelivered;
            var delivered = 0;
            for (var i = 0; i < _wickCells.Length; i++)
            {
                var lit = wick != null && i < wick.Length && wick[i];
                if (lit) delivered++;
                _wickCells[i].color = lit ? UiFactory.Gold : UiFactory.OilEmpty;
            }
            _wickCountText.text = "灯芯 " + delivered + "/" + _wickCells.Length;
            var canLight = _gc.CanLightLamp;
            _lampFrame.color = canLight || save.LampLit ? UiFactory.Gold : UiFactory.Border;
            _wickStatusText.color = canLight || save.LampLit ? UiFactory.Gold : UiFactory.TextDim;
            _hubObjectiveText.color = canLight || save.LampLit ? UiFactory.Gold : UiFactory.Cyan;
            _lampRelicsText.text = "";
            if (save.LampLit)
            {
                _wickStatusText.text = "旧灯已点亮";
                _hubObjectiveText.text = "旧灯已点亮 · 可继续补全失物架";
            }
            else if (canLight)
            {
                _wickStatusText.text = "旧灯可以点亮了";
                _hubObjectiveText.text = "三枚灯芯已带回 · 旧灯可以点亮了";
                var missing = Ending.MissingRelicCount(save);
                _lampRelicsText.text = missing > 0 ? "还差 " + missing + " 件旧物，也可先点亮旧灯。" : "旧物已经找齐，可以点亮旧灯了。";
            }
            else
            {
                _wickStatusText.text = "还差 " + (_wickCells.Length - delivered) + " 枚灯芯";
                _hubObjectiveText.text = "带回三枚灯芯 · 已有 " + delivered + "/" + _wickCells.Length;
            }

            // 出发口与底部提示（键帽条；设备 / 键位 / 趟数 / 开场状态变化才重建）
            RefreshHubHints(save.Trips + save.Failures + 1);
            if (IntroActive())
            {
                _introIndex = Mathf.Clamp(_introIndex, 0, IntroLines.Length - 1);
                _talkText.fontSize = IntroFontSize;
                _talkText.text = IntroLines[_introIndex];
            }
            else if (string.IsNullOrEmpty(_lastTalk))
            {
                _lastTalk = "……";
                _talkText.fontSize = 7f;
                _talkText.text = _lastTalk;
            }
        }

        private void RefreshResult()
        {
            var trip = _gc.Trip;
            var res = trip != null ? trip.Result : null;
            if (res == null)
            {
                _resTitle.text = "结算";
                _resTitle.color = UiFactory.Gold;
                _resSub.text = "";
            }
            else if (res.Kind == "fail")
            {
                _resTitle.text = "灯灭了 · 井忘了这一趟";
                _resTitle.color = UiFactory.Red;
                _resSub.text = FailReasonText(res.Reason);
            }
            else
            {
                _resTitle.text = "回井 · 这一趟带回来了";
                _resTitle.color = UiFactory.Gold;
                _resSub.text = "背篓里的旧物入了失物架，灯匣里的留下了";
            }

            var shelfNames = new List<string>();
            if (res != null && res.ShelfAdded != null)
            {
                for (var i = 0; i < res.ShelfAdded.Count; i++) shelfNames.Add(ItemName(res.ShelfAdded[i]));
            }
            var wickNames = new List<string>();
            if (res != null && res.WickDelivered != null)
            {
                for (var i = 0; i < res.WickDelivered.Count; i++) wickNames.Add(LevelName(res.WickDelivered[i]) + "灯芯");
            }
            var boxName = res != null && res.BoxKept != null ? res.BoxKept.Name : "空";
            var lostNames = new List<string>();
            if (res != null && res.Lost != null)
            {
                for (var i = 0; i < res.Lost.Count; i++)
                {
                    if (res.Lost[i] != null) lostNames.Add(res.Lost[i].Name);
                }
            }
            var memories = CollectMemories(trip, _gc != null ? _gc.SpiritFrequency : "normal");

            _resValues[0].text = JoinOrNone(shelfNames);
            _resValues[1].text = JoinOrNone(wickNames);
            _resValues[2].text = boxName;
            _resValues[3].text = JoinOrNone(lostNames);
            _resValues[4].text = memories.Count > 0 ? string.Join(" ", memories.ToArray()) : "无";
            RefreshResultHint();
        }

        private void RefreshEnding()
        {
            var data = Ending.Build(_gc.Save);
            _endingTitle.text = data.Title;
            var shelf = data.MissingRelics == 0 ? "旧物已集齐" : "还差 " + data.MissingRelics + " 件旧物";
            _endingStats.text = "记忆 " + data.MemoryCount + "/3 · 失物 " + data.CompletedGroups + "/3 组 · " + shelf;
            _endingBody.text = data.Body;
            _endingClosing.text = data.Closing;

            var input = InputBindings.Instance;
            var sig = (input.UsingGamepad ? "G" : "K") + "|" + input.GetKey("confirm");
            if (sig == _endingHintSig) return;
            _endingHintSig = sig;
            _endingHintBar.Clear();
            _endingHintBar.AddAction("confirm");
            _endingHintBar.AddText("回到井口（继续探索）", UiFactory.Gold);
        }

        // 井口两处键帽提示：签名 = 设备 + 相关键位（+ 开场状态 / 趟数）；未变化不重建。
        private void RefreshHubHints(int tripNo)
        {
            var input = InputBindings.Instance;
            var intro = IntroActive();
            var baseSig = (input.UsingGamepad ? "G" : "K") + "|" + input.GetKey("confirm") + "|" + input.GetKey("select_slot") + "|" + (intro ? "I" : "N");
            var canLight = _gc.CanLightLamp;
            var hubSig = canLight ? baseSig + "|lamp|" + input.GetKey("use_item") : baseSig;
            if (hubSig != _hubHintSig)
            {
                _hubHintSig = hubSig;
                _hubHintBar.Clear();
                _hubHintBar.AddAction("confirm");
                _hubHintBar.AddText("出发");
                _hubHintBar.AddAction("select_slot");
                _hubHintBar.AddText(intro ? "下一句" : "和灯灵说话");
                if (canLight)
                {
                    _hubHintBar.AddAction("use_item");
                    _hubHintBar.AddText("点亮旧灯", UiFactory.Gold);
                }
            }
            var departSig = baseSig + "|" + tripNo;
            if (departSig != _departHintSig)
            {
                _departHintSig = departSig;
                _departHintBar.Clear();
                _departHintBar.AddText("第 " + tripNo + " 趟 ·", UiFactory.TextDim);
                _departHintBar.AddAction("confirm");
                _departHintBar.AddText("出发");
            }
        }

        // 结算底部键帽提示：签名 = 设备 + 确认键位。
        private void RefreshResultHint()
        {
            var input = InputBindings.Instance;
            var sig = (input.UsingGamepad ? "G" : "K") + "|" + input.GetKey("confirm");
            if (sig == _resHintSig) return;
            _resHintSig = sig;
            _resHintBar.Clear();
            _resHintBar.AddAction("confirm");
            _resHintBar.AddText("回井口", UiFactory.Gold);
        }

        private static List<string> CollectMemories(TripState trip, string freq)
        {
            var list = new List<string>();
            if (trip == null || trip.Log == null) return list;
            for (var i = 0; i < trip.Log.Count; i++)
            {
                var entry = trip.Log[i];
                if (entry == null || entry.Event != "memory" || string.IsNullOrEmpty(entry.Detail)) continue;
                if (list.Contains(entry.Detail)) continue;
                var line = Spirit.Say("memory", new LineContext { Memory = entry.Detail }, null, freq, -1f);
                list.Add(!string.IsNullOrEmpty(line) ? line : entry.Detail);
            }
            return list;
        }

        private void HandleHubInput()
        {
            if (_gc == null || _gc.Screen != "hub") return;
            var input = InputBindings.Instance;
            if (_gc.CanLightLamp && input.Pressed("use_item"))
            {
                _gc.LightLamp();
                return;
            }
            if (input.Pressed("confirm"))
            {
                AudioFx.Play("ui_confirm", 0.5f);
                _gc.StartTrip();
                return;
            }
            if (input.Pressed("select_slot"))
            {
                AudioFx.Play("ui_move", 0.4f);
                if (IntroActive())
                {
                    AdvanceIntro();
                    RefreshHubHints(_gc.Save.Trips + _gc.Save.Failures + 1);
                    return;
                }
                // 玩家主动搭话：不受说话频率限制（sinceLastChat 传 -1），永远回一句。
                string line = null;
                try { line = _gc.SaySpirit("chat", new LineContext(), -1f); }
                catch { }
                if (string.IsNullOrEmpty(line)) line = "……";
                _lastTalk = line;
                _talkText.fontSize = 7f;
                _talkText.text = line;
            }
        }

        // 开场是否正在显示：第一趟、引导开着、本次会话还没翻完。
        private bool IntroActive()
        {
            return _gc != null && !_introDone && _gc.Save != null && _gc.Save.Trips == 0 && _gc.Save.TutorialOn;
        }

        // Q 翻到下一句；翻到第 7 句即算看完，底线键帽恢复「和灯灵说话」。
        private void AdvanceIntro()
        {
            if (_introIndex < IntroLines.Length - 1) _introIndex++;
            _talkText.fontSize = IntroFontSize;
            _talkText.text = IntroLines[_introIndex];
            if (_introIndex >= IntroLines.Length - 1)
            {
                _introDone = true;
                _lastTalk = IntroLines[_introIndex];
            }
            else
            {
                _lastTalk = null;
            }
        }

        private void HandleResultInput()
        {
            if (_gc == null || _gc.Screen != "result") return;
            if (InputBindings.Instance.Pressed("confirm"))
            {
                _gc.BackToHub();
            }
        }

        private void UpdateHubDynamic()
        {
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
            _departFrame.color = UiFactory.WithAlpha(UiFactory.Gold, 0.45f + 0.55f * pulse);
        }

        private void UpdateResultDynamic()
        {
            var hv = HudView.Instance;
            var line = hv != null ? hv.CurrentTutorialLine : null;
            var text = !string.IsNullOrEmpty(line) ? line : "";
            if (_resTutorial.text != text) _resTutorial.text = text;
        }

        private static string FailReasonText(string reason)
        {
            switch (reason)
            {
                case "oil_out": return "灯油耗尽，灯自己灭了。下一趟从浅井重新出发。";
                case "water": return "水漫上来了。";
                case "rock_out": return "落石把路埋了。";
                case "wind": return "被风吹出去了。";
                default: return string.IsNullOrEmpty(reason) ? "" : reason;
            }
        }

        private static string ItemName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "?";
            ItemDef def;
            if (ItemCatalog.All.TryGetValue(id, out def) && def != null) return def.Name;
            return id;
        }

        private static string LevelName(int level)
        {
            switch (level)
            {
                case 0: return "浅井";
                case 1: return "暗河";
                case 2: return "井底";
                default: return "第" + (level + 1) + "层";
            }
        }

        private static string JoinOrNone(List<string> list)
        {
            return list.Count > 0 ? string.Join("、", list.ToArray()) : "无";
        }
    }
}
