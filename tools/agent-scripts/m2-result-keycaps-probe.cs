// 结算底部键帽提示探针：确认 [confirm] 回井口 键帽条存在、金色说明、位置与不重建。
var gc = JingDeng.Game.GameController.Instance;
if (gc == null) return "gc=null";
if (gc.Screen != "result") return "not-result screen=" + gc.Screen;
var ui = UnityEngine.Object.FindAnyObjectByType<JingDeng.Game.HubUI>();
if (ui == null) return "ui=null";
var t = typeof(JingDeng.Game.HubUI);
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var bar = t.GetField("_resHintBar", f).GetValue(ui) as JingDeng.Game.HintBar;
if (bar == null) return "resHintBar=null";
UnityEngine.Canvas.ForceUpdateCanvases();
UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(bar.Root);
var canvas = bar.Root.GetComponentInParent<UnityEngine.Canvas>();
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
var ht = typeof(JingDeng.Game.HintBar);
var items = ht.GetField("_items", f).GetValue(bar) as System.Collections.IList;
var parts = new System.Collections.Generic.List<string>();
for (var i = 0; i < items.Count; i++) {
  var go = items[i] as UnityEngine.GameObject;
  if (go == null) continue;
  var tmp = go.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
  var b = bounds(go.transform as UnityEngine.RectTransform);
  var col = tmp == null ? UnityEngine.Color.black : tmp.color;
  parts.Add(go.name + ":'" + (tmp == null ? "?" : tmp.text) + "' color=(" + col.r.ToString("0.00") + "," + col.g.ToString("0.00") + "," + col.b.ToString("0.00") + ") y=" + b[0].ToString("0.0") + ".." + b[1].ToString("0.0") + " x=" + b[2].ToString("0.0") + ".." + b[3].ToString("0.0"));
}
var rb = bounds(bar.Root);
var ib = JingDeng.Game.InputBindings.Instance;
System.Func<System.Collections.Generic.List<int>> ids = () => {
  var its = ht.GetField("_items", f).GetValue(bar) as System.Collections.IList;
  var list = new System.Collections.Generic.List<int>();
  for (var i = 0; i < its.Count; i++) { var go = its[i] as UnityEngine.GameObject; if (go != null) list.Add(go.GetInstanceID()); }
  return list;
};
var before = ids();
t.GetMethod("Refresh", f).Invoke(ui, null);
var after = ids();
var same = before.Count == after.Count;
for (var i = 0; i < before.Count && same; i++) if (before[i] != after[i]) same = false;
return "device=" + (ib.UsingGamepad ? "G" : "K") + " confirm=" + ib.GetKey("confirm") + " sig='" + (string)t.GetField("_resHintSig", f).GetValue(ui) + "'"
  + "\n resHintRoot(y=" + rb[0].ToString("0.0") + ".." + rb[1].ToString("0.0") + " x=" + rb[2].ToString("0.0") + ".." + rb[3].ToString("0.0") + ")"
  + " items=[" + string.Join(" | ", parts.ToArray()) + "]"
  + "\n refreshNoRebuild=" + same + " legacyResPrompt=" + (t.GetField("_resPrompt", f) != null);