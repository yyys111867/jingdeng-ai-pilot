// 暂停 / 设置面板（设计 18.1）：任何屏幕按 pause 打开，再按 pause 或 cancel 关闭。
// 面板打开期间 GameController.Paused = true：房间模拟冻结、InputBindings 全局挂起（其他界面不响应输入）；
// 面板自己用原始键盘查询（InputBindings.PressedAnyKey / RawPressedAction）。
// 内容：16 个动作的改键（↑/↓ 选行，confirm / interact 进入等待按键，Esc 取消捕获；冲突与系统保留键拒绝并提示）、
// 灯灵说话频率三档、首趟引导开关、恢复默认键位。全部运行时用 UiFactory 创建。

using System.Collections.Generic;
using JingDeng.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace JingDeng.Game
{
    public sealed class SettingsUI : MonoBehaviour
    {
        private const int ActionCount = 16;
        private const int RowFreq = 16;
        private const int RowTutorial = 17;
        private const int RowVolume = 18;
        private const int RowReset = 19;
        private const int RowTotal = 20;

        private GameController _gc;
        private bool _bound;
        private bool _open;
        private bool _capturing;
        private int _selected;
        // 面板自己的原始按键边沿检测（isPressed 前后帧对比）：不依赖 wasPressedThisFrame，挂起期间也可用。
        private readonly HashSet<string> _prevHeldActions = new HashSet<string>();
        private Key _prevCaptureKey = Key.None;

        private Canvas _canvas;
        private TextMeshProUGUI _message;
        private float _messageUntil;
        private HintBar _footer;
        private string _footerSig = "";
        private bool _footerGamepad;

        private readonly Image[] _rowBgs = new Image[ActionCount];
        private readonly TextMeshProUGUI[] _rowNames = new TextMeshProUGUI[ActionCount];
        private readonly Image[] _keyCapsBg = new Image[ActionCount];
        private readonly TextMeshProUGUI[] _keyTexts = new TextMeshProUGUI[ActionCount];

        private Image _freqBg;
        private TextMeshProUGUI _freqLabel;
        private TextMeshProUGUI _freqValue;
        private Image _tutBg;
        private TextMeshProUGUI _tutLabel;
        private TextMeshProUGUI _tutValue;
        private Image _volBg;
        private TextMeshProUGUI _volLabel;
        private TextMeshProUGUI _volValue;
        private Image _resetBg;
        private TextMeshProUGUI _resetLabel;
        private HintBar _resetBar;
        private string _resetSig = "";

        public bool IsOpen => _open;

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
            _canvas = UiFactory.CreateCanvas("SettingsCanvas", 40);
            var root = (RectTransform)_canvas.transform;
            UiFactory.FillPanel(root, "Backdrop", UiFactory.WithAlpha(UiFactory.Bg, 0.86f), 0f);

            var half = new Vector2(0.5f, 0.5f);
            // 面板 300×150：能装进 16:9 的 320×180 参考画布，也能装进较扁的编辑器 Game 视图（虚拟高度约 157）。
            var panel = UiFactory.Box(root, "Panel", UiFactory.WithAlpha(UiFactory.PanelBg, 0.99f), UiFactory.Border, half, half, half, Vector2.zero, new Vector2(300f, 150f));
            var topLeft = new Vector2(0f, 1f);

            // 标题与消息（冲突 / 绑定结果 / 存盘提示）
            UiFactory.Text(panel, "Title", "暂停 · 设置", 9.5f, UiFactory.Gold, TextAlignmentOptions.Left, topLeft, topLeft, topLeft, new Vector2(8f, -3f), new Vector2(110f, 12f));
            _message = UiFactory.Text(panel, "Message", "", 7f, UiFactory.Teal, TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -3.5f), new Vector2(190f, 11f));

            // 16 个动作：双列 8 行（左列 0–7，右列 8–15）
            for (var i = 0; i < ActionCount; i++)
            {
                var col = i / 8;
                var row = i % 8;
                var x = 8f + col * 146f;
                var y = -(15.5f + row * 9.4f);
                var frame = UiFactory.Rect(panel, "Row" + i, topLeft, topLeft, topLeft, new Vector2(x, y), new Vector2(138f, 8.8f));
                _rowBgs[i] = frame.gameObject.AddComponent<Image>();
                _rowBgs[i].color = UiFactory.WithAlpha(UiFactory.PanelLight, 0.35f);
                _rowBgs[i].raycastTarget = false;
                _rowNames[i] = UiFactory.Text(frame, "Name", "", 7f, UiFactory.TextMain, TextAlignmentOptions.Left, topLeft, topLeft, topLeft, new Vector2(4f, -0.2f), new Vector2(92f, 8.4f));
                var cap = UiFactory.Box(frame, "KeyCap", UiFactory.PanelBg, UiFactory.Border, topLeft, topLeft, topLeft, new Vector2(98f, -0.2f), new Vector2(36f, 8.4f));
                _keyCapsBg[i] = cap.GetComponent<Image>();
                _keyTexts[i] = UiFactory.FillText(cap, "Key", "", 6.4f, UiFactory.TextMain, TextAlignmentOptions.Center, 0f);
            }

            // 四个选项行：灯灵说话频率、首趟引导、音量、恢复默认键位
            BuildOptionRow(panel, "Freq", -(91.5f), "灯灵说话频率", out _freqBg, out _freqLabel, out _freqValue);
            BuildOptionRow(panel, "Tutorial", -(102.3f), "首趟引导", out _tutBg, out _tutLabel, out _tutValue);
            BuildOptionRow(panel, "Volume", -(113.1f), "音量", out _volBg, out _volLabel, out _volValue);

            // 恢复默认键位：值文字改成键帽提示条 [confirm] 恢复默认
            var resetFrame = UiFactory.Rect(panel, "ResetRow", topLeft, topLeft, topLeft, new Vector2(8f, -123.9f), new Vector2(284f, 10.6f));
            _resetBg = resetFrame.gameObject.AddComponent<Image>();
            _resetBg.color = UiFactory.WithAlpha(UiFactory.PanelLight, 0.35f);
            _resetBg.raycastTarget = false;
            _resetLabel = UiFactory.Text(resetFrame, "Label", "恢复默认键位", 7f, UiFactory.TextMain, TextAlignmentOptions.Left, topLeft, topLeft, topLeft, new Vector2(4f, -0.8f), new Vector2(120f, 9f));
            _resetBar = new HintBar(resetFrame, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-4f, -0.85f), 6.2f, false, false, true);

            // 底部键帽提示条（居中，紧凑高 8.9；y = -136.5..-145.4，收在 150 面板内）
            _footer = new HintBar(panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -136.5f), 6.4f, true, false, true);

            _canvas.gameObject.SetActive(false);
        }

        private static void BuildOptionRow(RectTransform panel, string name, float y, string label, out Image bg, out TextMeshProUGUI labelText, out TextMeshProUGUI valueText)
        {
            var topLeft = new Vector2(0f, 1f);
            var frame = UiFactory.Rect(panel, name + "Row", topLeft, topLeft, topLeft, new Vector2(8f, y), new Vector2(284f, 10.6f));
            bg = frame.gameObject.AddComponent<Image>();
            bg.color = UiFactory.WithAlpha(UiFactory.PanelLight, 0.35f);
            bg.raycastTarget = false;
            labelText = UiFactory.Text(frame, "Label", label, 7f, UiFactory.TextMain, TextAlignmentOptions.Left, topLeft, topLeft, topLeft, new Vector2(4f, -0.8f), new Vector2(120f, 9f));
            valueText = UiFactory.Text(frame, "Value", "", 7f, UiFactory.TextDim, TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-4f, -0.8f), new Vector2(160f, 9f));
        }

        private void Update()
        {
            if (_gc == null)
            {
                _gc = GameController.Instance;
                if (_gc != null) Bind();
            }
            if (_gc == null) return;

            if (!_open)
            {
                var openEdge = RawEdge("pause");
                SnapshotRawHeld();
                if (openEdge && !_gc.Paused) Open();
                return;
            }
            if (!_canvas.gameObject.activeSelf) _canvas.gameObject.SetActive(true);

            if (_messageUntil > 0f && Time.time >= _messageUntil)
            {
                _messageUntil = 0f;
                _message.text = "";
            }

            // 设备切换（键盘 / 手柄）时刷新底部与「恢复默认」键帽（挂起期间 Poll 仍会检测设备）
            var gamepadNow = InputBindings.Instance.UsingGamepad;
            if (gamepadNow != _footerGamepad)
            {
                _footerGamepad = gamepadNow;
                RefreshFooter();
                RefreshResetHint();
            }

            if (_capturing)
            {
                HandleCapture();
                SnapshotRawHeld();
                return;
            }

            var input = InputBindings.Instance;
            if (RawEdge("pause") || RawEdge("cancel"))
            {
                SnapshotRawHeld();
                Close();
                return;
            }
            HandleNavigation(input);
            SnapshotRawHeld();
            RefreshDynamic();
        }

        // 原始按键边沿：本帧按住、上一帧没按住。
        private bool RawEdge(string action)
        {
            return InputBindings.Instance.RawHeldAction(action) && !_prevHeldActions.Contains(action);
        }

        private void SnapshotRawHeld()
        {
            _prevHeldActions.Clear();
            var input = InputBindings.Instance;
            for (var i = 0; i < InputBindings.Actions.Length; i++)
            {
                var action = InputBindings.Actions[i];
                if (input.RawHeldAction(action)) _prevHeldActions.Add(action);
            }
        }

        private void Bind()
        {
            if (_bound || _gc == null) return;
            _bound = true;
            _gc.StateChanged += OnStateChanged;
        }

        private void Unbind()
        {
            if (!_bound || _gc == null) return;
            _bound = false;
            _gc.StateChanged -= OnStateChanged;
        }

        private void OnStateChanged()
        {
            if (_open) RefreshRows();
        }

        // —— 开关 ——

        private void Open()
        {
            _open = true;
            _capturing = false;
            _selected = 0;
            _message.text = "";
            _messageUntil = 0f;
            _canvas.gameObject.SetActive(true);
            _gc.SetPaused(true);
            _footerGamepad = InputBindings.Instance.UsingGamepad;
            SnapshotRawHeld();
            RefreshRows();
        }

        private void Close()
        {
            _open = false;
            _capturing = false;
            _message.text = "";
            _messageUntil = 0f;
            _canvas.gameObject.SetActive(false);
            _gc.SetPaused(false);
            _gc.NotifyStateChanged();
            SnapshotRawHeld();
        }

        // —— 导航与操作 ——

        private void HandleNavigation(InputBindings input)
        {
            if (RawEdge("climb_up")) MoveSelection(-1);
            if (RawEdge("climb_down")) MoveSelection(1);

            // 菜单左右：动作行在两列间跳；频率行循环三档；引导行切换；音量行循环四档
            if (RawEdge("menu_left"))
            {
                if (_selected >= 8 && _selected < ActionCount) { _selected -= 8; RefreshRows(); }
                else if (_selected == RowFreq) CycleFreq();
                else if (_selected == RowTutorial) ToggleTutorial();
                else if (_selected == RowVolume) CycleVolume();
            }
            if (RawEdge("menu_right"))
            {
                if (_selected < 8) { _selected += 8; RefreshRows(); }
                else if (_selected == RowFreq) CycleFreq();
                else if (_selected == RowTutorial) ToggleTutorial();
                else if (_selected == RowVolume) CycleVolume();
            }

            if (RawEdge("confirm") || RawEdge("interact"))
            {
                Activate(_selected);
            }
        }

        private void MoveSelection(int delta)
        {
            AudioFx.Play("ui_move", 0.45f);
            _selected = (_selected + delta + RowTotal) % RowTotal;
            if (_messageUntil > 0f)
            {
                _message.text = "";
                _messageUntil = 0f;
            }
            RefreshRows();
        }

        private void Activate(int index)
        {
            if (index < 0 || index >= RowTotal) return;
            if (index < ActionCount)
            {
                AudioFx.Play("ui_confirm", 0.45f);
                _capturing = true;
                // 刚按下的确认键若还按着，不算作要绑定的新键
                _prevCaptureKey = InputBindings.Instance.RawHeldAnyKey();
                _message.text = "";
                _messageUntil = 0f;
                RefreshRows();
                return;
            }
            if (index == RowFreq) CycleFreq();
            else if (index == RowTutorial) ToggleTutorial();
            else if (index == RowVolume) CycleVolume();
            else if (index == RowReset) ResetDefaults();
        }

        private void HandleCapture()
        {
            var input = InputBindings.Instance;
            // 手柄取消（B）或键盘 Esc 退出捕获；捕获绑定本身仍只读键盘。
            if (RawEdge("cancel"))
            {
                _capturing = false;
                _prevCaptureKey = Key.None;
                RefreshRows();
                return;
            }
            var held = input.RawHeldAnyKey();
            if (held == Key.None)
            {
                _prevCaptureKey = Key.None;
                return;
            }
            if (held == _prevCaptureKey) return;
            _prevCaptureKey = held;
            var key = held;

            // 捕获期间 Esc 取消捕获（不关闭面板）
            if (key == Key.Escape)
            {
                _capturing = false;
                RefreshRows();
                return;
            }

            var action = InputBindings.Actions[_selected];
            if (InputBindings.IsReservedKey(key))
            {
                _capturing = false;
                SetMessage("系统保留键，不能绑定", UiFactory.Red, 6f);
                RefreshRows();
                return;
            }
            var conflict = input.FindConflict(key, action);
            if (conflict != null)
            {
                _capturing = false;
                SetMessage("已被『" + ActionName(conflict) + "』占用", UiFactory.Red, 6f);
                RefreshRows();
                return;
            }

            input.SetKey(action, key);
            input.Save(_gc.Save);
            SaveStore.Write(_gc.Save);
            _capturing = false;
            RefreshRows();
            _gc.NotifyStateChanged();
            SetMessage("已绑定 " + ActionName(action) + " = " + UiFactory.KeyLabel(key.ToString()), UiFactory.Teal, 6f);
        }

        private void CycleFreq()
        {
            AudioFx.Play("ui_confirm", 0.45f);
            var save = _gc.Save;
            if (save == null) return;
            var cur = string.IsNullOrEmpty(save.SpiritFreq) ? "normal" : save.SpiritFreq;
            var next = cur == "quiet" ? "normal" : (cur == "normal" ? "chatty" : "quiet");
            save.SpiritFreq = next;
            SaveStore.Write(save);
            _capturing = false;
            SetMessage("灯灵说话频率：" + FreqName(next), UiFactory.Teal, 4f);
            RefreshRows();
        }

        private void ToggleTutorial()
        {
            AudioFx.Play("ui_confirm", 0.45f);
            var save = _gc.Save;
            if (save == null) return;
            save.TutorialOn = !save.TutorialOn;
            SaveStore.Write(save);
            _capturing = false;
            SetMessage("首趟引导：" + (save.TutorialOn ? "开" : "关"), UiFactory.Teal, 4f);
            RefreshRows();
        }

        private void CycleVolume()
        {
            var cur = Mathf.Clamp(AudioFx.Level, 0, 3);
            var next = (cur + 1) % 4;
            // 音量档位存表现层独立 PlayerPrefs 键，不写 SaveData / SaveStore。
            AudioFx.SetLevel(next);
            // 静音档下 SetLevel(0) 后再播，自然无声（源仍 playing=True）。
            AudioFx.Play("ui_confirm", 0.45f);
            _capturing = false;
            SetMessage("音量：" + VolumeName(next), UiFactory.Teal, 4f);
            RefreshRows();
        }

        private void ResetDefaults()
        {
            var input = InputBindings.Instance;
            input.LoadDefaults();
            input.Save(_gc.Save);
            SaveStore.Write(_gc.Save);
            _capturing = false;
            RefreshRows();
            _gc.NotifyStateChanged();
            SetMessage("键位已恢复默认", UiFactory.Teal, 6f);
        }

        private void SetMessage(string text, Color color, float seconds)
        {
            _message.text = text ?? "";
            _message.color = color;
            _messageUntil = Time.time + seconds;
        }

        // —— 刷新 ——

        private void RefreshRows()
        {
            if (_gc == null) return;
            var input = InputBindings.Instance;
            for (var i = 0; i < ActionCount; i++)
            {
                var action = InputBindings.Actions[i];
                var actionName = ActionName(action);
                var selected = i == _selected;
                var capturingThis = _capturing && selected;

                _rowNames[i].text = actionName;
                _rowNames[i].color = selected ? UiFactory.Gold : UiFactory.TextMain;
                _rowBgs[i].color = selected ? UiFactory.WithAlpha(UiFactory.Gold, 0.22f) : UiFactory.WithAlpha(UiFactory.PanelLight, 0.35f);

                if (capturingThis)
                {
                    _keyTexts[i].text = "按键…";
                    _keyTexts[i].color = UiFactory.Gold;
                    _keyCapsBg[i].color = UiFactory.Gold;
                }
                else
                {
                    var key = input.GetKey(action);
                    _keyTexts[i].text = UiFactory.KeyLabel(key.ToString());
                    _keyTexts[i].color = selected ? UiFactory.Gold : UiFactory.TextMain;
                    _keyCapsBg[i].color = selected ? UiFactory.Gold : UiFactory.Border;
                }
            }

            RefreshOptionRow(RowFreq, _freqBg, _freqLabel, _freqValue);
            RefreshOptionRow(RowTutorial, _tutBg, _tutLabel, _tutValue);
            RefreshOptionRow(RowVolume, _volBg, _volLabel, _volValue);
            RefreshOptionRow(RowReset, _resetBg, _resetLabel, null);

            var save = _gc.Save;
            var freq = save == null || string.IsNullOrEmpty(save.SpiritFreq) ? "normal" : save.SpiritFreq;
            _freqValue.text = FreqRich(freq);
            var tutorialOn = save == null || save.TutorialOn;
            _tutValue.text = tutorialOn ? "开" : "关";
            _tutValue.color = tutorialOn ? UiFactory.Teal : UiFactory.TextDim;
            var volume = Mathf.Clamp(AudioFx.Level, 0, 3);
            _volValue.text = VolumeRich(volume);

            RefreshResetHint();
            RefreshFooter();
        }

        // 底部键帽提示条：捕获态金色强调；设备或键位变化才重建（只在状态变化 / 设备切换时调用）。
        private void RefreshFooter()
        {
            var input = InputBindings.Instance;
            var sig = (_capturing ? "C" : "N") + (input.UsingGamepad ? "G" : "K");
            if (!input.UsingGamepad)
            {
                sig += "|" + input.GetKey("climb_up") + input.GetKey("climb_down")
                    + input.GetKey("confirm") + input.GetKey("pause");
            }
            if (sig == _footerSig) return;
            _footerSig = sig;
            _footer.Clear();
            if (_capturing)
            {
                _footer.AddText("按下任意键绑定 ·", UiFactory.Gold);
                _footer.AddKey("Esc", UiFactory.Gold);
                _footer.AddText("取消捕获", UiFactory.Gold);
                return;
            }
            _footer.AddAction("climb_up");
            _footer.AddText("/");
            _footer.AddAction("climb_down");
            _footer.AddText("选择");
            _footer.AddAction("confirm");
            _footer.AddText("确认/修改");
            _footer.AddAction("pause");
            _footer.AddText("关闭");
        }

        // 「恢复默认键位」行右侧的键帽提示 [confirm] 恢复默认。
        private void RefreshResetHint()
        {
            var input = InputBindings.Instance;
            var sig = (input.UsingGamepad ? "G" : "K") + (input.UsingGamepad ? "" : input.GetKey("confirm").ToString());
            if (sig == _resetSig) return;
            _resetSig = sig;
            _resetBar.Clear();
            _resetBar.AddAction("confirm");
            _resetBar.AddText("恢复默认");
        }

        private void RefreshOptionRow(int index, Image bg, TextMeshProUGUI label, TextMeshProUGUI value)
        {
            var selected = index == _selected;
            bg.color = selected ? UiFactory.WithAlpha(UiFactory.Gold, 0.22f) : UiFactory.WithAlpha(UiFactory.PanelLight, 0.35f);
            label.color = selected ? UiFactory.Gold : UiFactory.TextMain;
            if (value != null) value.color = UiFactory.TextDim;
        }

        private void RefreshDynamic()
        {
            if (!_capturing) return;
            if (_selected < 0 || _selected >= ActionCount) return;
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
            var color = UiFactory.WithAlpha(UiFactory.Gold, 0.45f + 0.55f * pulse);
            _keyCapsBg[_selected].color = color;
            _keyTexts[_selected].color = color;
        }

        // 三档频率当前档高亮
        private static string FreqRich(string freq)
        {
            var gold = ColorUtility.ToHtmlStringRGB(UiFactory.Gold);
            var dim = ColorUtility.ToHtmlStringRGB(UiFactory.TextDim);
            var quiet = freq == "quiet" ? "<color=#" + gold + ">安静</color>" : "<color=#" + dim + ">安静</color>";
            var normal = freq == "normal" ? "<color=#" + gold + ">正常</color>" : "<color=#" + dim + ">正常</color>";
            var chatty = freq == "chatty" ? "<color=#" + gold + ">话多</color>" : "<color=#" + dim + ">话多</color>";
            return quiet + "  " + normal + "  " + chatty;
        }

        private static string VolumeRich(int level)
        {
            var gold = ColorUtility.ToHtmlStringRGB(UiFactory.Gold);
            var dim = ColorUtility.ToHtmlStringRGB(UiFactory.TextDim);
            var names = new[] { "静音", "低", "中", "高" };
            var parts = new string[4];
            for (var i = 0; i < 4; i++)
            {
                parts[i] = level == i
                    ? "<color=#" + gold + ">" + names[i] + "</color>"
                    : "<color=#" + dim + ">" + names[i] + "</color>";
            }
            return string.Join("  ", parts);
        }

        private static string VolumeName(int level)
        {
            switch (level)
            {
                case 0: return "静音";
                case 1: return "低";
                case 2: return "中";
                default: return "高";
            }
        }

        private static string FreqName(string freq)
        {
            if (freq == "quiet") return "安静";
            if (freq == "chatty") return "话多";
            return "正常";
        }

        private static string ActionName(string action)
        {
            switch (action)
            {
                case "move_left": return "向左移动";
                case "move_right": return "向右移动";
                case "climb_up": return "向上 / 爬梯上";
                case "climb_down": return "向下 / 爬梯下";
                case "jump": return "跳跃";
                case "interact": return "交互 / 拾取";
                case "select_slot": return "背篓选格";
                case "use_item": return "使用用具";
                case "toggle_box": return "灯匣面板";
                case "veil": return "掩灯";
                case "discard": return "丢弃";
                case "pause": return "暂停 / 设置";
                case "confirm": return "确认";
                case "cancel": return "取消";
                case "menu_left": return "菜单向左";
                case "menu_right": return "菜单向右";
                default: return action;
            }
        }
    }
}
