var gc = JingDeng.Game.GameController.Instance;
if (gc == null || gc.Player == null || gc.CurrentRoom == null) return "no-player";
var room = gc.CurrentRoom;
if (room.RockLanes == null || room.RockLanes.Count == 0) return "no-lanes";
var t = JingDeng.Core.Tuning.Tile;
var rs = JingDeng.Core.Rooms.RocksAt(room, room.Elapsed);
var sb = new System.Text.StringBuilder();
JingDeng.Core.FallingRock pick = null;
for (var i = 0; i < rs.Count; i++) {
  sb.Append(rs[i].Tx + "@" + rs[i].Ty.ToString("0.0") + (rs[i].Falling ? ":fall " : ":tele "));
  if (rs[i].Falling && rs[i].Ty >= 7f && rs[i].Ty <= 12f) pick = rs[i];
}
if (pick == null) { UnityEngine.Time.timeScale = 1f; return "retry " + sb; }
var px = pick.Tx - 2;
gc.Player.X = px * t + 2f; gc.Player.Y = pick.Ty * t; gc.Player.Vx = 0f; gc.Player.Vy = 0f;
UnityEngine.Time.timeScale = 0f;
return "FROZEN lane=" + pick.Tx + " ty=" + pick.Ty.ToString("0.0") + " player@" + px + "," + pick.Ty.ToString("0.0") + " oil=" + gc.Oil + " " + sb;