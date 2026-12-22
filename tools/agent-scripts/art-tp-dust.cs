// 落石廊：把玩家放到当前处于前兆期的那条落石道正下方（第 2 行空中），若此刻灰尘透明度够亮就冻结时间截图。
var gc = JingDeng.Game.GameController.Instance;
if (gc == null || gc.Player == null || gc.CurrentRoom == null) return "no-player";
UnityEngine.Time.timeScale = 1f;
var room = gc.CurrentRoom;
if (room.RockLanes == null || room.RockLanes.Count == 0) return "no-lanes";
var t = JingDeng.Core.Tuning.Tile;
var rs = JingDeng.Core.Rooms.RocksAt(room, room.Elapsed);
var sb = new System.Text.StringBuilder();
var targetTx = -1;
for (var i = 0; i < rs.Count; i++)
{
    sb.Append(rs[i].Tx).Append(rs[i].Falling ? ":fall " : ":tele ");
    if (!rs[i].Falling && targetTx < 0) targetTx = rs[i].Tx;
}
if (targetTx < 0) return "retry(no-tele) " + sb;
gc.Player.X = targetTx * t + 2f; gc.Player.Y = 2 * t - 6f; gc.Player.Vx = 0f; gc.Player.Vy = 0f;
var flicker = 0.3f + 0.7f * UnityEngine.Mathf.PingPong(UnityEngine.Time.time * 3.3f, 1f);
if (flicker >= 0.6f) { UnityEngine.Time.timeScale = 0f; return "FROZEN tx=" + targetTx + " alpha=" + flicker + " " + sb; }
return "retry(alpha=" + flicker + ") " + sb;
