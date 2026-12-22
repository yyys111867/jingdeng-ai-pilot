// 回归：灯芯房逃生文案左右（ObjectiveFor / EscapeHint 按 Wick.Tx 与 Exit.Tx 判定：甲左梯右出、乙右梯左出）。
var sb = new System.Text.StringBuilder();
var cases = new[] {
  new[] { "wick_a", "water", "0" }, new[] { "wick_b", "water", "1" }, new[] { "wick_a", "rock", "0" }, new[] { "wick_b", "rock", "1" }
};
foreach (var c in cases)
{
  var room = JingDeng.Core.Rooms.Build(
    new JingDeng.Core.RoomSpec { LayoutId = c[0], Type = "wick", Wake = c[1], Index = 2 },
    new JingDeng.Core.RoomContext { LevelIndex = int.Parse(c[2]), Rng = new JingDeng.Core.Rng(7), Save = new JingDeng.Core.SaveData() });
  var preText = JingDeng.Game.HudView.ObjectiveFor(room);
  room.Wick.Taken = true;
  room.Awake = true;
  var obj = JingDeng.Game.HudView.ObjectiveFor(room);
  var esc = JingDeng.Game.HudView.EscapeHint(room);
  // 梯井列：W 旁边那一列 H（甲 W.Tx-1 / 乙 W.Tx+1），出口在另一侧
  var ladderTx = room.Wick.Tx + (room.Wick.Tx < room.Exit.Tx ? -1 : 1);
  var ladderIsLeft = ladderTx < room.Exit.Tx;
  var expect = ladderIsLeft ? "左" : "右";
  var okObj = obj.Contains(expect + "侧梯子");
  var okEsc = esc.Contains(expect + "侧梯子");
  sb.Append("\n " + c[0] + "/wake=" + c[1] + ": W=" + room.Wick.Tx + "," + room.Wick.Ty + " Exit=" + room.Exit.Tx + "," + room.Exit.Ty + " ladderCol=" + ladderTx + " ladderSide=" + expect
    + " | 拿芯前: '" + preText + "' | 醒后目标: '" + obj + "' ok=" + okObj + " | 喊话: '" + esc + "' ok=" + okEsc);
}
return sb.ToString();