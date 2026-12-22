// 井台界面（设计 18.4）：一屏三段 —— 顶部状态条（层名、灯油 5 格 + 余量标注、背篓、灯匣）、
// 中部灯灵区（三句话 + 记忆图标行 + 前路图标条）、底部选项条。数据全部来自 GameController.GetPlatformData()。

using System.Collections.Generic;
using JingDeng.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using TripRules = JingDeng.Core.Trip;

namespace JingDeng.Game
{
    public sealed class PlatformUI : MonoBehaviour
    {
        private GameController _gc;
        private bool _bound;
        private bool _visitActive;
        private Canvas _canvas;

        // 顶部状态条
        private TextMeshProUGUI _levelText;
        private OilStrip _oil;
        private Image _marginBracket;
        private TextMeshProUGUI _marginText;
        private PackStrip _pack;
        private BoxCell _box;

        // 灯灵区
        private RectTransform _bubble;
        private readonly TextMeshProUGUI[] _lineTexts = new TextMeshProUGUI[3];
        private readonly Image[] _memFrames = new Image[3];
        private readonly Image[] _memFills = new Image[3];
        private readonly Image[] _memIcons = new Image[3];
        private readonly TextMeshProUGUI[] _memLabels = new TextMeshProUGUI[3];
        private static readonly Color MemLockedTint = UiFactory.Hex("9A9FAB");

        // 前路图标条
        private readonly RectTransform[] _scoutBoxes = new RectTransform[3];
        private readonly Image[] _scoutFrames = new Image[3];
        private readonly Image[] _scoutFills = new Image[3];
        private readonly TextMeshProUGUI[] _scoutTitles = new TextMeshProUGUI[3];
        private readonly TextMeshProUGUI[] _scoutSubs = new TextMeshProUGUI[3];
        private readonly Image[] _scoutRoomIcons = new Image[3];
        private readonly Image[] _scoutWakeIcons = new Image[3];
        private readonly Image[] _scoutToolIcons = new Image[3];
        private readonly TextMeshProUGUI[] _scoutToolTexts = new TextMeshProUGUI[3];
        private readonly Image[] _scoutRelicIcons = new Image[3];
        private readonly TextMeshProUGUI[] _scoutRelicTexts = new TextMeshProUGUI[3];
        private TextMeshProUGUI _scoutCaption;

        // 底部选项条
        private RectTransform _optionsBar;
        private readonly RectTransform[] _optRoots = new RectTransform[3];
        private readonly Image[] _optFrames = new Image[3];
        private readonly Image[] _optFills = new Image[3];
        private readonly Image[] _optMarks = new Image[3];
        private readonly TextMeshProUGUI[] _optTitles = new TextMeshProUGUI[3];
        private readonly TextMeshProUGUI[] _optSubs = new TextMeshProUGUI[3];
        private readonly Image[] _optDigitFrames = new Image[3];
        private readonly TextMeshProUGUI[] _optDigitTexts = new TextMeshProUGUI[3];
        private RectTransform _previewPanel;
        private Image _previewFrame;
        private TextMeshProUGUI _previewTitle;
        private HintBar _previewBar;
        private string _previewSig = "";
        private TextMeshProUGUI _tutorialText;
        private HintBar _keyHintBar;
        private string _keyHintSig = "";
        private int _digitMask;

        private static int DigitMask()
        {
            var input = InputBindings.Instance;
            if (input.UsingGamepad) return 0;
            var mask = 0;
            for (var i = 0; i < 3; i++)
                if (input.SlotShortcutAvailable(i)) mask |= 1 << i;
            return mask;
        }

        // 运行时数据（全部来自 PlatformData / ScoutPreview，不自己算余量）
        private PlatformData _data;
        private bool _previewOn;
        private bool _scouted;
        private int _oilNow, _need, _have, _margin;
        private int _previewAfter = -1;
        private readonly List<PlatformOption> _options = new List<PlatformOption>();
        private int _selected;
        private string _optionsKey = "";
        private string _noticeText;
        private float _noticeUntil;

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
            _canvas = UiFactory.CreateCanvas("PlatformCanvas", 20);
            var root = (RectTransform)_canvas.transform;

            // 整屏不透明底色，盖住常驻 HUD
            UiFactory.FillPanel(root, "Backdrop", UiFactory.Bg, 0f);

