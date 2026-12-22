using JingDeng.Core;
var sb = new System.Text.StringBuilder();
// --- A. 内容：已集齐 4 旧物 + 2 灯芯后的后续趟 ---
var save = Save.CreateDefault();
save.Shelf = new System.Collections.Generic.List<string> { "cup_half", "saucer", "spool", "tray_wood" };
save.WickDelivered = new[] { true, true, false };
save.Trips = 7; save.Failures = 0;
sb.Append("=== A. 内容（Shelf=4件全入架, WickDelivered=浅井+暗河）===\n");
for (var attempt = 0; attempt < 2; attempt++) {
  var plan = Levels.PlanTrip(save, 1000 + attempt, false);
  sb.Append("trip#" + attempt + ":\n");
  for (var li = 0; li < plan.Levels.Count; li++) {
    var lv = plan.Levels[li];
    sb.Append(" L" + li + ":");
    foreach (var r in lv.Rooms) {
      var ids = ""; for (var k = 0; k < r.Pickups.Count; k++) ids += (k>0?",":"") + r.Pickups[k].Item.Id + (r.Pickups[k].Hidden?"(暗)":"");
      sb.Append(" [" + r.LayoutId + " type=" + r.Type + " wake=" + (r.Wake ?? "-") + " pickups={" + ids + "} rocks=" + r.RockLanes.Count + " water=" + (r.Water != null) + " wick=" + (r.Wick != null) + "]");
    }
    sb.Append("\n");
  }
}
// --- B. 灯油/下潜/井台流程 ---
System.Action<string, TripState, SaveData, int> show = (tag, t, sv, nextRooms) => {
  var next = nextRooms; var need = next; var have = t.Oil; var margin = have - need;
  string sub = margin == 0 ? (need == 1 ? "油只够走到那一间" : "油只够走到第三间") : "灯油不动，带现在的背篓下去";
  sb.Append(tag + " lvl=" + t.LevelIndex + " room=" + t.RoomIndex + " oil=" + t.Oil + " need=" + need + " margin=" + margin + " descendSub='" + sub + "'\n");
};
sb.Append("\n=== B1. 标准流程（不浪费）===\n");
var s1 = Save.CreateDefault();
var p1 = Levels.PlanTrip(s1, 4242, true);
var t1 = Trip.Start(s1, 1);
for (var li = 0; li < 3; li++) {
  var rooms = p1.Levels[li].Rooms;
  for (var ri = 0; ri < rooms.Count; ri++) { Trip.EnterRoom(t1, rooms[ri]); sb.Append("enter L" + li + "R" + ri + " type=" + rooms[ri].Type + " -> oil=" + t1.Oil + (t1.Oil <= 0 ? "  <-- oil_out!" : "") + "\n"); }
  Trip.ReachPlatform(t1, s1);
  var nextCount = li + 1 < 3 ? p1.Levels[li + 1].Rooms.Count : 0;
  sb.Append("platform L" + li + " after +2 -> oil=" + t1.Oil + " levelName=" + PlatformView.Build(t1, s1, li + 1 < 3 ? p1.Levels[li + 1] : null).LevelName + "\n");
  var pdata = PlatformView.Build(t1, s1, li + 1 < 3 ? p1.Levels[li + 1] : null);
  sb.Append("  options: "); foreach (var o in pdata.Options) sb.Append("[" + o.Label + " | " + o.Sub + (o.Enabled ? "" : " | 置灰") + "] "); sb.Append("\n");
  if (li + 1 < 3) { Trip.Descend(t1); sb.Append("  choose descend -> LevelIndex=" + t1.LevelIndex + " (oil stays " + t1.Oil + " until EnterRoom)\n"); }
}
// --- B2. 暗河井台 1 格油（need=1, margin=0）继续下潜 ---
sb.Append("\n=== B2. 暗河井台 oil=1 -> 井底 ===\n");
var s2 = Save.CreateDefault(); s2.WickDelivered = new[] { true, true, false };
var p2 = Levels.PlanTrip(s2, 4242, false);
var t2 = Trip.Start(s2, 1);
t2.LevelIndex = 1; t2.RoomIndex = 2; t2.Oil = 1;
var pv2 = PlatformView.Build(t2, s2, p2.Levels[2]);
sb.Append("platform L1 oil=" + t2.Oil + " need=" + pv2.Need + " margin=" + pv2.Margin + " options:");
foreach (var o in pv2.Options) sb.Append(" [" + o.Label + " | " + o.Sub + "]"); sb.Append("\n");
Trip.Descend(t2);
sb.Append("descend -> LevelIndex=" + t2.LevelIndex + " oil=" + t2.Oil + "\n");
var r20 = p2.Levels[2].Rooms[0];
Trip.EnterRoom(t2, r20);
sb.Append("enter L2R0 type=" + r20.Type + " -> oil=" + t2.Oil + (t2.Oil <= 0 ? "  <-- oil_out (GameController.StepRoom 会立刻 Fail oil_out)" : "") + "\n");
// --- B3. 浅井井台 余量 0（have=3, need=3）继续下潜 ---
sb.Append("\n=== B3. 浅井井台 oil=3 need=3 margin=0 -> 暗河三间 ===\n");
var s3 = Save.CreateDefault();
var p3 = Levels.PlanTrip(s3, 4242, true);
var t3 = Trip.Start(s3, 1);
t3.Oil = 3;
sb.Append("at L0 platform oil=" + t3.Oil + " need=" + p3.Levels[1].Rooms.Count + " margin=" + (t3.Oil - p3.Levels[1].Rooms.Count) + "\n");
Trip.Descend(t3);
var rooms3 = p3.Levels[1].Rooms;
for (var ri = 0; ri < rooms3.Count; ri++) { Trip.EnterRoom(t3, rooms3[ri]); sb.Append(" enter L1R" + ri + " -> oil=" + t3.Oil + (t3.Oil <= 0 ? "  <-- oil_out（进入即灯灭，到不了井台）" : "") + "\n"); }
return sb.ToString();