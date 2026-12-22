var gc = JingDeng.Game.GameController.Instance;
if (gc == null || gc.Player == null || gc.CurrentRoom == null) return "no-player";
UnityEngine.Time.timeScale = 1f;
var room = gc.CurrentRoom;
var t = JingDeng.Core.Tuning.Tile;
for (var i = 0; i < room.Pickups.Count; i++) {
  var p = room.Pickups[i];
  if (p == null || p.Taken || p.Item == null || p.Hidden) continue;
  var tx = p.Tx - 1; var ty = p.Ty;
  gc.Player.X = tx * t + 2f; gc.Player.Y = ty * t - 6f; gc.Player.Vx = 0f; gc.Player.Vy = 0f;
  return "near " + p.Item.Id + "@" + p.Tx + "," + p.Ty + " player@" + tx + "," + ty;
}
return "no-pickup";