            // 竖向排布按编辑器 Game 视图（虚拟高度约 156）也能完整显示来压缩：
            // 顶部 0–26、气泡 –27..–61.5、记忆 –63..–75.5、前路 –76.5..–100；
            // 引导句与键帽提示锚在底部选项条（高 36）上方，任何画布高度都不会被选项条盖住。
            // —— 顶部状态条（y 0–26）——
            var top = UiFactory.Rect(root, "TopBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 26f));
            var topBg = top.gameObject.AddComponent<Image>();
            topBg.color = UiFactory.PanelBg;
            topBg.raycastTarget = false;
            UiFactory.Panel(top, "BottomLine", UiFactory.Border, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 1f));
            _levelText = UiFactory.Text(top, "Level", "", 9f, UiFactory.TextMain, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -2f), new Vector2(86f, 12f));
            UiFactory.Text(top, "OilLabel", "灯油", 7f, UiFactory.TextDim, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(92f, -1.5f), new Vector2(20f, 12f));
            _oil = new OilStrip(top, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(112f, -2f), 11f, 2f);
            _marginBracket = UiFactory.Panel(top, "NeedBracket", UiFactory.Cyan, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(112f, -14f), new Vector2(37f, 2f));
            _marginText = UiFactory.Text(top, "MarginText", "", 7.4f, UiFactory.TextMain, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(112f, -16.4f), new Vector2(204f, 9.4f));

