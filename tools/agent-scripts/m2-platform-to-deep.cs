// 从浅井井台继续下潜，走完暗河三间到暗河井台；补油到 4、跳过三句，便于截记忆三态（m1 已想起 / m2 下一层可达 / m3 未想起）。
var gc = JingDeng.Game.GameController.Instance;
if (gc == null || gc.Screen != "platform" || gc.Trip == null) return "not-platform screen=" + (gc == null ? "null" : gc.Screen);
gc.Choose("descend");
var guard = 0;
while (gc.Screen == "room" && guard++ < 8) gc.LeaveRoom();
if (gc.Screen != "platform" || gc.Trip == null) return "not-platform2 screen=" + gc.Screen;
gc.Trip.Oil = 4;
gc.NotifyStateChanged();
var ui = UnityEngine.Object.FindAnyObjectByType<JingDeng.Game.PlatformUI>();
var t = typeof(JingDeng.Game.PlatformUI);
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var lines = t.GetField("_lines", f).GetValue(ui) as System.Collections.IList;
if (lines != null && lines.Count > 0) {
  t.GetField("_linesShown", f).SetValue(ui, lines.Count);
  t.GetMethod("UpdateLineTexts", f).Invoke(ui, null);
}
t.GetMethod("UpdateDynamic", f).Invoke(ui, null);
return "screen=" + gc.Screen + " level=" + gc.Trip.LevelIndex + " oil=" + gc.Oil + " m1=" + gc.Save.M1 + " m2=" + gc.Save.M2 + " m3=" + gc.Save.M3 + " scouted=" + gc.Trip.Scouted;
