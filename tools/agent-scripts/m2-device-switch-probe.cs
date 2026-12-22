// 设备切换探针（同步注入 + 手动 InputSystem.Update）：
// 场景：键盘 A 已按住 + 手柄激活 → 仍按住 A 再新按键盘 D，应切回键盘（逐键 wasPressedThisFrame）。
// 并验证挂起期间（Suspended=true）同样能切换。结束后清空注入状态并恢复挂起状态。
var ib = JingDeng.Game.InputBindings.Instance;
var kb = UnityEngine.InputSystem.Keyboard.current;
if (kb == null) return "no-keyboard";
var pad = UnityEngine.InputSystem.Gamepad.current;
if (pad == null) pad = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();
if (pad == null) return "no-gamepad";
var sb = new System.Text.StringBuilder();
System.Action<UnityEngine.InputSystem.LowLevel.KeyboardState, UnityEngine.InputSystem.LowLevel.GamepadState> inject = (ks, gs) => {
  UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, ks);
  UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, gs);
  UnityEngine.InputSystem.InputSystem.Update();
  ib.Poll();
};
var wasSusp = ib.Suspended;
// 归零
inject(new UnityEngine.InputSystem.LowLevel.KeyboardState(), new UnityEngine.InputSystem.LowLevel.GamepadState());
// 1) 先按住 A（键盘）
inject(new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.A), new UnityEngine.InputSystem.LowLevel.GamepadState());
sb.Append("holdA=" + (ib.UsingGamepad ? "G" : "K"));
// 2) 手柄左摇杆推过阈值（A 仍按住）→ 手柄
inject(new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.A), new UnityEngine.InputSystem.LowLevel.GamepadState { leftStick = new UnityEngine.Vector2(0.9f, 0f) });
sb.Append(" padStick=" + (ib.UsingGamepad ? "G" : "K"));
// 3) 松开摇杆（A 仍按住，无新按键边沿）→ 保持手柄
inject(new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.A), new UnityEngine.InputSystem.LowLevel.GamepadState());
sb.Append(" stickReleased=" + (ib.UsingGamepad ? "G" : "K"));
// 4) A 仍按住，新按 D → 逐键边沿切回键盘（修复点）
inject(new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.A, UnityEngine.InputSystem.Key.D), new UnityEngine.InputSystem.LowLevel.GamepadState());
sb.Append(" holdA+newD=" + (ib.UsingGamepad ? "G" : "K"));
// 5) 同一帧键盘与手柄都有新按下：键盘优先（确定结果）
inject(new UnityEngine.InputSystem.LowLevel.KeyboardState(), new UnityEngine.InputSystem.LowLevel.GamepadState());
inject(new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.A), new UnityEngine.InputSystem.LowLevel.GamepadState { leftStick = new UnityEngine.Vector2(0.9f, 0f) });
inject(new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.E), new UnityEngine.InputSystem.LowLevel.GamepadState { leftStick = new UnityEngine.Vector2(0.9f, 0f) });
sb.Append(" sameFrameBoth=" + (ib.UsingGamepad ? "G" : "K"));
// 6) 挂起期间切换：挂起 → 手柄按钮 → 键盘新键
ib.SetSuspended(true);
inject(new UnityEngine.InputSystem.LowLevel.KeyboardState(), new UnityEngine.InputSystem.LowLevel.GamepadState());
inject(new UnityEngine.InputSystem.LowLevel.KeyboardState(), new UnityEngine.InputSystem.LowLevel.GamepadState { buttons = 1u });
sb.Append(" suspPad=" + (ib.UsingGamepad ? "G" : "K") + "/suspended=" + ib.Suspended);
inject(new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.F), new UnityEngine.InputSystem.LowLevel.GamepadState { buttons = 1u });
sb.Append(" suspKb=" + (ib.UsingGamepad ? "G" : "K") + "/suspended=" + ib.Suspended);
// 恢复
ib.SetSuspended(wasSusp);
inject(new UnityEngine.InputSystem.LowLevel.KeyboardState(), new UnityEngine.InputSystem.LowLevel.GamepadState());
ib.Load(JingDeng.Game.GameController.Instance != null ? JingDeng.Game.GameController.Instance.Save : null);
sb.Append(" restored=" + (ib.UsingGamepad ? "G" : "K") + "/susp=" + ib.Suspended);
return sb.ToString();