            _box = new BoxCell(top, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-6f, -2f), 14f, 6f);
            UiFactory.Text(top, "BoxLabel", "灯匣", 7f, UiFactory.TextDim, TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -1.5f), new Vector2(18f, 14f));
            _pack = new PackStrip(top, "PackStrip", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-44f, -2f), 13f, 2f, 6.2f);
            UiFactory.Text(top, "PackLabel", "背篓", 7f, UiFactory.TextDim, TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-104f, -1.5f), new Vector2(18f, 14f));

            // —— 中部灯灵区 ——
            UiFactory.SpiritPortrait(root, "Portrait", new Vector2(4f, -28f), 16f);
            UiFactory.Text(root, "PortraitLabel", "灯灵", 6.2f, UiFactory.TextDim, TextAlignmentOptions.Center, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(2f, -44.5f), new Vector2(20f, 8f));
            _bubble = UiFactory.Box(root, "Bubble", UiFactory.PanelBg, UiFactory.Border, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -27f), new Vector2(290f, 34.5f));
            for (var i = 0; i < 3; i++)
            {
                _lineTexts[i] = UiFactory.Text(_bubble, "Line" + i, "", 7.8f, UiFactory.TextMain, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(5f, -1.5f - i * 11f), new Vector2(280f, 10.5f));
            }

            // 记忆图标行（三枚）：14×14 外框 + 1px 边框内衬 12×12 图标；缺图时退回旧色块 + 中文数字。
            UiFactory.Text(root, "MemoryLabel", "记忆", 7.5f, UiFactory.TextDim, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -63.5f), new Vector2(24f, 11f));
            var memNums = new[] { "一", "二", "三" };
            for (var i = 0; i < 3; i++)
            {
                var frame = UiFactory.Panel(root, "Mem" + i, UiFactory.Border, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(50f + i * 16f, -62f), new Vector2(14f, 14f));
                _memFrames[i] = frame;
                _memFills[i] = UiFactory.FillPanel(frame.transform, "Fill", UiFactory.OilEmpty, 1f);
                var iconRt = UiFactory.Rect(frame.transform, "Icon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 12f));
                var icon = iconRt.gameObject.AddComponent<Image>();
                icon.raycastTarget = false;
                icon.preserveAspect = true;
                icon.enabled = false;
                _memIcons[i] = icon;
                _memLabels[i] = UiFactory.FillText(frame.transform, "Label", memNums[i], 7f, UiFactory.TextDim, TextAlignmentOptions.Center, 1f);
            }

            // 前路图标条：底边收在 top 坐标 -98.5（标题 / 副标题 / 两行说明都不超出），
            // 给底部锚定的引导句留出安全间距（虚拟高度约 156 时仍有 ≥2 的净空）。
            UiFactory.Text(root, "ScoutLabel", "前路", 7.5f, UiFactory.TextDim, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -76f), new Vector2(24f, 9f));
            _scoutCaption = UiFactory.Text(root, "ScoutCaption", "", 5.8f, UiFactory.TextDim, TextAlignmentOptions.Center, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(4f, -85.5f), new Vector2(30f, 13f));
            for (var i = 0; i < 3; i++)
            {
                var box = UiFactory.Rect(root, "Scout" + i, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(38f + i * 88f, -76.5f), new Vector2(80f, 22f));
                _scoutBoxes[i] = box;
                _scoutFrames[i] = box.gameObject.AddComponent<Image>();
                _scoutFrames[i].color = UiFactory.Border;
                _scoutFrames[i].raycastTarget = false;
                _scoutFills[i] = UiFactory.FillPanel(box, "Bg", UiFactory.PanelBg, 1f);
                _scoutTitles[i] = UiFactory.Text(box, "Title", "?", 7.6f, UiFactory.TextMain, TextAlignmentOptions.Center, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(0f, 10.2f));
                _scoutSubs[i] = UiFactory.Text(box, "Sub", "", 6.2f, UiFactory.TextDim, TextAlignmentOptions.Center, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -11.5f), new Vector2(0f, 9f));
                // 已看后的图标布局：房间图标在左（x3..19），醒法角标在右（x66..78），
                // 右侧两行小图标 + 数字（油壶行 / 旧物行，x22..62），互不重叠。
                _scoutRoomIcons[i] = CreateScoutIcon(box, "RoomIcon", new Vector2(3f, -3f), new Vector2(16f, 16f));
                _scoutWakeIcons[i] = CreateScoutIcon(box, "WakeIcon", new Vector2(66f, -8f), new Vector2(12f, 12f));
                _scoutToolIcons[i] = CreateScoutIcon(box, "ToolIcon", new Vector2(22f, -1.5f), new Vector2(9f, 9f));
                _scoutRelicIcons[i] = CreateScoutIcon(box, "RelicIcon", new Vector2(22f, -11.5f), new Vector2(9f, 9f));
                _scoutToolTexts[i] = UiFactory.Text(box, "ToolNum", "", 6.2f, UiFactory.TextMain, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -1.5f), new Vector2(30f, 9f));
                _scoutRelicTexts[i] = UiFactory.Text(box, "RelicNum", "", 6.2f, UiFactory.TextMain, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -11.5f), new Vector2(30f, 9f));
                _scoutToolTexts[i].gameObject.SetActive(false);
                _scoutRelicTexts[i].gameObject.SetActive(false);
            }

            // 引导句与键帽提示条：从底部（选项条高 36 上方）锚定并留明确间距：
            // 键帽条 37.5..46（与选项条间隔 1.5），引导句 47.5..55.5（与键帽条间隔 1.5）；
            // 虚拟高度 156 / 180 时都在「前路」条（底边 top-98.5）下方，不重叠也不被选项条盖住。
            _tutorialText = UiFactory.Text(root, "Tutorial", "", 6.6f, UiFactory.Gold, TextAlignmentOptions.Left, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(10f, 47.5f), new Vector2(302f, 8f));
            _keyHintBar = new HintBar(root, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(10f, 37.5f), 6f, false, false, true);

            // —— 底部选项条（高 36）——
            _optionsBar = UiFactory.Rect(root, "OptionsBar", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 36f));
            var barBg = _optionsBar.gameObject.AddComponent<Image>();
            barBg.color = UiFactory.PanelBg;
            barBg.raycastTarget = false;
            UiFactory.Panel(_optionsBar, "TopLine", UiFactory.Border, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 1f));
            for (var i = 0; i < 3; i++)
            {
                var opt = UiFactory.Rect(_optionsBar, "Option" + i, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -4f), new Vector2(99f, 28f));
                _optRoots[i] = opt;
                _optFrames[i] = opt.gameObject.AddComponent<Image>();
                _optFrames[i].color = UiFactory.Border;
                _optFrames[i].raycastTarget = false;
                _optFills[i] = UiFactory.FillPanel(opt, "Bg", UiFactory.PanelLight, 1f);
                _optMarks[i] = UiFactory.Panel(opt, "SelMark", UiFactory.Gold, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(-2f, 2f));
                _optTitles[i] = UiFactory.Text(opt, "Title", "", 8.6f, UiFactory.TextMain, TextAlignmentOptions.Center, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -3f), new Vector2(-4f, 12f));
                _optSubs[i] = UiFactory.Text(opt, "Sub", "", 6.4f, UiFactory.TextDim, TextAlignmentOptions.Center, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -15f), new Vector2(-6f, 11f));
                // 选项内的数字键帽（键盘直选 1/2/3）；手柄模式隐藏。
                var optTopLeft = new Vector2(0f, 1f);
                var digit = UiFactory.Box(opt, "Digit", UiFactory.PanelBg, UiFactory.Border, optTopLeft, optTopLeft, optTopLeft, new Vector2(4f, -9f), new Vector2(9f, 9f));
                _optDigitFrames[i] = digit.GetComponent<Image>();
                _optDigitTexts[i] = UiFactory.FillText(digit, "Num", (i + 1).ToString(), 6.2f, UiFactory.TextMain, TextAlignmentOptions.Center, 0f);
                opt.gameObject.SetActive(false);
            }

            // 看前路预览确认条（预览时替代选项按钮）
            _previewPanel = UiFactory.Rect(_optionsBar, "Preview", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -3f), new Vector2(-12f, 30f));
            _previewFrame = _previewPanel.gameObject.AddComponent<Image>();
            _previewFrame.color = UiFactory.Gold;
            _previewFrame.raycastTarget = false;
            UiFactory.FillPanel(_previewPanel, "Bg", UiFactory.PanelLight, 1f);
            _previewTitle = UiFactory.Text(_previewPanel, "Title", "花 1 格油看前路？", 9f, UiFactory.TextMain, TextAlignmentOptions.Center, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -3f), new Vector2(0f, 13f));
            // 预览确认 / 取消键帽提示：居中，位于标题下方（y = -16，高 14，正好收在 30 高的预览条内）。
            _previewBar = new HintBar(_previewPanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16.5f), 6f, true, false, true);
            _previewPanel.gameObject.SetActive(false);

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

            var on = _gc.Screen == "platform" && _gc.Trip != null;
            if (!on)
            {
                if (_canvas.gameObject.activeSelf) _canvas.gameObject.SetActive(false);
                _visitActive = false;
                return;
            }
            if (!_visitActive)
            {
                _visitActive = true;
                _optionsKey = "";
                _selected = 0;
                _noticeUntil = 0f;
                _noticeText = null;
                _keyHintSig = "";
                _previewSig = "";
                _digitMask = DigitMask();
                _canvas.gameObject.SetActive(true);
                Refresh();
            }
            HandleInput();
            if (_gc == null || _gc.Screen != "platform" || _gc.Trip == null) return;
            UpdateDynamic();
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
            if (_gc.Screen != "platform")
            {
                if (_canvas != null && _canvas.gameObject.activeSelf) _canvas.gameObject.SetActive(false);
                _visitActive = false;
                return;
            }
            Refresh();
        }

        private void Refresh()
        {
            if (_gc == null || _gc.Screen != "platform" || _gc.Trip == null) return;
            var data = _gc.GetPlatformData();
            if (data == null) return;
            _data = data;
            _scouted = _gc.Trip.Scouted;
            _previewOn = _gc.ScoutPreviewOn;
            _previewAfter = -1;
            _oilNow = data.Oil;
            _need = data.Need;
            _have = data.Have;
            _margin = data.Margin;
            if (_previewOn)
            {
                var pv = _gc.GetScoutPreview();
                if (pv != null)
                {
                    _previewAfter = pv.OilAfter;
                    _need = pv.Need;
                    _have = pv.OilAfter;
                    _margin = pv.MarginAfter;
                }
            }
            _levelText.text = "第 " + (_gc.Trip.LevelIndex + 1) + " 层 · " + data.LevelName + " 井台";

            // 灯油格上的余量标注：下一层用 N 格的括线
            var bracketW = _need > 0 ? _need * 11f + (_need - 1) * 2f : 0f;
            _marginBracket.rectTransform.sizeDelta = new Vector2(bracketW, 2f);
            _marginBracket.gameObject.SetActive(_need > 0);

            RenderMemory(data);

            // 灯灵三句（固定顺序：余量、预感、记忆；空句不出）
            var line = 0;
            if (data.Lines != null)
            {
                foreach (var entry in data.Lines)
                {
                    if (line == _lineTexts.Length) break;
                    if (!string.IsNullOrEmpty(entry?.Text)) _lineTexts[line++].text = entry.Text;
                }
            }
            while (line < _lineTexts.Length) _lineTexts[line++].text = "";

            RenderScout(data);

            // 选项：确认看前路后只剩「继续下潜」
            _options.Clear();
            if (data.Options != null)
            {
                for (var i = 0; i < data.Options.Count; i++)
                {
                    var o = data.Options[i];
                    if (o == null) continue;
                    if (_scouted && o.Id != "descend") continue;
                    _options.Add(o);
                }
            }
            var key = "";
            for (var i = 0; i < _options.Count; i++) key += _options[i].Id + ";";
            if (key != _optionsKey)
            {
                _optionsKey = key;
                _selected = 0;
                for (var i = 0; i < _options.Count; i++)
                {
                    if (_options[i].Enabled) { _selected = i; break; }
                }
            }
            if (_selected >= _options.Count) _selected = Mathf.Max(0, _options.Count - 1);
            RenderOptions();
            _previewPanel.gameObject.SetActive(_previewOn);
            UpdateDynamic();
        }

        private void RenderMemory(PlatformData data)
        {
            for (var i = 0; i < 3; i++)
            {
                var icon = FindIcon(data, i);
                var recalled = icon != null && icon.Recalled;
                var next = icon != null && icon.AvailableNext && !recalled;
                var sprite = ArtLibrary.Get("icon_memory_" + (i + 1));
                var hasIcon = sprite != null;
                _memFills[i].color = recalled ? UiFactory.Gold : (next ? UiFactory.PanelLight : UiFactory.OilEmpty);
                _memLabels[i].color = recalled ? UiFactory.Bg : (next ? UiFactory.Cyan : UiFactory.TextDim);
                _memLabels[i].gameObject.SetActive(!hasIcon);
                _memIcons[i].sprite = sprite;
                _memIcons[i].enabled = hasIcon;
                _memIcons[i].color = recalled ? UiFactory.Bg : (next ? UiFactory.Cyan : MemLockedTint);
                _memFrames[i].color = next ? UiFactory.Cyan : UiFactory.Border;
            }
        }

        private static MemoryIcon FindIcon(PlatformData data, int index)
        {
            if (data == null || data.MemoryIcons == null) return null;
            var id = "m" + (index + 1);
            for (var k = 0; k < data.MemoryIcons.Count; k++)
            {
                var icon = data.MemoryIcons[k];
                if (icon != null && icon.Id == id) return icon;
            }
            return null;
        }

        private void RenderScout(PlatformData data)
        {
            var facts = data.ScoutFacts;
            var scouted = facts != null;
            var count = Mathf.Clamp(data.Need, 0, 3);
            _scoutCaption.gameObject.SetActive(count > 0);
            var oilSprite = ArtLibrary.Get("item_oil_pot");
            var relicSprite = ArtLibrary.Get("icon_sub_relic");
            for (var i = 0; i < 3; i++)
            {
                var on = i < count;
                _scoutBoxes[i].gameObject.SetActive(on);
                if (!on) continue;
                ScoutRoomFact fact = scouted && facts.Rooms != null && i < facts.Rooms.Count ? facts.Rooms[i] : null;
                if (!scouted || fact == null)
                {
                    ShowScoutPlain(i);
                    continue;
                }
                var roomSprite = ArtLibrary.Get("icon_room_" + fact.Type);
                var hasWake = !string.IsNullOrEmpty(fact.Wake);
                var wakeSprite = hasWake ? ArtLibrary.Get("icon_wake_" + fact.Wake) : null;
                var useIcons = roomSprite != null && (!hasWake || wakeSprite != null);
                if (fact.HasTool && oilSprite == null) useIcons = false;
                if (fact.RelicCount > 0 && relicSprite == null) useIcons = false;
                if (!useIcons)
                {
                    ShowScoutText(i, fact);
                    continue;
                }
                _scoutTitles[i].text = "";
                _scoutTitles[i].gameObject.SetActive(false);
                _scoutSubs[i].text = "";
                _scoutSubs[i].gameObject.SetActive(false);
                _scoutFrames[i].color = fact.Type == "wick" ? UiFactory.Gold : UiFactory.Border;
                _scoutFills[i].color = UiFactory.PanelLight;
                SetScoutIcon(_scoutRoomIcons[i], roomSprite);
                SetScoutIcon(_scoutWakeIcons[i], hasWake ? wakeSprite : null);
                var toolOn = fact.HasTool;
                SetScoutIcon(_scoutToolIcons[i], toolOn ? oilSprite : null);
                _scoutToolTexts[i].text = toolOn ? (i + 1).ToString() : "";
                _scoutToolTexts[i].gameObject.SetActive(toolOn);
                var relicOn = fact.RelicCount > 0;
                SetScoutIcon(_scoutRelicIcons[i], relicOn ? relicSprite : null);
                _scoutRelicTexts[i].text = relicOn ? (i + 1) + "×" + fact.RelicCount : "";
                _scoutRelicTexts[i].gameObject.SetActive(relicOn);
            }
            if (scouted) _scoutCaption.text = "已看\n−1 油";
            else if (_previewOn) _scoutCaption.text = "确认后\n−1 油";
            else _scoutCaption.text = "看前路\n−1 油";
            _scoutCaption.color = scouted ? UiFactory.Gold : UiFactory.TextDim;
        }

        // 未看 / 无事实：只留「?」，隐藏并清掉所有图标与数字，底色 PanelBg。
        private void ShowScoutPlain(int i)
        {
            _scoutTitles[i].gameObject.SetActive(true);
            _scoutTitles[i].text = "?";
            _scoutTitles[i].color = UiFactory.TextDim;
            _scoutSubs[i].gameObject.SetActive(true);
            _scoutSubs[i].text = "";
            _scoutFrames[i].color = UiFactory.Border;
            _scoutFills[i].color = UiFactory.PanelBg;
            ClearScoutIcons(i);
        }

        // 缺图回退：保留原有文字标题（含 ·WakeName）与文字副标题。
        private void ShowScoutText(int i, ScoutRoomFact fact)
        {
            _scoutTitles[i].gameObject.SetActive(true);
            var title = RoomTypeName(fact.Type);
            if (!string.IsNullOrEmpty(fact.Wake)) title += "·" + WakeName(fact.Wake);
            _scoutTitles[i].text = title;
            _scoutTitles[i].color = UiFactory.TextMain;
            _scoutSubs[i].gameObject.SetActive(true);
            var sub = "";
            if (fact.HasTool) sub += "壶 " + (i + 1);
            if (fact.RelicCount > 0) sub += (sub.Length > 0 ? "  " : "") + "物 " + (i + 1) + "×" + fact.RelicCount;
            _scoutSubs[i].text = sub;
            _scoutFrames[i].color = fact.Type == "wick" ? UiFactory.Gold : UiFactory.Border;
            _scoutFills[i].color = UiFactory.PanelLight;
            ClearScoutIcons(i);
        }

        private static Image CreateScoutIcon(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var rt = UiFactory.Rect(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;
            img.enabled = false;
            img.gameObject.SetActive(false);
            return img;
        }

        private static void SetScoutIcon(Image img, Sprite sprite)
        {
            var on = sprite != null;
            img.sprite = sprite;
            img.enabled = on;
            if (img.gameObject.activeSelf != on) img.gameObject.SetActive(on);
        }

        private static void ResetScoutIcon(Image img)
        {
            img.sprite = null;
            img.enabled = false;
            if (img.gameObject.activeSelf) img.gameObject.SetActive(false);
        }

        private void ClearScoutIcons(int i)
        {
            ResetScoutIcon(_scoutRoomIcons[i]);
            ResetScoutIcon(_scoutWakeIcons[i]);
            ResetScoutIcon(_scoutToolIcons[i]);
            ResetScoutIcon(_scoutRelicIcons[i]);
            _scoutToolTexts[i].text = "";
            _scoutToolTexts[i].gameObject.SetActive(false);
            _scoutRelicTexts[i].text = "";
            _scoutRelicTexts[i].gameObject.SetActive(false);
        }

        private void RenderOptions()
        {
            var n = _options.Count;
            var w = n > 0 ? (UiFactory.RefW - 12f - (n - 1) * 5f) / n : 300f;
            for (var i = 0; i < 3; i++)
            {
                var on = i < n;
                _optRoots[i].gameObject.SetActive(on && !_previewOn);
                if (!on) continue;
                var opt = _options[i];
                _optRoots[i].anchoredPosition = new Vector2(6f + i * (w + 5f), -4f);
                _optRoots[i].sizeDelta = new Vector2(w, 28f);
                _optTitles[i].text = opt.Label;
                _optSubs[i].text = string.IsNullOrEmpty(opt.Sub) ? "" : opt.Sub;
                // 数字键帽只在键盘模式显示；有数字键帽时标题右移，避免压住芯片 / 与副标题重叠。
                var hasDigit = (_digitMask & (1 << i)) != 0;
                _optDigitFrames[i].gameObject.SetActive(hasDigit);
                if (!hasDigit)
                {
                    _optTitles[i].rectTransform.anchoredPosition = new Vector2(0f, -3f);
                    _optTitles[i].rectTransform.sizeDelta = new Vector2(-4f, 12f);
                }
                else
                {
                    _optTitles[i].rectTransform.anchoredPosition = new Vector2(5f, -3f);
                    _optTitles[i].rectTransform.sizeDelta = new Vector2(-18f, 12f);
                }
                var selected = i == _selected;
                _optFills[i].color = !opt.Enabled ? UiFactory.Bg : (selected ? UiFactory.PanelLight : UiFactory.PanelBg);
                _optFrames[i].color = !opt.Enabled ? UiFactory.Border : (selected ? UiFactory.Gold : UiFactory.Border);
                _optMarks[i].gameObject.SetActive(selected && opt.Enabled);
                _optTitles[i].color = !opt.Enabled ? UiFactory.TextDim : (selected ? UiFactory.TextMain : UiFactory.TextDim);
                _optSubs[i].color = !opt.Enabled ? UiFactory.WithAlpha(UiFactory.TextDim, 0.55f) : UiFactory.TextDim;
            }
        }

        private void HandleInput()
        {
            if (_gc == null || _gc.Trip == null || _gc.Paused) return;
            var input = InputBindings.Instance;
            // 看前路两段式：预览中只认确认 / 取消
            if (_gc.ScoutPreviewOn)
            {
                if (input.Pressed("confirm")) _gc.ConfirmScout();
                else if (input.Pressed("cancel")) _gc.CancelScout();
                return;
            }
            if (input.Pressed("use_item"))
            {
                var oilBefore = _gc.Oil;
                var result = _gc.UseOilPotOnPlatform();
                if (result.Ok) ShowNotice("用了油壶，灯油 +" + (result.Oil - oilBefore));
                else if (result.Reason == "oil_full") ShowNotice("灯油已满");
                else if (result.Reason == "no_oil_pot") ShowNotice("手里没有油壶");
                return;
            }
            var digit = input.PressedSlotDigit();
            if (digit >= 0)
            {
                if (digit < _options.Count) ActivateOption(digit);
                return;
            }
            if (input.Pressed("menu_left")) MoveSelection(-1);
            if (input.Pressed("menu_right")) MoveSelection(1);
            if (input.Pressed("confirm")) ActivateOption(_selected);
        }

        private void MoveSelection(int dir)
        {
            var n = _options.Count;
            if (n == 0) return;
            AudioFx.Play("ui_move", 0.45f);
            for (var step = 1; step <= n; step++)
            {
                var i = ((_selected + dir * step) % n + n) % n;
                if (_options[i].Enabled)
                {
                    _selected = i;
                    break;
                }
            }
            RenderOptions();
        }

        private void ActivateOption(int index)
        {
            if (index < 0 || index >= _options.Count) return;
            var opt = _options[index];
            if (!opt.Enabled)
            {
                AudioFx.Play("ui_move", 0.4f);
                ShowNotice(opt.Sub);
                return;
            }
            AudioFx.Play("ui_confirm", 0.45f);
            _selected = index;
            if (opt.Id == "scout" || opt.Id == "return" || opt.Id == "descend")
            {
                _gc.Choose(opt.Id);
            }
        }

        private void ShowNotice(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            _noticeText = text;
            _noticeUntil = Time.time + 2.5f;
        }

        // 预览确认条：设备 / 键位变了才重建。
        private void RefreshPreviewBar()
        {
            var input = InputBindings.Instance;
            var sig = (input.UsingGamepad ? "G" : "K") + "|" + input.GetKey("confirm") + input.GetKey("cancel");
            if (sig == _previewSig) return;
            _previewSig = sig;
            _previewBar.Clear();
            _previewBar.AddAction("confirm");
            _previewBar.AddText("确认（花 1 格油）");
            _previewBar.AddAction("cancel");
            _previewBar.AddText("取消");
        }

        // 底部键帽提示条（也承载金色 notice）：设备 / 状态 / 键位 / notice 变化才重建。
        private void RefreshKeyHint()
        {
            var input = InputBindings.Instance;
            var noticeOn = Time.time < _noticeUntil && !string.IsNullOrEmpty(_noticeText);
            var oilGain = TripRules.HasOilPot(_gc.Trip)
                ? Mathf.Clamp(Tuning.OilMax - _oilNow, 0, Tuning.OilPot) : 0;
            var sig = (input.UsingGamepad ? "G" : "K") + "|" + _options.Count + "|" + _digitMask + "|"
                + input.GetKey("menu_left") + input.GetKey("menu_right") + input.GetKey("confirm")
                + "|" + input.GetKey("use_item") + "|" + oilGain + "|" + (noticeOn ? _noticeText : "");
            if (sig == _keyHintSig) return;
            _keyHintSig = sig;
            _keyHintBar.Clear();
            if (noticeOn)
            {
                _keyHintBar.AddText(_noticeText, UiFactory.Gold);
                return;
            }
            _keyHintBar.AddAction("menu_left");
            _keyHintBar.AddAction("menu_right");
            _keyHintBar.AddText("选择");
            _keyHintBar.AddAction("confirm");
            _keyHintBar.AddText("确认");
            var anyDigit = false;
            for (var i = 0; i < _options.Count; i++)
            {
                if ((_digitMask & (1 << i)) == 0) continue;
                _keyHintBar.AddKey((i + 1).ToString());
                anyDigit = true;
            }
            if (anyDigit) _keyHintBar.AddText("直选");
            if (oilGain > 0)
            {
                _keyHintBar.AddAction("use_item");
                _keyHintBar.AddText("用油壶（+" + oilGain + " 油）");
            }
        }

        private void UpdateDynamic()
        {
            if (_gc == null || _gc.Screen != "platform" || _gc.Trip == null || _data == null) return;
            var trip = _gc.Trip;
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 8f);
            var hv = HudView.Instance;
            var hl = hv != null ? hv.ActiveHighlight : null;

            // 灯油格 + 余量标注
            _oil.Render(_oilNow, _have <= 1, _previewAfter, hl == "oil");
            if (_need <= 0)
            {
                _marginText.text = "你有 " + _have;
                _marginText.color = hl == "oil_margin" ? UiFactory.WithAlpha(UiFactory.Gold, 0.4f + 0.6f * pulse) : UiFactory.TextMain;
                _marginBracket.color = UiFactory.Border;
            }
            else if (_margin < 0)
            {
                _marginText.text = "下一层用 " + _need + " ｜ 你有 " + _have + " ｜ 差 " + (-_margin);
                _marginText.color = hl == "oil_margin" ? Color.Lerp(UiFactory.Red, UiFactory.Gold, pulse) : UiFactory.Red;
                _marginBracket.color = UiFactory.Red;
            }
            else if (_margin == 0)
            {
                _marginText.text = "下一层用 " + _need + " ｜ 你有 " + _have + " ｜ 余 " + _margin;
                _marginText.color = hl == "oil_margin" ? UiFactory.WithAlpha(UiFactory.Gold, 0.4f + 0.6f * pulse) : UiFactory.WithAlpha(UiFactory.Red, 0.35f + 0.65f * pulse);
                _marginBracket.color = UiFactory.WithAlpha(UiFactory.Red, 0.4f + 0.6f * pulse);
            }
            else
            {
                _marginText.text = "下一层用 " + _need + " ｜ 你有 " + _have + " ｜ 余 " + _margin;
                _marginText.color = hl == "oil_margin" ? UiFactory.WithAlpha(UiFactory.Gold, 0.4f + 0.6f * pulse) : UiFactory.TextMain;
                _marginBracket.color = UiFactory.WithAlpha(UiFactory.Cyan, 0.8f);
            }

            _pack.Render(trip.Pack, trip.Selected, false, false);
            _box.Render(trip.Box, false);

            // 记忆图标：本趟下一层能达成的那一个脉动
            for (var i = 0; i < 3; i++)
            {
                var icon = FindIcon(_data, i);
                if (icon != null && icon.AvailableNext && !icon.Recalled)
                {
                    _memFrames[i].color = UiFactory.WithAlpha(UiFactory.Cyan, 0.35f + 0.65f * pulse);
                }
            }

            // 引导句（来自 HudView）
            var tutorial = hv != null ? hv.CurrentTutorialLine : null;
            var tutText = !string.IsNullOrEmpty(tutorial) ? tutorial : "";
            if (_tutorialText.text != tutText) _tutorialText.text = tutText;
            if (_tutorialText.gameObject.activeSelf != (tutText.Length > 0)) _tutorialText.gameObject.SetActive(tutText.Length > 0);

            var digits = DigitMask();
            if (digits != _digitMask)
            {
                _digitMask = digits;
                RenderOptions();
            }

            if (_previewOn)
            {
                // 预览态只认确认 / 取消（由预览条自己的键帽提示承担）：隐藏底部键帽条并清掉残留 notice。
                _noticeUntil = 0f;
                _noticeText = null;
                if (_keyHintBar.Root.gameObject.activeSelf) _keyHintBar.Root.gameObject.SetActive(false);
                _keyHintSig = "";
                _previewFrame.color = UiFactory.WithAlpha(UiFactory.Gold, 0.45f + 0.55f * pulse);
                RefreshPreviewBar();
                _previewTitle.text = _margin <= 0 ? "花 1 格油看前路？下潜前需要补油" : "花 1 格油看前路？";
                _previewTitle.color = hl == "scout" ? UiFactory.WithAlpha(UiFactory.Cyan, 0.4f + 0.6f * pulse) : UiFactory.TextMain;
                return;
            }

            if (!_keyHintBar.Root.gameObject.activeSelf) _keyHintBar.Root.gameObject.SetActive(true);
            RefreshKeyHint();

            // 引导高亮：选项条 / 看前路选项
            for (var i = 0; i < 3; i++)
            {
                if (i >= _options.Count) continue;
                if (!_optRoots[i].gameObject.activeSelf) continue;
                var opt = _options[i];
                var selected = i == _selected;
                var optHl = hl == "options";
                var scoutHl = hl == "scout" && opt.Id == "scout";
                if (optHl) _optFrames[i].color = UiFactory.WithAlpha(UiFactory.Gold, 0.4f + 0.6f * pulse);
                else if (scoutHl) _optFrames[i].color = UiFactory.WithAlpha(UiFactory.Cyan, 0.4f + 0.6f * pulse);
                else _optFrames[i].color = !opt.Enabled ? UiFactory.Border : (selected ? UiFactory.Gold : UiFactory.Border);

                if (scoutHl) _optTitles[i].color = UiFactory.WithAlpha(UiFactory.Cyan, 0.4f + 0.6f * pulse);
                else _optTitles[i].color = !opt.Enabled ? UiFactory.TextDim : (selected ? UiFactory.TextMain : UiFactory.TextDim);

                _optMarks[i].gameObject.SetActive(selected && opt.Enabled);
            }
        }

        private static string RoomTypeName(string type)
        {
            switch (type)
            {
                case "relic": return "旧物屋";
                case "rock": return "落石廊";
                case "water": return "水屋";
                case "wind": return "风屋";
                case "shadow": return "影屋";
                case "root": return "根屋";
                case "wick": return "灯芯房";
                default: return "?";
            }
        }

        private static string WakeName(string wake)
        {
            switch (wake)
            {
                case "rock": return "落石";
                case "water": return "涨水";
                case "wind": return "起风";
                case "shadow": return "井影";
                case "root": return "根须";
                default: return wake;
            }
        }
    }
}
