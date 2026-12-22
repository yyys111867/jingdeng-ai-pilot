// 井口键帽提示探针：读底线提示条与出发口提示的子物体（芯片名 + 说明文本）、位置尺寸与容器关系；并验证连续 Refresh 不重建。
var gc = JingDeng.Game.GameController.Instance;
if (gc == null) return "gc=null";
if (gc.Screen != "hub") return "not-hub screen=" + gc.Screen;
var ui = UnityEngine.Object.FindAnyObjectByType<JingDeng.Game.HubUI>();
if (ui == null) return "ui=null";
var t = typeof(JingDeng.Game.HubUI);
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var hubBar = t.GetField("_hubHintBar", f).GetValue(ui) as JingDeng.Game.HintBar;
var depBar = t.GetField("_departHintBar", f).GetValue(ui) as JingDeng.Game.HintBar;
if (hubBar == null || depBar == null) return "bar=null hub=" + (hubBar != null) + " dep=" + (depBar != null);
UnityEngine.Canvas.ForceUpdateCanvases();
UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(hubBar.Root);
UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(depBar.Root);
var canvas = hubBar.Root.GetComponentInParent<UnityEngine.Canvas>();
System.Func<UnityEngine.RectTransform, float[]> bounds = (rt) => {
  var c = new UnityEngine.Vector3[4];
  rt.GetWorldCorners(c);
  var lo = float.MaxValue; var hi = float.MinValue; var xlo = float.MaxValue; var xhi = float.MinValue;
  for (var i = 0; i < 4; i++) {
    var local = canvas.transform.InverseTransformPoint(c[i]);
    if (local.y < lo) lo = local.y;
    if (local.y > hi) hi = local.y;
    if (local.x < xlo) xlo = local.x;
    if (local.x > xhi) xhi = local.x;
  }
  return new[] { lo, hi, xlo, xhi };
};
System.Func<UnityEngine.RectTransform, string> span = (rt) => {
  if (rt == null) return "null";
  var b = bounds(rt);
  return "y=" + b[0].ToString("0.0") + ".." + b[1].ToString("0.0") + " x=" + b[2].ToString("0.0") + ".." + b[3].ToString("0.0");
};
var ht = typeof(JingDeng.Game.HintBar);
System.Func<JingDeng.Game.HintBar, string> dump = (hb) => {
  var items = ht.GetField("_items", f).GetValue(hb) as System.Collections.IList;
  var parts = new System.Collections.Generic.List<string>();
  for (var i = 0; i < items.Count; i++) {
    var go = items[i] as UnityEngine.GameObject;
    if (go == null) continue;
    var tmp = go.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
    var rt = go.transform as UnityEngine.RectTransform;
    var b = bounds(rt);
    parts.Add(go.name + ":'" + (tmp == null ? "?" : tmp.text) + "'[y=" + b[0].ToString("0.0") + ".." + b[1].ToString("0.0") + " x=" + b[2].ToString("0.0") + ".." + b[3].ToString("0.0") + "]");
  }
  return "root(" + span(hb.Root) + ") items=[" + string.Join(" | ", parts.ToArray()) + "]";
};
var sb = new System.Text.StringBuilder();
var ib = JingDeng.Game.InputBindings.Instance;
sb.Append("device=" + (ib.UsingGamepad ? "G" : "K") + " confirm=" + ib.GetKey("confirm") + " select_slot=" + ib.GetKey("select_slot"));
sb.Append("\n hubSig='" + (string)t.GetField("_hubHintSig", f).GetValue(ui) + "' depSig='" + (string)t.GetField("_departHintSig", f).GetValue(ui) + "'");
var bottom = hubBar.Root.parent as UnityEngine.RectTransform;
var depart = depBar.Root.parent as UnityEngine.RectTransform;
sb.Append("\n bottomBar(" + span(bottom) + ") hint: " + dump(hubBar));
sb.Append("\n depart(" + span(depart) + ") hint: " + dump(depBar));
var title = depart.Find("Title") as UnityEngine.RectTransform;
if (title != null) {
  var tb = bounds(title); var db = bounds(depBar.Root); var pb = bounds(depart); var bb = bounds(hubBar.Root); var bpb = bounds(bottom);
  sb.Append("\n departTitle(" + span(title) + ") titleBottom=" + tb[0].ToString("0.0") + " hintTop=" + db[1].ToString("0.0") + " overlap=" + (tb[0] < db[1] - 0.01f));
  sb.Append(" insideDepart=" + (db[0] >= pb[0] - 0.01f && db[1] <= pb[1] + 0.01f && db[2] >= pb[2] - 0.01f && db[3] <= pb[3] + 0.01f));
  sb.Append(" hubInsideBottomBar=" + (bb[0] >= bpb[0] - 0.01f && bb[1] <= bpb[1] + 0.01f && bb[2] >= bpb[2] - 0.01f && bb[3] <= bpb[3] + 0.01f));
}
System.Func<System.Collections.Generic.List<int>> ids = () => {
  var items = ht.GetField("_items", f).GetValue(hubBar) as System.Collections.IList;
  var list = new System.Collections.Generic.List<int>();
  for (var i = 0; i < items.Count; i++) { var go = items[i] as UnityEngine.GameObject; if (go != null) list.Add(go.GetInstanceID()); }
  return list;
};
var before = ids();
t.GetMethod("Refresh", f).Invoke(ui, null);
t.GetMethod("Refresh", f).Invoke(ui, null);
var after = ids();
var same = before.Count == after.Count;
for (var i = 0; i < before.Count && same; i++) if (before[i] != after[i]) same = false;
sb.Append("\n refreshNoRebuild=" + same + " count=" + after.Count);
sb.Append(" legacyFields=" + ((t.GetField("_hubHintText", f) != null) || (t.GetField("_departSub", f) != null) || (t.GetField("_resPrompt", f) != null)));
return sb.ToString();