// 界面运行时工厂：Canvas、TextMeshPro 文本、Image 方块、动态中文字体，以及 HUD / 井台 / 灯匣面板共用的
// 灯油格、背篓格、灯匣格三类小组件。所有界面都由代码在运行时创建，不依赖场景或预制体。

using System;
using System.Collections.Generic;
using System.Reflection;
using JingDeng.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JingDeng.Game
{
    public static class UiFactory
    {
        // 虚拟画布分辨率：与设计文档 18.4 的 320×180 视口一致（1 格 = 16px）。
        public const float RefW = 320f;
        public const float RefH = 180f;

        // 占位配色
        public static readonly Color Bg = Hex("0E1116");
        public static readonly Color PanelBg = Hex("1A212B");
        public static readonly Color PanelLight = Hex("252F3E");
        public static readonly Color Border = Hex("2C3645");
        public static readonly Color TextMain = Hex("E8E2D0");
        public static readonly Color TextDim = Hex("8A93A3");
        public static readonly Color Gold = Hex("F2C14E");
        public static readonly Color OilColor = Hex("F2B84B");
        public static readonly Color OilEmpty = Hex("262C35");
        public static readonly Color Red = Hex("E05A4A");
        public static readonly Color Teal = Hex("59C3B4");
        public static readonly Color Cyan = Hex("6FD3E8");
        public static readonly Color Brown = Hex("C89B6A");

        // 失败不锁死：_font == null（或指向已销毁的旧资产）时允许重试。工程关闭了域重载，
        // 上一轮 Play 运行时创建的动态字体在退出时会被销毁，静态字段却还在，必须重新创建。
        private static TMP_FontAsset _font;
        private static bool _fontFailureLogged;
        // 字体创建失败期间先建出来的文本：等字体可用了再补挂。
        private static readonly List<TextMeshProUGUI> _pendingFont = new List<TextMeshProUGUI>();

        public static Color Hex(string hex)
        {
            Color c;
            if (ColorUtility.TryParseHtmlString("#" + hex, out c)) return c;
            return Color.white;
        }

        public static Color WithAlpha(Color c, float a)
        {
            c.a = Mathf.Clamp01(a);
            return c;
        }

        public static TMP_FontAsset FontAsset
        {
            get { return EnsureFont(); }
        }

        // —— 动态中文字体（设计 17）：Microsoft YaHei，找不到时退回 Microsoft YaHei UI / SimHei ——

        public static TMP_FontAsset EnsureFont()
        {
            if (_font != null) return _font;
            var candidates = new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei" };
            var order = new List<string>();
            try
            {
                var installed = UnityEngine.Font.GetOSInstalledFontNames();
                if (installed != null)
                {
                    for (var c = 0; c < candidates.Length; c++)
                    {
                        for (var i = 0; i < installed.Length; i++)
                        {
                            if (string.Equals(installed[i], candidates[c], StringComparison.OrdinalIgnoreCase))
                            {
                                order.Add(installed[i]);
                                break;
                            }
                        }
                    }
                }
            }
            catch
            {
                // 读不到系统字体列表时仍按默认顺序尝试
            }
            for (var i = 0; i < candidates.Length; i++)
            {
                if (!order.Contains(candidates[i])) order.Add(candidates[i]);
            }
            string lastError = null;
            for (var i = 0; i < order.Count && _font == null; i++)
            {
                try
                {
                    // 必须按「字体族名」创建（DynamicOS）：CreateFontAsset(Font) 对运行时创建的 OS 字体
                    // 加载不了字形，会直接返回 null（TMP 源码里 FontEngine.LoadFontFace 失败）。
                    var asset = TMP_FontAsset.CreateFontAsset(order[i], "Regular", 90);
                    if (asset == null) asset = TMP_FontAsset.CreateFontAsset(order[i], string.Empty, 90);
                    if (asset != null)
                    {
                        asset.name = "JingDengChineseDynamic";
                        _font = asset;
                    }
                    else
                    {
                        lastError = "CreateFontAsset(" + order[i] + ") 返回 null";
                    }
                }
                catch (Exception e)
                {
                    lastError = order[i] + "：" + e.GetType().Name + ": " + e.Message;
                }
            }
            if (_font == null)
            {
                if (!_fontFailureLogged)
                {
                    _fontFailureLogged = true;
                    Debug.LogWarning("[UiFactory] 动态中文字体创建失败（下次创建文本时重试）：" + (lastError ?? "无可用候选字体"));
                }
                return null;
            }
            _fontFailureLogged = false;
            EnsureTmpSettings(_font);
            FlushPendingFont();
            return _font;
        }

        // 字体失败期间建出来的文本补挂字体。
        private static void FlushPendingFont()
        {
            if (_font == null || _pendingFont.Count == 0) return;
            for (var i = 0; i < _pendingFont.Count; i++)
            {
                var tmp = _pendingFont[i];
                if (tmp == null) continue;
                tmp.font = _font;
            }
            _pendingFont.Clear();
        }

        // 把动态字体设为 TMP 默认字体。工程没有导入 TMP Essential Resources（没有 TMP Settings 资源）时，
        // 运行时补一份最小设置，避免 TextMeshProUGUI.Awake 读到空设置直接返回、文本不显示。
        private static void EnsureTmpSettings(TMP_FontAsset font)
        {
            if (font == null) return;
            TMP_Settings settings = null;
            try { settings = Resources.Load<TMP_Settings>("TMP Settings"); }
            catch (Exception e) { Debug.LogWarning("[UiFactory] 读取 TMP Settings 失败：" + e.GetType().Name + ": " + e.Message); }
            if (settings != null)
            {
                try
                {
                    if (!ReferenceEquals(TMP_Settings.defaultFontAsset, font)) TMP_Settings.defaultFontAsset = font;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[UiFactory] 设置 TMP 默认字体失败：" + e.GetType().Name + ": " + e.Message);
                }
                return;
            }
            // 没有 TMP Settings 资源：运行时补一份最小设置兜底。域重载关闭时上一轮创建的实例已销毁，需重建。
            try
            {
                var instField = typeof(TMP_Settings).GetField("s_Instance", BindingFlags.Static | BindingFlags.NonPublic);
                settings = instField != null ? instField.GetValue(null) as TMP_Settings : null;
                if (settings == null)
                {
                    settings = ScriptableObject.CreateInstance<TMP_Settings>();
                    settings.name = "TMP Settings (Runtime)";
                    SetField(typeof(TMP_Settings), null, "s_Instance", settings, true);
                }
                else
                {
                    SetField(typeof(TMP_Settings), settings, "m_defaultFontAsset", font, false);
                    return;
                }
                SetField(typeof(TMP_Settings), settings, "m_defaultFontAsset", font, false);
                SetField(typeof(TMP_Settings), settings, "m_defaultFontSize", 16f, false);
                SetField(typeof(TMP_Settings), settings, "m_defaultTextMeshProUITextContainerSize", new Vector2(200f, 50f), false);
                SetField(typeof(TMP_Settings), settings, "m_autoSizeTextContainer", false, false);
                SetField(typeof(TMP_Settings), settings, "m_IsTextObjectScaleStatic", false, false);
                SetField(typeof(TMP_Settings), settings, "m_EnableRaycastTarget", false, false);
                SetField(typeof(TMP_Settings), settings, "m_defaultFontAssetPath", "Fonts & Materials/", false);
                SetField(typeof(TMP_Settings), settings, "m_defaultSpriteAssetPath", "Sprite Assets/", false);
                SetField(typeof(TMP_Settings), settings, "m_TextWrappingMode", TextWrappingModes.Normal, false);
                var featuresField = typeof(TMP_Settings).GetField("m_ActiveFontFeatures", BindingFlags.Instance | BindingFlags.NonPublic);
                if (featuresField != null && featuresField.FieldType != null)
                {
                    featuresField.SetValue(settings, Activator.CreateInstance(featuresField.FieldType));
                }
                var fallbackField = typeof(TMP_Settings).GetField("m_fallbackFontAssets", BindingFlags.Instance | BindingFlags.NonPublic);
                if (fallbackField != null && fallbackField.GetValue(settings) == null)
                {
                    fallbackField.SetValue(settings, Activator.CreateInstance(fallbackField.FieldType));
                }
                var table = new TMP_Settings.LineBreakingTable
                {
                    leadingCharacters = new HashSet<uint>(),
                    followingCharacters = new HashSet<uint>()
                };
                SetField(typeof(TMP_Settings), settings, "m_linebreakingRules", table, false);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[UiFactory] 运行时 TMP 设置初始化失败：" + e.Message);
            }
        }

        private static void SetField(Type type, object target, string name, object value, bool isStatic)
        {
            var flags = BindingFlags.Public | BindingFlags.NonPublic | (isStatic ? BindingFlags.Static : BindingFlags.Instance);
            var field = type.GetField(name, flags);
            if (field != null) field.SetValue(isStatic ? null : target, value);
        }

        // —— 创建辅助 ——

        public static Canvas CreateCanvas(string name, int sortOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(RefW, RefH);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 16f;
            return canvas;
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Fill(Transform parent, string name, float inset)
        {
            var rt = Rect(parent, name, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public static Image Panel(Transform parent, string name, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size)
        {
            var rt = Rect(parent, name, anchorMin, anchorMax, pivot, anchoredPos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static void SpiritPortrait(Transform parent, string name, Vector2 position, float size)
        {
            var topLeft = new Vector2(0f, 1f);
            var portrait = Panel(parent, name, Color.white, topLeft, topLeft, topLeft, position, new Vector2(size, size));
            portrait.sprite = ArtLibrary.SpiritFlame;
        }

        public static Image FillPanel(Transform parent, string name, Color color, float inset)
        {
            var rt = Fill(parent, name, inset);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        // 带 1px 边框的面板；返回外框 RectTransform，子物体按创建顺序叠在底色之上。
        public static RectTransform Box(Transform parent, string name, Color bg, Color border, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size)
        {
            var rt = Rect(parent, name, anchorMin, anchorMax, pivot, anchoredPos, size);
            var frame = rt.gameObject.AddComponent<Image>();
            frame.color = border;
            frame.raycastTarget = false;
            FillPanel(rt, "Bg", bg, 1f);
            return rt;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float fontSize, Color color, TextAlignmentOptions align, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size)
        {
            var font = EnsureFont();
            var rt = Rect(parent, name, anchorMin, anchorMax, pivot, anchoredPos, size);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            ConfigureText(tmp, font, text, fontSize, color, align);
            return tmp;
        }

        public static TextMeshProUGUI FillText(Transform parent, string name, string text, float fontSize, Color color, TextAlignmentOptions align, float inset)
        {
            var font = EnsureFont();
            var rt = Fill(parent, name, inset);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            ConfigureText(tmp, font, text, fontSize, color, align);
            return tmp;
        }

        internal static void ConfigureTextPublic(TextMeshProUGUI tmp, TMP_FontAsset font, string text, float fontSize, Color color, TextAlignmentOptions align)
        {
            if (font == null) font = EnsureFont();
            ConfigureText(tmp, font, text, fontSize, color, align);
        }

        private static void ConfigureText(TextMeshProUGUI tmp, TMP_FontAsset font, string text, float fontSize, Color color, TextAlignmentOptions align)
        {
            // 无条件赋值：字体为 null 时也显式置空并登记，字体恢复后由 FlushPendingFont 补挂。
            tmp.font = font;
            if (font == null) _pendingFont.Add(tmp);
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.text = text ?? "";
            tmp.raycastTarget = false;
            tmp.richText = true;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.enableAutoSizing = false;
        }

        // —— 键位与物品外观 ——

        public static string KeyLabel(string keyName)
        {
            if (string.IsNullOrEmpty(keyName)) return "?";
            if (keyName.Length == 6 && keyName.StartsWith("Digit")) return keyName.Substring(5);
            switch (keyName)
            {
                case "LeftShift":
                case "RightShift":
                    return "Shift";
                case "LeftArrow": return "←";
                case "RightArrow": return "→";
                case "UpArrow": return "↑";
                case "DownArrow": return "↓";
                case "Space": return "空格";
                case "Escape": return "Esc";
                case "Backspace": return "退格";
                case "None": return "?";
                default: return keyName;
            }
        }

        // 按当前改键结果取键名；最近使用的是手柄时返回手柄按钮标签（18.1：键位提示跟着输入绑定与设备走）。
        public static string ActionKey(string action)
        {
            var input = InputBindings.Instance;
            if (input.UsingGamepad) return InputBindings.PadGlyph(action);
            return KeyLabel(input.GetKey(action).ToString());
        }

        public static Color ItemColor(Item item)
        {
            if (item == null) return Border;
            if (item.Kind == ItemKind.Wick) return Gold;
            if (item.Kind == ItemKind.Tool) return Teal;
            return Brown;
        }

        // 物品 → 精灵 id（Resources/Art 下 item_<id>；灯芯统一用 item_wick）。
        public static string ItemArtId(Item item)
        {
            if (item == null) return "";
            if (item.Kind == ItemKind.Wick) return "item_wick";
            return "item_" + item.Id;
        }

        public static string ShortItemName(string name, float cell)
        {
            if (string.IsNullOrEmpty(name)) return "";
            if (cell < 24f && name.Length > 2) return name.Substring(0, 2);
            return name;
        }
    }

    // —— 键位提示条：键帽芯片 + 说明文字 + 物品图标，自动横向排版（设计 18.1）——

    public sealed class HintBar
    {
        public readonly RectTransform Root;
        private readonly Image _bg;
        private readonly HorizontalLayoutGroup _layout;
        private readonly List<GameObject> _items = new List<GameObject>();
        private readonly float _fontSize;
        private readonly float _chipHeight;
        private readonly float _textHeight;

        // compact：去掉上下内边距并压低芯片高度，给紧凑面板 / 选项条一行放得下（普通提示条保持原尺寸）。
        public HintBar(Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, float fontSize, bool centered, bool withBackground, bool compact = false)
        {
            _fontSize = fontSize;
            _chipHeight = fontSize + (compact ? 2.5f : 6f);
            _textHeight = compact ? Mathf.Ceil(fontSize * 1.35f) : fontSize + 5f;
            var vPad = compact ? 0 : (withBackground ? 2 : 1);
            Root = UiFactory.Rect(parent, "HintBar", anchorMin, anchorMax, pivot, anchoredPos, new Vector2(40f, 16f));
            if (withBackground)
            {
                _bg = Root.gameObject.AddComponent<Image>();
                _bg.color = UiFactory.WithAlpha(UiFactory.PanelBg, 0.85f);
                _bg.raycastTarget = false;
            }
            _layout = Root.gameObject.AddComponent<HorizontalLayoutGroup>();
            _layout.childAlignment = centered ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            _layout.spacing = 3.2f;
            _layout.padding = new RectOffset(withBackground ? 4 : 0, withBackground ? 4 : 0, vPad, vPad);
            _layout.childControlWidth = true;
            _layout.childControlHeight = true;
            _layout.childForceExpandWidth = false;
            _layout.childForceExpandHeight = false;
            var fitter = Root.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        public void Clear()
        {
            for (var i = 0; i < _items.Count; i++)
            {
                if (_items[i] != null) UnityEngine.Object.Destroy(_items[i]);
            }
            _items.Clear();
        }

        public void SetHighlight(bool highlight, float pulse)
        {
            if (_bg == null) return;
            _bg.color = highlight ? UiFactory.WithAlpha(UiFactory.Gold, 0.2f + 0.35f * pulse) : UiFactory.WithAlpha(UiFactory.PanelBg, 0.85f);
        }

        /// 按动作添加键帽芯片：设备是手柄时画手柄按钮样式，否则画键盘键帽。
        public void AddAction(string action)
        {
            var input = InputBindings.Instance;
            if (input.UsingGamepad) AddChip(InputBindings.PadGlyph(action), true, null);
            else AddChip(UiFactory.KeyLabel(input.GetKey(action).ToString()), false, null);
        }

        /// 键帽芯片（字面量：数字、Esc 等）。
        public void AddKey(string label)
        {
            AddChip(label, false, null);
        }

        /// 带强调色的键帽芯片（如捕获态的 Esc 金色提示）。
        public void AddKey(string label, Color labelColor)
        {
            AddChip(label, false, labelColor);
        }

        private void AddChip(string label, bool gamepad, Color? labelColor)
        {
            if (string.IsNullOrEmpty(label)) label = "?";
            var go = new GameObject((gamepad ? "Pad_" : "Key_") + label, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(Root, false);
            var bg = go.AddComponent<Image>();
            // 手柄按钮用 Cyan 描边 + Teal 内底，和键盘键帽（Border + PanelLight）明显区分。
            bg.color = gamepad ? UiFactory.Cyan : UiFactory.Border;
            bg.raycastTarget = false;
            UiFactory.FillPanel(rt, "Bg", gamepad ? UiFactory.WithAlpha(UiFactory.Teal, 0.38f) : UiFactory.PanelLight, 1f);
            UiFactory.FillText(rt, "Label", label, _fontSize - 0.5f, labelColor ?? UiFactory.TextMain, TextAlignmentOptions.Center, 0f);
            float w = 7f;
            for (var i = 0; i < label.Length; i++) w += label[i] > 0x7F ? 6.6f : 4.2f;
            w = Mathf.Max(12f, w);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = w;
            le.minWidth = w;
            le.preferredHeight = _chipHeight;
            le.minHeight = _chipHeight;
            _items.Add(go);
        }

        public void AddText(string text)
        {
            AddText(text, UiFactory.TextMain);
        }

        public void AddText(string text, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;
            var go = new GameObject("Text", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(Root, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            UiFactory.ConfigureTextPublic(tmp, null, text, _fontSize, color, TextAlignmentOptions.Left);
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = _textHeight;
            le.minHeight = _textHeight;
            _items.Add(go);
        }

        /// 物品图标（有精灵时）；缺图退回物品名文字。
        public void AddItem(Item item)
        {
            if (item == null) return;
            var sprite = ArtLibrary.Get(UiFactory.ItemArtId(item));
            if (sprite == null)
            {
                AddText(item.Name);
                return;
            }
            var go = new GameObject("ItemIcon", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(Root, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = Color.white;
            img.raycastTarget = false;
            img.preserveAspect = true;
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = sprite.rect.width;
            le.minWidth = sprite.rect.width;
            le.preferredHeight = sprite.rect.height;
            le.minHeight = sprite.rect.height;
            _items.Add(go);
        }
    }

    // —— 灯油 5 格（HUD 与井台共用）——

    public sealed class OilStrip
    {
        public readonly RectTransform Root;
        private readonly Image[] _frames;
        private readonly Image[] _fills;
        private readonly int _count;
        private readonly float _cell;
        private readonly float _gap;
        private readonly TextMeshProUGUI _minusLabel;

        public OilStrip(Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, float cell, float gap)
        {
            _count = Tuning.OilMax;
            _cell = cell;
            _gap = gap;
            var w = _count * cell + (_count - 1) * gap;
            Root = UiFactory.Rect(parent, "OilStrip", anchorMin, anchorMax, pivot, pos, new Vector2(w, cell));
            _frames = new Image[_count];
            _fills = new Image[_count];
            for (var i = 0; i < _count; i++)
            {
                var frame = UiFactory.Panel(Root, "Oil" + i, UiFactory.Border, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(i * (cell + gap), 0f), new Vector2(cell, cell));
                _frames[i] = frame;
                _fills[i] = UiFactory.FillPanel(frame.transform, "Fill", UiFactory.OilEmpty, 1f);
            }
            // 看前路预览时叠在被扣的那一格上的「−1」标记（U+2212）；默认隐藏，由 Render 按 previewAfter 显示并定位。
            _minusLabel = UiFactory.Text(Root, "PreviewMinusOne", "−1", 6f, UiFactory.TextMain, TextAlignmentOptions.Center, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(cell, cell));
            _minusLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _minusLabel.gameObject.SetActive(false);
        }

        // oil：实际油量；blinkLow：油 ≤ 1 时闪烁；previewAfter：看前路预览后的油量（<0 不预览，最右已填充格闪烁标 −1）；highlight：引导高亮。
        public void Render(int oil, bool blinkLow, int previewAfter, bool highlight)
        {
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 8f);
            for (var i = 0; i < _count; i++)
            {
                var filled = i < oil;
                var color = filled ? UiFactory.OilColor : UiFactory.OilEmpty;
                if (previewAfter >= 0 && filled && i >= previewAfter)
                {
                    color = UiFactory.WithAlpha(UiFactory.Red, 0.3f + 0.7f * pulse);
                }
                else if (blinkLow && filled && oil <= 1)
                {
                    color = UiFactory.WithAlpha(UiFactory.OilColor, 0.25f + 0.75f * pulse);
                }
                _fills[i].color = color;
                _frames[i].color = highlight ? UiFactory.WithAlpha(UiFactory.Gold, 0.45f + 0.55f * pulse) : UiFactory.Border;
            }
            // 「−1」标在预览后将被扣掉的那一格（即最右已填充格）；必须是有效且已填充的格，其余情况隐藏。
            var showMinus = previewAfter >= 0 && previewAfter < _count && previewAfter < oil;
            if (showMinus)
            {
                _minusLabel.rectTransform.anchoredPosition = new Vector2(previewAfter * (_cell + _gap), 0f);
                _minusLabel.rectTransform.sizeDelta = new Vector2(_cell, _cell);
                if (!_minusLabel.gameObject.activeSelf) _minusLabel.gameObject.SetActive(true);
            }
            else if (_minusLabel.gameObject.activeSelf)
            {
                _minusLabel.gameObject.SetActive(false);
            }
        }
    }

    // —— 背篓 4 格（栈：末尾是顶件；大件占 2 格；选中格高亮框；顶件带「顶」角标）——

    public sealed class PackStrip
    {
        public readonly RectTransform Root;
        private readonly Image _glow;
        private readonly Image[] _frames;
        private readonly Image[] _fills;
        private readonly Image[] _icons;
        private readonly TextMeshProUGUI[] _labels;
        private readonly Image _topBadge;
        private readonly float _cell;
        private readonly float _gap;
        private readonly int _slots;

        public PackStrip(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, float cell, float gap, float labelSize)
        {
            _cell = cell;
            _gap = gap;
            _slots = Tuning.PackSlots;
            var w = _slots * cell + (_slots - 1) * gap;
            Root = UiFactory.Rect(parent, name, anchorMin, anchorMax, pivot, pos, new Vector2(w, cell));
            _glow = UiFactory.FillPanel(Root, "Glow", UiFactory.WithAlpha(UiFactory.Gold, 0f), -3f);
            _frames = new Image[_slots];
            _fills = new Image[_slots];
            _icons = new Image[_slots];
            _labels = new TextMeshProUGUI[_slots];
            for (var i = 0; i < _slots; i++)
            {
                var frame = UiFactory.Panel(Root, "Slot" + i, UiFactory.Border, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(i * (cell + gap), 0f), new Vector2(cell, cell));
                _frames[i] = frame;
                _fills[i] = UiFactory.FillPanel(frame.transform, "Fill", UiFactory.OilEmpty, 1f);
            }
            for (var i = 0; i < _slots; i++)
            {
                _labels[i] = UiFactory.Text(Root, "Label" + i, "", labelSize, UiFactory.Bg, TextAlignmentOptions.Center, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(i * (cell + gap), -1f), new Vector2(cell, cell - 2f));
                var iconRt = UiFactory.Rect(Root, "Icon" + i, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(cell - 2f, cell - 2f));
                _icons[i] = iconRt.gameObject.AddComponent<Image>();
                _icons[i].raycastTarget = false;
                _icons[i].preserveAspect = true;
                _icons[i].enabled = false;
            }
            var bw = Mathf.Max(11f, labelSize + 4f);
            var bh = Mathf.Max(9f, labelSize + 2f);
            _topBadge = UiFactory.Panel(Root, "TopBadge", UiFactory.Red, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(bw, bh));
            UiFactory.FillText(_topBadge.transform, "BadgeText", "顶", Mathf.Max(6.5f, labelSize), UiFactory.TextMain, TextAlignmentOptions.Center, 0f);
            _topBadge.gameObject.SetActive(false);
        }

        public void Render(IReadOnlyList<Item> pack, int selected, bool blinkTop, bool highlight)
        {
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 8f);
            _glow.color = UiFactory.WithAlpha(UiFactory.Gold, highlight ? 0.35f + 0.5f * pulse : 0f);
            for (var i = 0; i < _slots; i++)
            {
                _frames[i].color = UiFactory.Border;
                _fills[i].color = UiFactory.OilEmpty;
                _labels[i].text = "";
                _labels[i].rectTransform.anchoredPosition = new Vector2(i * (_cell + _gap), -1f);
                _labels[i].rectTransform.sizeDelta = new Vector2(_cell, _cell - 2f);
                _icons[i].enabled = false;
                _icons[i].sprite = null;
            }
            var count = pack != null ? pack.Count : 0;
            var cursor = 0;
            var topStart = -1;
            for (var k = 0; k < count; k++)
            {
                var item = pack[k];
                if (item == null) continue;
                var size = Mathf.Max(1, item.Size);
                if (cursor + size > _slots) break;
                var sprite = ArtLibrary.Get(UiFactory.ItemArtId(item));
                var spanW = size * _cell + (size - 1) * _gap;
                var fill = sprite != null ? UiFactory.OilEmpty : UiFactory.ItemColor(item);
                for (var c = cursor; c < cursor + size && c < _slots; c++)
                {
                    _fills[c].color = fill;
                    _frames[c].color = k == selected ? UiFactory.Cyan : UiFactory.Border;
                }
                if (sprite != null)
                {
                    var icon = _icons[cursor];
                    icon.sprite = sprite;
                    icon.enabled = true;
                    // 小格（HUD 18 / 井台 13）铺到格内净空；大格（灯匣面板 28）按原生像素 16×16 / 32×16 1:1 居中。
                    var iw = _cell >= 24f ? (size > 1 ? 32f : 16f) : spanW - 2f;
                    var ih = _cell >= 24f ? 16f : _cell - 2f;
                    icon.rectTransform.sizeDelta = new Vector2(iw, ih);
                    icon.rectTransform.anchoredPosition = new Vector2(cursor * (_cell + _gap) + spanW * 0.5f, -_cell * 0.5f);
                }
                else
                {
                    var label = _labels[cursor];
                    label.text = UiFactory.ShortItemName(item.Name, size > 1 ? _cell * 2f : _cell);
                    label.rectTransform.anchoredPosition = new Vector2(cursor * (_cell + _gap), -1f);
                    label.rectTransform.sizeDelta = new Vector2(spanW, _cell - 2f);
                }
                if (k == count - 1) topStart = cursor;
                cursor += size;
            }
            if (topStart >= 0)
            {
                _topBadge.gameObject.SetActive(true);
                _topBadge.rectTransform.anchoredPosition = new Vector2(topStart * (_cell + _gap) + _cell - 1f, -3f);
                _topBadge.color = blinkTop ? UiFactory.WithAlpha(UiFactory.Red, 0.25f + 0.75f * pulse) : UiFactory.Red;
                _topBadge.transform.SetAsLastSibling();
            }
            else
            {
                _topBadge.gameObject.SetActive(false);
            }
        }
    }

    // —— 灯匣 1 格 ——

    public sealed class BoxCell
    {
        public readonly RectTransform Root;
        private readonly Image _frame;
        private readonly Image _fill;
        private readonly Image _icon;
        private readonly TextMeshProUGUI _label;
        private readonly float _cell;

        public BoxCell(Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, float cell, float fontSize)
        {
            _cell = cell;
            Root = UiFactory.Rect(parent, "BoxCell", anchorMin, anchorMax, pivot, pos, new Vector2(cell, cell));
            _frame = Root.gameObject.AddComponent<Image>();
            _frame.color = UiFactory.Border;
            _frame.raycastTarget = false;
            _fill = UiFactory.FillPanel(Root, "Fill", UiFactory.OilEmpty, 1f);
            _label = UiFactory.FillText(Root, "Label", "", fontSize, UiFactory.TextDim, TextAlignmentOptions.Center, 1f);
            var iconSize = Mathf.Min(cell - 2f, 16f);
            var iconRt = UiFactory.Rect(Root, "Icon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(iconSize, iconSize));
            _icon = iconRt.gameObject.AddComponent<Image>();
            _icon.raycastTarget = false;
            _icon.preserveAspect = true;
            _icon.enabled = false;
        }

        public void Render(Item box, bool highlight)
        {
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 8f);
            var has = box != null;
            var sprite = has ? ArtLibrary.Get(UiFactory.ItemArtId(box)) : null;
            _fill.color = has && sprite == null ? UiFactory.Gold : UiFactory.OilEmpty;
            _icon.enabled = sprite != null;
            _icon.sprite = sprite;
            _label.text = has ? (sprite != null ? "" : UiFactory.ShortItemName(box.Name, _cell)) : "空";
            _label.color = has ? UiFactory.Bg : UiFactory.TextDim;
            _frame.color = highlight ? UiFactory.WithAlpha(UiFactory.Gold, 0.4f + 0.6f * pulse) : (has ? UiFactory.Gold : UiFactory.Border);
        }
    }

    // 运行时把四个界面组件挂到 GameController 所在物体上；整合阶段若已手动挂载则不会重复添加。
    internal sealed class UiAttachRunner : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var go = new GameObject("JingDengUiAttachRunner");
            DontDestroyOnLoad(go);
            go.AddComponent<UiAttachRunner>();
        }

        private void Update()
        {
            var gc = GameController.Instance;
            if (gc == null) return;
            var host = gc.gameObject;
            if (host.GetComponent<HudView>() == null) host.AddComponent<HudView>();
            if (host.GetComponent<PlatformUI>() == null) host.AddComponent<PlatformUI>();
            if (host.GetComponent<BoxPanelUI>() == null) host.AddComponent<BoxPanelUI>();
            if (host.GetComponent<HubUI>() == null) host.AddComponent<HubUI>();
            Destroy(gameObject);
        }
    }
}
