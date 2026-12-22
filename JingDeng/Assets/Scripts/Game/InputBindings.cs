// 输入：动作 → 按键（设计 18.1）。键盘为主、手柄为辅；改键结果存 SaveData.Keybinds。
// 用 Input System 的轮询 API，不依赖编辑器里搭的 InputAction 资源。

using System.Collections.Generic;
using JingDeng.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace JingDeng.Game
{
    public sealed class InputBindings
    {
        // 注意：不能用静态属性初始化器（`{ get; } = new InputBindings()`）——它写在 Defaults 之前，
        // 会在 Defaults 初始化之前就跑构造函数，导致 LoadDefaults 里读到 null。改成惰性创建。
        private static InputBindings _instance;
        public static InputBindings Instance => _instance ?? (_instance = new InputBindings());

        public static readonly string[] Actions =
        {
            "move_left", "move_right", "climb_up", "climb_down", "jump",
            "interact", "select_slot", "use_item", "toggle_box", "veil",
            "discard", "pause", "confirm", "cancel", "menu_left", "menu_right"
        };

        // 默认键位（18.1）。每项：动作 → 主键 + 备选键。
        private static readonly Dictionary<string, Key[]> Defaults = new Dictionary<string, Key[]>
        {
            ["move_left"] = new[] { Key.A, Key.LeftArrow },
            ["move_right"] = new[] { Key.D, Key.RightArrow },
            ["climb_up"] = new[] { Key.W, Key.UpArrow },
            ["climb_down"] = new[] { Key.S, Key.DownArrow },
            ["jump"] = new[] { Key.Space },
            ["interact"] = new[] { Key.E },
            ["select_slot"] = new[] { Key.Q },
            ["use_item"] = new[] { Key.F },
            ["toggle_box"] = new[] { Key.Tab },
            ["veil"] = new[] { Key.LeftShift },
            ["discard"] = new[] { Key.G },
            ["pause"] = new[] { Key.Escape },
            ["confirm"] = new[] { Key.E, Key.Space, Key.Enter },
            ["cancel"] = new[] { Key.Escape, Key.Backspace },
            ["menu_left"] = new[] { Key.LeftArrow, Key.A },
            ["menu_right"] = new[] { Key.RightArrow, Key.D }
        };

        // 手柄固定映射（切片不做手柄改键）：动作 → Gamepad 上的按键控件。
        private static ButtonControl PadControl(string action, Gamepad pad)
        {
            if (pad == null) return null;
            switch (action)
            {
                case "jump": return pad.buttonSouth;        // A
                case "interact": return pad.buttonEast;     // B
                case "use_item": return pad.buttonWest;     // X
                case "toggle_box": return pad.buttonNorth;  // Y
                case "select_slot": return pad.rightShoulder;
                case "veil": return pad.leftTrigger;
                case "discard": return pad.rightStickButton;
                case "pause": return pad.startButton;
                case "confirm": return pad.buttonSouth;
                case "cancel": return pad.buttonEast;
                case "menu_left": return pad.dpad.left;
                case "menu_right": return pad.dpad.right;
                case "climb_up": return pad.dpad.up;
                case "climb_down": return pad.dpad.down;
                default: return null;
            }
        }

        // 手柄固定映射的按钮标签（与 PadControl 一致）；键盘模式走 KeyLabel。
        // 最近使用的输入设备：逐键 / 逐按钮的「本帧刚按下」边沿；左摇杆越过阈值算一次手柄输入。
        // 同一帧键盘与手柄都有新输入时键盘优先（确定结果）。
        private bool _usingGamepad;
        private bool _prevStickDown;
        private readonly Dictionary<string, Key> _keys = new Dictionary<string, Key>();
        private readonly HashSet<string> _pressedBuffer = new HashSet<string>();
        private readonly HashSet<string> _prevHeld = new HashSet<string>();
        private bool _suspended;
        private int _resumeFrame = -1;
        private int _consumedFrame = -1;

        private InputBindings()
        {
            LoadDefaults();
        }

        public void LoadDefaults()
        {
            _keys.Clear();
            foreach (var kv in Defaults) _keys[kv.Key] = kv.Value[0];
        }

        /// 读存档里的改键结果；未知动作或非法键名忽略。
        /// 域重载关闭时静态实例跨 Play 保留：每次加载存档（每趟 Wake）把设备状态复位到默认键盘。
        public void Load(SaveData save)
        {
            _usingGamepad = false;
            _prevStickDown = false;
            _suspended = false;
            _resumeFrame = -1;
            _consumedFrame = -1;
            _pressedBuffer.Clear();
            _prevHeld.Clear();
            LoadDefaults();
            if (save == null || save.Keybinds == null) return;
            foreach (var kv in save.Keybinds)
            {
                if (!_keys.ContainsKey(kv.Key) || string.IsNullOrEmpty(kv.Value)) continue;
                if (System.Enum.TryParse<Key>(kv.Value, out var key)) _keys[kv.Key] = key;
            }
        }

        public void Save(SaveData save)
        {
            if (save == null) return;
            if (save.Keybinds == null) save.Keybinds = new Dictionary<string, string>();
            foreach (var kv in _keys) save.Keybinds[kv.Key] = kv.Value.ToString();
        }

        public Key GetKey(string action) => _keys.TryGetValue(action, out var k) ? k : Key.None;

        public void SetKey(string action, Key key)
        {
            if (_keys.ContainsKey(action)) _keys[action] = key;
        }

        /// 最近使用的输入设备是否为手柄（提示条 / 键帽据此切换）。
        public bool UsingGamepad => _usingGamepad;

        /// 手柄固定映射的按钮标签（设计 18.1：跳跃 A、交互 B、用具 X、灯匣 Y、选格 RB、
        /// 掩灯 LT、丢弃 RS、暂停 Start、确认 A、取消 B、菜单/移动 ←→、爬梯 ↑↓）。
        public static string PadGlyph(string action)
        {
            switch (action)
            {
                case "jump":
                case "confirm": return "A";
                case "interact":
                case "cancel": return "B";
                case "use_item": return "X";
                case "toggle_box": return "Y";
                case "select_slot": return "RB";
                case "veil": return "LT";
                case "discard": return "RS";
                case "pause": return "Start";
                case "menu_left":
                case "move_left": return "←";
                case "menu_right":
                case "move_right": return "→";
                case "climb_up": return "↑";
                case "climb_down": return "↓";
                default: return "?";
            }
        }

        /// 每帧调用一次：刷新「本帧刚按下」集合。挂起期间不刷新缓冲。
        /// 设备检测放在挂起判断之前：设置面板打开（输入挂起）时也能切换键帽设备。
        public void Poll()
        {
            DetectDevice();
            if (_suspended) return;
            if (Time.frameCount == _resumeFrame)
            {
                // 解除挂起的那一帧：只同步「按住」状态，不产生新的「刚按下」，避免关闭面板/改键的按键漏进游戏。
                _resumeFrame = -1;
                ConsumePresses();
                SyncHeldOnly();
                return;
            }
            _pressedBuffer.Clear();
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            foreach (var action in Actions)
            {
                var held = IsHeld(action, keyboard, pad);
                if (held && !_prevHeld.Contains(action)) _pressedBuffer.Add(action);
                if (held) _prevHeld.Add(action); else _prevHeld.Remove(action);
            }
        }

        /// 全局挂起输入（设置面板打开期间）：挂起时 Pressed / Held / AxisX / AxisY / PressedSlotDigit
        /// 全部返回 false / 0，Poll 不刷新缓冲；面板自己用原始键盘查询（PressedAnyKey / RawPressed 等）。
        public void SetSuspended(bool suspended)
        {
            if (_suspended == suspended) return;
            _suspended = suspended;
            _pressedBuffer.Clear();
            if (!suspended) _resumeFrame = Time.frameCount;
        }

        public bool Suspended => _suspended;

        // 最近使用的设备：逐键 / 逐按钮看 wasPressedThisFrame；左摇杆越过阈值算手柄的上升沿。
        // 不能只看「任意键整体按下」的边沿：手柄激活时若先按住一个键盘键再按另一个，整体边沿不会出现。
        private void DetectDevice()
        {
            var kbPressed = false;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                var keys = keyboard.allKeys;
                for (var i = 0; i < keys.Count; i++)
                {
                    var k = keys[i];
                    if (k != null && k.wasPressedThisFrame) { kbPressed = true; break; }
                }
            }

            var padPressed = false;
            var stickDown = false;
            var pad = Gamepad.current;
            if (pad != null)
            {
                var controls = pad.allControls;
                for (var i = 0; i < controls.Count; i++)
                {
                    var button = controls[i] as ButtonControl;
                    if (button != null && button.wasPressedThisFrame) { padPressed = true; break; }
                }
                var sx = pad.leftStick.x.ReadValue();
                var sy = pad.leftStick.y.ReadValue();
                stickDown = Mathf.Abs(sx) > 0.5f || Mathf.Abs(sy) > 0.5f;
                if (stickDown && !_prevStickDown) padPressed = true;
            }
            _prevStickDown = stickDown;

            if (kbPressed) _usingGamepad = false;
            else if (padPressed) _usingGamepad = true;
        }

        private void SyncHeldOnly()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            foreach (var action in Actions)
            {
                if (IsHeld(action, keyboard, pad)) _prevHeld.Add(action); else _prevHeld.Remove(action);
            }
        }

        internal void ConsumePresses()
        {
            _consumedFrame = Time.frameCount;
            _pressedBuffer.Clear();
        }

        /// 本帧刚按下。
        public bool Pressed(string action) => !_suspended && _pressedBuffer.Contains(action);

        public bool Held(string action)
        {
            if (_suspended) return false;
            return IsHeld(action, Keyboard.current, Gamepad.current);
        }

        /// 水平轴：键盘左右或手柄左摇杆，返回 -1..1。
        public float AxisX()
        {
            if (_suspended) return 0f;
            var pad = Gamepad.current;
            if (pad != null)
            {
                var v = pad.leftStick.x.ReadValue();
                if (Mathf.Abs(v) > 0.3f) return v;
                if (pad.dpad.left.isPressed) return -1f;
                if (pad.dpad.right.isPressed) return 1f;
            }
            if (Held("move_left")) return -1f;
            if (Held("move_right")) return 1f;
            return 0f;
        }

        /// 垂直轴：键盘上下或手柄左摇杆，返回 -1..1。
        public float AxisY()
        {
            if (_suspended) return 0f;
            var pad = Gamepad.current;
            if (pad != null)
            {
                var v = pad.leftStick.y.ReadValue();
                if (Mathf.Abs(v) > 0.3f) return v;
                if (pad.dpad.up.isPressed) return 1f;
                if (pad.dpad.down.isPressed) return -1f;
            }
            if (Held("climb_up")) return 1f;
            if (Held("climb_down")) return -1f;
            return 0f;
        }

        /// 规则层要的移动输入。
        public JingDeng.Core.PlayerInput ReadPlayerInput()
        {
            var input = new JingDeng.Core.PlayerInput();
            input.Left = AxisX() < -0.3f;
            input.Right = AxisX() > 0.3f;
            input.Up = AxisY() > 0.3f;
            input.Down = AxisY() < -0.3f;
            input.Jump = Held("jump");
            return input;
        }

        private static readonly Key[] SlotKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };

        // 改键优先于数字快捷键，旧存档也遵守同一顺序。
        public bool SlotShortcutAvailable(int index)
        {
            return index >= 0 && index < SlotKeys.Length && !_keys.ContainsValue(SlotKeys[index]);
        }

        /// 数字键 1–4 直接选背篓格；没有按数字返回 -1。
        public int PressedSlotDigit()
        {
            if (_suspended || Time.frameCount == _consumedFrame || Time.frameCount == _resumeFrame) return -1;
            var keyboard = Keyboard.current;
            if (keyboard == null) return -1;
            for (var i = 0; i < SlotKeys.Length; i++)
                if (keyboard[SlotKeys[i]].wasPressedThisFrame && SlotShortcutAvailable(i)) return i;
            return -1;
        }

        // —— 设置面板用（挂起期间也能读的原始键盘查询；手柄改键不在切片范围内）——

        /// 本帧有没有按下任意键；没有返回 Key.None。
        public Key PressedAnyKey()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return Key.None;
            var keys = keyboard.allKeys;
            for (var i = 0; i < keys.Count; i++)
            {
                var k = keys[i];
                if (k != null && k.wasPressedThisFrame) return k.keyCode;
            }
            return Key.None;
        }

        /// 某个具体键本帧是否刚按下（原始读取，不受挂起影响）。
        public bool RawPressed(Key key)
        {
            if (key == Key.None) return false;
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            var control = keyboard[key];
            return control != null && control.wasPressedThisFrame;
        }

        /// 按当前绑定（主键 + 备选键）判断某动作本帧是否刚按下（原始读取，不受挂起影响）。
        public bool RawPressedAction(string action)
        {
            if (RawPressed(GetKey(action))) return true;
            if (Defaults.TryGetValue(action, out var alts))
            {
                for (var i = 1; i < alts.Length; i++)
                {
                    if (RawPressed(alts[i])) return true;
                }
            }
            return false;
        }

        /// 某个键当前是否按住（原始读取，不受挂起影响）。设置面板用 isPressed 自己做边沿检测。
        public bool RawHeld(Key key)
        {
            if (key == Key.None) return false;
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            var control = keyboard[key];
            return control != null && control.isPressed;
        }

        /// 某动作（主键 + 备选键 + 手柄固定映射）当前是否按住（原始读取，不受挂起影响）。
        /// 设置面板据此用方向键 / 确认 / 取消 / Start 导航；改键捕获仍只读键盘。
        public bool RawHeldAction(string action)
        {
            if (RawHeld(GetKey(action))) return true;
            if (Defaults.TryGetValue(action, out var alts))
            {
                for (var i = 1; i < alts.Length; i++)
                {
                    if (RawHeld(alts[i])) return true;
                }
            }
            var padControl = PadControl(action, Gamepad.current);
            if (padControl != null && padControl.isPressed) return true;
            return false;
        }

        /// 当前按住的任意键（按 allKeys 顺序取第一个）；没有返回 Key.None。
        public Key RawHeldAnyKey()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return Key.None;
            var keys = keyboard.allKeys;
            for (var i = 0; i < keys.Count; i++)
            {
                var k = keys[i];
                if (k != null && k.isPressed) return k.keyCode;
            }
            return Key.None;
        }

        /// 某个键是否已被别的动作占用（主键或备选键）。未被占用返回 null，否则返回占用它的动作名。
        public string FindConflict(Key key, string exceptAction)
        {
            if (key == Key.None) return null;
            foreach (var action in Actions)
            {
                if (action == exceptAction) continue;
                if (GetKey(action) == key) return action;
                if (Defaults.TryGetValue(action, out var alts))
                {
                    for (var i = 1; i < alts.Length; i++)
                    {
                        if (alts[i] == key) return action;
                    }
                }
            }
            return null;
        }

        /// 系统保留键（设计 18.1：Enter 提交文本、系统快捷键）：不能绑定。
        public static bool IsReservedKey(Key key)
        {
            switch (key.ToString())
            {
                case "Enter":
                case "NumpadEnter":
                case "LeftWindows":
                case "RightWindows":
                case "LeftMeta":
                case "RightMeta":
                case "LeftCommand":
                case "RightCommand":
                case "LeftApple":
                case "RightApple":
                case "PrintScreen":
                case "ContextMenu":
                    return true;
                default:
                    return false;
            }
        }

        private bool IsHeld(string action, Keyboard keyboard, Gamepad pad)
        {
            if (keyboard != null && _keys.TryGetValue(action, out var key) && key != Key.None)
            {
                var control = keyboard[key];
                if (control != null && control.isPressed) return true;
                // 备选键
                if (Defaults.TryGetValue(action, out var alts))
                {
                    for (var i = 1; i < alts.Length; i++)
                    {
                        var alt = keyboard[alts[i]];
                        if (alt != null && alt.isPressed) return true;
                    }
                }
            }
            var padControl = PadControl(action, pad);
            if (padControl != null && padControl.isPressed) return true;
            return false;
        }
    }
}
