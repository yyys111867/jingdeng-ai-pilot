// 灯匣面板（18.1）：GameController.BoxOpen 时显示。面板内 ←/→ 选背篓格（SelectSlot），
// E / 确认键 放入或取出（BoxSwap）。GameController 在面板打开时已经处理了 interact（默认 E）
// 与 Tab 开关，所以这里只在 confirm 不是由 interact 同一键触发时调用 BoxSwap，避免一帧换两次。

using JingDeng.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JingDeng.Game
{
    public sealed class BoxPanelUI : MonoBehaviour
    {
        private GameController _gc;
        private bool _bound;
        private Canvas _canvas;
        private RectTransform _panel;
        private PackStrip _pack;
        private BoxCell _box;
        private HintBar _subBar;
        private TextMeshProUGUI _infoText;
        private TextMeshProUGUI _rejectText;
        private TextMeshProUGUI _pauseText;
        private string _hintLine;
        private float _hintUntil;
        private string _hintSig = "";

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
            _canvas = UiFactory.CreateCanvas("BoxPanelCanvas", 30);
            var root = (RectTransform)_canvas.transform;
            UiFactory.FillPanel(root, "Backdrop", UiFactory.WithAlpha(UiFactory.Bg, 0.55f), 0f);

            // 居中面板
            var half = new Vector2(0.5f, 0.5f);
            _panel = UiFactory.Rect(root, "Panel", half, half, half, new Vector2(0f, 4f), new Vector2(244f, 108f));
            var frame = _panel.gameObject.AddComponent<Image>();
            frame.color = UiFactory.Border;
            frame.raycastTarget = false;
            UiFactory.FillPanel(_panel, "Bg", UiFactory.WithAlpha(UiFactory.PanelBg, 0.98f), 1f);

            UiFactory.Text(_panel, "Title", "灯匣", 11f, UiFactory.Gold, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, -4f), new Vector2(50f, 14f));
            // 暂停标识：看面板时房间时间停止（GameController.StepRoomFrame 在 BoxOpen 时不推进）。
            _pauseText = UiFactory.Text(_panel, "PauseNote", "已暂停 · 房间时间停止", 7f, UiFactory.Cyan, TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -5f), new Vector2(110f, 12f));
            _subBar = new HintBar(_panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, -18f), 6.8f, false, false);

            UiFactory.Text(_panel, "PackLabel", "背篓", 7f, UiFactory.TextDim, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -36f), new Vector2(120f, 9f));
            _pack = new PackStrip(_panel, "BoxPackStrip", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -46f), 28f, 4f, 9f);

            UiFactory.Text(_panel, "Arrow", "→", 12f, UiFactory.TextDim, TextAlignmentOptions.Center, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(142f, -52f), new Vector2(20f, 16f));
            UiFactory.Text(_panel, "BoxLabel", "灯匣", 7f, UiFactory.TextDim, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(176f, -36f), new Vector2(40f, 9f));
            _box = new BoxCell(_panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(176f, -46f), 28f, 9f);

            _infoText = UiFactory.Text(_panel, "Info", "", 7.5f, UiFactory.TextMain, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(10f, -79f), new Vector2(-20f, 11f));
            _rejectText = UiFactory.Text(_panel, "Reject", "", 7.5f, UiFactory.Gold, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(10f, -91f), new Vector2(-20f, 11f));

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

            var show = _gc.BoxOpen && _gc.Screen == "room" && _gc.Trip != null;
            if (_canvas.gameObject.activeSelf != show)
            {
                _canvas.gameObject.SetActive(show);
                if (show)
                {
                    _hintUntil = 0f;
                    _hintLine = null;
                    Refresh();
                }
            }
            if (!show) return;

            HandleInput();
            RefreshHint();
            RefreshDynamic();
        }

        private void Bind()
        {
            if (_bound || _gc == null) return;
            _bound = true;
            _gc.StateChanged += OnStateChanged;
            _gc.ScreenChanged += OnStateChanged;
            _gc.Hint += OnHint;
        }

        private void Unbind()
        {
            if (!_bound || _gc == null) return;
            _bound = false;
            _gc.StateChanged -= OnStateChanged;
            _gc.ScreenChanged -= OnStateChanged;
            _gc.Hint -= OnHint;
        }

        private void OnStateChanged()
        {
            var show = _gc != null && _gc.BoxOpen && _gc.Screen == "room" && _gc.Trip != null;
            if (_canvas.gameObject.activeSelf != show) _canvas.gameObject.SetActive(show);
            if (show) Refresh();
        }

        private void OnHint(string text)
        {
            if (!_canvas.gameObject.activeSelf) return;
            _hintLine = text;
            _hintUntil = Time.time + 2.5f;
        }

        private void Refresh()
        {
            if (_gc == null || _gc.Trip == null) return;
            var trip = _gc.Trip;
            _pack.Render(trip.Pack, trip.Selected, false, false);
            _box.Render(trip.Box, false);
            _hintSig = "";
            RefreshHint();
            RefreshDynamic();
        }

        // 键帽提示：设备（键盘 / 手柄）或键位变了才重建。
        private void RefreshHint()
        {
            var input = InputBindings.Instance;
            var sig = (input.UsingGamepad ? "G" : "K")
                + "|" + input.GetKey("menu_left") + input.GetKey("menu_right")
                + input.GetKey("confirm") + input.GetKey("toggle_box");
            if (sig == _hintSig) return;
            _hintSig = sig;
            _subBar.Clear();
            _subBar.AddAction("menu_left");
            _subBar.AddText("/");
            _subBar.AddAction("menu_right");
            _subBar.AddText("选格");
            _subBar.AddAction("confirm");
            _subBar.AddText("放入/取出");
            _subBar.AddAction("toggle_box");
            _subBar.AddText("关闭");
        }

        private void RefreshDynamic()
        {
            if (_gc == null || _gc.Trip == null) return;
            var trip = _gc.Trip;
            var sel = trip.Selected >= 0 && trip.Selected < trip.Pack.Count ? trip.Pack[trip.Selected] : null;
            var selName = sel != null ? sel.Name : "—";
            var boxName = trip.Box != null ? trip.Box.Name : "空";
            var info = "选中：" + selName + "    灯匣：" + boxName;
            if (_infoText.text != info) _infoText.text = info;

            if (sel != null && !ItemCatalog.FitsInBox(sel))
            {
                // 灯芯和大件放不进灯匣（设计 18.1 / Spirit.box_reject）
                _rejectText.text = "这个我记不住。它太亮了。";
                _rejectText.color = UiFactory.Gold;
            }
            else if (Time.time < _hintUntil && !string.IsNullOrEmpty(_hintLine))
            {
                _rejectText.text = _hintLine;
                _rejectText.color = UiFactory.Gold;
            }
            else if (_rejectText.text.Length > 0)
            {
                _rejectText.text = "";
            }
        }

        private void HandleInput()
        {
            if (_gc == null || _gc.Trip == null) return;
            var trip = _gc.Trip;
            var input = InputBindings.Instance;
            var count = trip.Pack != null ? trip.Pack.Count : 0;
            if (count > 0)
            {
                if (input.Pressed("menu_left"))
                {
                    var cur = Mathf.Clamp(trip.Selected, 0, count - 1);
                    _gc.SelectSlot((cur - 1 + count) % count);
                }
                if (input.Pressed("menu_right"))
                {
                    var cur = Mathf.Clamp(trip.Selected, 0, count - 1);
                    _gc.SelectSlot((cur + 1) % count);
                }
            }
            // GameController 在房间内已经把 interact（默认 E）当作放入/取出处理；
            // confirm 与 interact 共用 E 时不要重复调用 BoxSwap。
            if (input.Pressed("confirm") && !input.Pressed("interact"))
            {
                _gc.BoxSwap();
            }
        }

    }
}
