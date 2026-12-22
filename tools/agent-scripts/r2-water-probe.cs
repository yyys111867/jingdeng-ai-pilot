// 第二轮探针：涨水时长 —— wick_a（浅井醒水）/ wick_b（暗河醒水）/ water_a（暗河普通水屋）。
UnityEngine.Time.timeScale = 0f;
var gc = JingDeng.Game.GameController.Instance;
if (gc == null) return "no-gc";
var sb = new System.Text.StringBuilder();
var tile = JingDeng.Core.Tuning.Tile;
System.Func<JingDeng.Core.RoomInstance, string> fmt = (room) => {
  var w = room.Water;
  if (w == null) return room.LayoutId + ": no-water";
  var span = (float)(w.StartRow - w.EndRow);
  var tRow10 = (w.StartRow - 10f) / span * w.Duration;
  // 玩家站在房间底层（P 所在格）时中心行：Y=(P.Ty+1)*16-22，中心=Y+11
  var cy = (room.Spawn.Ty + 1) * tile - JingDeng.Core.Tuning.PlayerH + JingDeng.Core.Tuning.PlayerH / 2f;
  var centerRow = cy / tile;
  var tDrown = (w.StartRow - centerRow) / span * w.Duration;
  return room.LayoutId + "/" + room.Type + "/wake=" + (room.Wake ?? "-") + "/lvl=" + room.LevelIndex
    + ": Duration=" + w.Duration.ToString("0.00") + "s StartRow=" + w.StartRow + " EndRow=" + w.EndRow + " awake=" + room.Awake
    + " | t(StartRow->row10)=" + tRow10.ToString("0.00") + "s"
    + " | spawnCenterRow=" + centerRow.ToString("0.00") + " t(水淹到中心行)=" + tDrown.ToString("0.00") + "s";
};
// 1) wick_a：第一趟（浅井第 3 间）
if (gc.Screen != "hub") gc.BackToHub();
gc.Save.Trips = 0; gc.Save.Failures = 0; gc.Save.TutorialOn = false;
if (gc.Save.Shelf != null) gc.Save.Shelf.Clear();
gc.NotifyStateChanged();
gc.StartTrip();
var guard = 0;
while (gc.Screen == "room" && gc.CurrentRoom != null && gc.CurrentRoom.LayoutId != "wick_a" && guard++ < 4) gc.LeaveRoom();
if (gc.CurrentRoom != null && gc.CurrentRoom.LayoutId == "wick_a") sb.Append("wick_a: " + fmt(gc.CurrentRoom) + "\n");
// 2) 暗河：water_a 与 wick_b（醒水）
var gotWater = false; var gotWickB = false;
for (var attempt = 0; attempt < 25 && !(gotWater && gotWickB); attempt++)
{
  if (gc.Screen != "hub") gc.BackToHub();
  gc.Save.Trips = 0; gc.Save.Failures = 0; gc.Save.TutorialOn = false;
  if (gc.Save.Shelf != null) gc.Save.Shelf.Clear();
  gc.NotifyStateChanged();
  gc.StartTrip();
  guard = 0;
  while (gc.Screen == "room" && guard++ < 6) gc.LeaveRoom();
  if (gc.Screen != "platform") break;
  gc.Choose("descend");
  guard = 0;
  while (gc.Screen == "room" && gc.CurrentRoom != null && gc.CurrentRoom.LayoutId != "wick_b" && guard++ < 6)
  {
    var r = gc.CurrentRoom;
    if (!gotWater && r != null && r.LayoutId == "water_a") { sb.Append("water_a: " + fmt(r) + "\n"); gotWater = true; }
    gc.LeaveRoom();
  }
  var wb = gc.CurrentRoom;
  if (!gotWickB && wb != null && wb.LayoutId == "wick_b" && wb.Wake == "water" && gc.Screen == "room") { sb.Append("wick_b: " + fmt(wb) + "\n"); gotWickB = true; }
}
sb.Append("Tuning.WaterClose=[" + JingDeng.Core.Tuning.WaterClose[0] + "," + JingDeng.Core.Tuning.WaterClose[1] + "," + JingDeng.Core.Tuning.WaterClose[2] + "] WickWakeCloseRatio=" + JingDeng.Core.Tuning.WickWakeCloseRatio);
if (gc.Screen != "hub") gc.BackToHub();
UnityEngine.Time.timeScale = 1f;
return sb.ToString();
