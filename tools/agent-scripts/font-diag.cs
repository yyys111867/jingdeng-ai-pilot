var sb = new System.Text.StringBuilder();
var installed = UnityEngine.Font.GetOSInstalledFontNames();
sb.Append("installedCount=" + (installed == null ? -1 : installed.Length));
if (installed != null) {
  var want = new[]{"Microsoft YaHei","Microsoft YaHei UI","SimHei","SimSun","NSimSun","DengXian","KaiTi","FangSong","Microsoft Sans Serif","Arial","Yu Gothic UI","Meiryo"};
  for (var w = 0; w < want.Length; w++) {
    var hit = "?";
    for (var i = 0; i < installed.Length; i++) {
      if (string.Equals(installed[i], want[w], System.StringComparison.OrdinalIgnoreCase)) { hit = installed[i]; break; }
    }
    sb.Append(" | " + want[w] + "=" + hit);
  }
}
var f = JingDeng.Game.UiFactory.EnsureFont();
sb.Append(" || UiFactoryFont=" + (f == null ? "NULL" : f.name));
string e1 = "", e2 = "";
TMPro.TMP_FontAsset p1 = null, p2 = null;
try { p1 = TMPro.TMP_FontAsset.CreateFontAsset("Microsoft YaHei", "Regular", 90); } catch (System.Exception ex) { e1 = ex.GetType().Name + ":" + ex.Message; }
try { p2 = TMPro.TMP_FontAsset.CreateFontAsset("Microsoft YaHei UI", "Regular", 90); } catch (System.Exception ex) { e2 = ex.GetType().Name + ":" + ex.Message; }
sb.Append(" || directYaHei=" + (p1 == null ? "NULL" : p1.name) + " err1=" + e1);
sb.Append(" || directYaHeiUI=" + (p2 == null ? "NULL" : p2.name) + " err2=" + e2);
var st = Resources.Load<TMPro.TMP_Settings>("TMP Settings");
sb.Append(" || TMPSettings=" + (st == null ? "NULL" : st.name));
sb.Append(" || defaultFont=" + (TMPro.TMP_Settings.defaultFontAsset == null ? "NULL" : TMPro.TMP_Settings.defaultFontAsset.name));
return sb.ToString();