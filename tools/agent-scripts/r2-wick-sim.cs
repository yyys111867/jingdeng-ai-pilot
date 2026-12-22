// 第二轮修复探针：灯芯房甲/乙真实物理模拟（纯 Physics.Step 固定步长；先冻结 Time.timeScale=0 隔离实机循环）。
UnityEngine.Time.timeScale = 0f;
var gc = JingDeng.Game.GameController.Instance;
if (gc == null) return "no-gc";
var dt = 1f / 60f;
System.Func<JingDeng.Core.PlayerBody, JingDeng.Core.RoomInstance, string> st = (p, room) => {
  var g = JingDeng.Core.Physics.PlayerGrid(p);
  var near = System.Math.Abs(g.Tx - room.Exit.Tx) <= 1 && System.Math.Abs(g.Ty - room.Exit.Ty) <= 1;
  return "x=" + p.X.ToString("0.0") + " y=" + p.Y.ToString("0.0") + " grid=" + g.Tx + "," + g.Ty
    + " vx=" + p.Vx.ToString("0.0") + " vy=" + p.Vy.ToString("0.0")
    + " onGround=" + p.OnGround + " onLadder=" + p.OnLadder + " nearExit=" + near;
};
System.Func<int> heavyNow = () => {
  var h = 0;
  for (var i = 0; i < gc.Trip.Pack.Count; i++) if (gc.Trip.Pack[i] != null && gc.Trip.Pack[i].Size >= 2) h++;
  return h;
};
System.Func<JingDeng.Core.PlayerBody, JingDeng.Core.RoomInstance, JingDeng.Core.PlayerInput, int, string, string> run = (p, room, inp, frames, tag) => {
  var heavy = heavyNow();
  for (var f = 0; f < frames; f++) JingDeng.Core.Physics.Step(p, room, inp, dt, heavy);
  return tag + " " + st(p, room);
};

System.Func<string> simWickA = () => {
  if (gc.Screen != "hub") gc.BackToHub();
  gc.Save.Trips = 0; gc.Save.Failures = 0; gc.Save.TutorialOn = false;
  if (gc.Save.Shelf != null) gc.Save.Shelf.Clear();
  gc.NotifyStateChanged();
  gc.StartTrip();
  var guard = 0;
  while (gc.Screen == "room" && gc.CurrentRoom != null && gc.CurrentRoom.LayoutId != "wick_a" && guard++ < 4) gc.LeaveRoom();
  var room = gc.CurrentRoom;
  if (room == null || room.LayoutId != "wick_a") return "A: no-room screen=" + gc.Screen;
  var p = gc.Player;
  var t = JingDeng.Core.Tuning.Tile;
  p.X = 4 * t + 2f; p.Y = 12 * t - 22f; p.Vx = 0f; p.Vy = 0f; p.OnGround = true; p.OnLadder = false;
  var before = JingDeng.Core.Physics.PlayerGrid(p);
  gc.TakeWick();
  var s = new System.Text.StringBuilder();
  s.Append("A[" + room.LayoutId + " wake=" + (room.Wake ?? "-") + " wick=" + room.Wick.Tx + "," + room.Wick.Ty + " exit=" + room.Exit.Tx + "," + room.Exit.Ty
    + " stand=" + before.Tx + "," + before.Ty + " taken=" + room.Wick.Taken + " awake=" + room.Awake + " pack=" + gc.Trip.Pack.Count + " heavy=" + heavyNow() + "]");
  s.Append("\n 0:" + st(p, room));
  var inp = new JingDeng.Core.PlayerInput();
  inp.Left = true; inp.Up = true;
  s.Append("\n " + run(p, room, inp, 60, "1(L+U 1.0s):"));
  s.Append("\n  check1: X<=42=" + (p.X <= 42f) + " OnLadder=" + p.OnLadder);
  inp.Left = false;
  s.Append("\n " + run(p, room, inp, 120, "2(U 2.0s):"));
  var g2 = JingDeng.Core.Physics.PlayerGrid(p);
  s.Append("\n  check2: gridRow=" + g2.Ty + " (<=5:" + (g2.Ty <= 5) + ") col=" + g2.Tx);
  inp.Up = false; inp.Right = true;
  var heavy = heavyNow();
  var reachedAt = -1;
  for (var f = 0; f < 390; f++)
  {
    JingDeng.Core.Physics.Step(p, room, inp, dt, heavy);
    var g = JingDeng.Core.Physics.PlayerGrid(p);
    if (reachedAt < 0 && System.Math.Abs(g.Tx - room.Exit.Tx) <= 1 && System.Math.Abs(g.Ty - room.Exit.Ty) <= 1)
    {
      reachedAt = f + 1;
      s.Append("\n reachExit frame=" + reachedAt + ": " + st(p, room));
    }
  }
  s.Append("\n 3(R 6.5s): " + st(p, room) + " reachedAtFrame=" + reachedAt);
  return s.ToString();
};

System.Func<string> simWickB = () => {
  for (var attempt = 0; attempt < 20; attempt++)
  {
    if (gc.Screen != "hub") gc.BackToHub();
    gc.Save.Trips = 0; gc.Save.Failures = 0; gc.Save.TutorialOn = false;
    if (gc.Save.Shelf != null) gc.Save.Shelf.Clear();
    gc.NotifyStateChanged();
    gc.StartTrip();
    var guard = 0;
    while (gc.Screen == "room" && guard++ < 6) gc.LeaveRoom();
    if (gc.Screen != "platform") return "B: not-platform " + gc.Screen;
    gc.Choose("descend");
    guard = 0;
    while (gc.Screen == "room" && gc.CurrentRoom != null && gc.CurrentRoom.LayoutId != "wick_b" && guard++ < 6) gc.LeaveRoom();
    var room = gc.CurrentRoom;
    if (room == null || room.LayoutId != "wick_b" || gc.Screen != "room") continue;
    if (room.Wake != "water") continue;
    var p = gc.Player;
    var t = JingDeng.Core.Tuning.Tile;
    // 站在灯芯左侧一格（col24,row11）——右侧就是 W(25) 与梯井 H(26)
    p.X = 24 * t + 2f; p.Y = 12 * t - 22f; p.Vx = 0f; p.Vy = 0f; p.OnGround = true; p.OnLadder = false;
    var before = JingDeng.Core.Physics.PlayerGrid(p);
    gc.TakeWick();
    var s = new System.Text.StringBuilder();
    s.Append("B[attempt=" + attempt + " " + room.LayoutId + " wake=" + room.Wake + " wick=" + room.Wick.Tx + "," + room.Wick.Ty + " exit=" + room.Exit.Tx + "," + room.Exit.Ty
      + " stand=" + before.Tx + "," + before.Ty + " taken=" + room.Wick.Taken + " awake=" + room.Awake + " pack=" + gc.Trip.Pack.Count + " heavy=" + heavyNow() + " level=" + gc.Trip.LevelIndex + "]");
    s.Append("\n 0:" + st(p, room));
    var inp = new JingDeng.Core.PlayerInput();
    inp.Right = true; inp.Up = true;
    s.Append("\n " + run(p, room, inp, 60, "1(R+U 1.0s):"));
    s.Append("\n  check1: X>=410=" + (p.X >= 410f) + " OnLadder=" + p.OnLadder);
    inp.Right = false;
    s.Append("\n " + run(p, room, inp, 120, "2(U 2.0s):"));
    var g2 = JingDeng.Core.Physics.PlayerGrid(p);
    s.Append("\n  check2: gridRow=" + g2.Ty + " (<=5:" + (g2.Ty <= 5) + ") col=" + g2.Tx);
    inp.Up = false; inp.Left = true;
    var heavy = heavyNow();
    var reachedAt = -1;
    for (var f = 0; f < 390; f++)
    {
      JingDeng.Core.Physics.Step(p, room, inp, dt, heavy);
      var g = JingDeng.Core.Physics.PlayerGrid(p);
      if (reachedAt < 0 && System.Math.Abs(g.Tx - room.Exit.Tx) <= 1 && System.Math.Abs(g.Ty - room.Exit.Ty) <= 1)
      {
        reachedAt = f + 1;
        s.Append("\n reachExit frame=" + reachedAt + ": " + st(p, room));
      }
    }
    s.Append("\n 3(L 6.5s): " + st(p, room) + " reachedAtFrame=" + reachedAt);
    return s.ToString();
  }
  return "B: could not get wick_b wake=water in 20 attempts";
};

var outA = simWickA();
var outB = simWickB();
if (gc.Screen != "hub") gc.BackToHub();
UnityEngine.Time.timeScale = 1f;
return outA + "\n" + outB + "\n timeScale=" + UnityEngine.Time.timeScale + " screen=" + gc.Screen + " failures=" + gc.Save.Failures;
