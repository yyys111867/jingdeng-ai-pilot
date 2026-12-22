// 井台布局探针：输出关键 Rect 在画布底边坐标系（0=画布底边）的上下边，并核对当前虚拟高度与 156 / 156.5 / 180 高度下的净空。
var ui = UnityEngine.Object.FindAnyObjectByType<JingDeng.Game.PlatformUI>();
if (ui == null) return "ui=null";
var t = typeof(JingDeng.Game.PlatformUI);
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
UnityEngine.Canvas.ForceUpdateCanvases();
var canvas = t.GetField("_canvas", f).GetValue(ui) as UnityEngine.Canvas;
if (canvas == null) return "canvas=null";
var root = canvas.transform as UnityEngine.RectTransform;
var h = root.rect.height;
var w = root.rect.width;
System.Func<UnityEngine.RectTransform, float[]> bounds = (rt) => {
  var c = new UnityEngine.Vector3[4];
  rt.GetWorldCorners(c);
  var lo = float.MaxValue; var hi = float.MinValue; var xlo = float.MaxValue; var xhi = float.MinValue;
  for (var i = 0; i < 4; i++) {
    var local = canvas.transform.InverseTransformPoint(c[i]);
    var y = local.y + h * 0.5f;
    var x = local.x + w * 0.5f;
    if (y < lo) lo = y;
    if (y > hi) hi = y;
    if (x < xlo) xlo = x;
    if (x > xhi) xhi = x;
  }
  return new[] { lo, hi, xlo, xhi };
};
System.Func<UnityEngine.RectTransform, string> span = (rt) => {
  if (rt == null) return "null";
  var b = bounds(rt);
  return "y=" + b[0].ToString("0.00") + ".." + b[1].ToString("0.00") + " x=" + b[2].ToString("0.00") + ".." + b[3].ToString("0.00") + "(active=" + rt.gameObject.activeInHierarchy + ")";
};
var sb = new System.Text.StringBuilder();
sb.Append("canvas=" + w.ToString("0.0") + "x" + h.ToString("0.0"));
var options = t.GetField("_optionsBar", f).GetValue(ui) as UnityEngine.RectTransform;
var hint = t.GetField("_keyHintBar", f).GetValue(ui) as JingDeng.Game.HintBar;
var tut = t.GetField("_tutorialText", f).GetValue(ui) as TMPro.TextMeshProUGUI;
var scoutBoxes = t.GetField("_scoutBoxes", f).GetValue(ui) as System.Array;
var cap = t.GetField("_scoutCaption", f).GetValue(ui) as TMPro.TextMeshProUGUI;
if (hint != null) UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(hint.Root);
var ob = bounds(options);
sb.Append("\n optionsBar=" + span(options));
sb.Append("\n keyHint=" + span(hint == null ? null : hint.Root));
sb.Append("\n tutorial=" + span(tut == null ? null : tut.rectTransform) + " text='" + (tut == null ? "" : tut.text) + "'");
var minScout = float.MaxValue; var maxScout = float.MinValue;
for (var i = 0; i < 3; i++) {
  var b = scoutBoxes == null ? null : scoutBoxes.GetValue(i) as UnityEngine.RectTransform;
  if (b == null || !b.gameObject.activeInHierarchy) continue;
  var bb = bounds(b);
  if (bb[0] < minScout) minScout = bb[0];
  if (bb[1] > maxScout) maxScout = bb[1];
  sb.Append("\n scout" + i + "=" + span(b));
}
sb.Append("\n scoutRow=" + minScout.ToString("0.00") + ".." + maxScout.ToString("0.00"));
var capLo = 999f;
if (cap != null) {
  capLo = bounds(cap.rectTransform)[0];
  sb.Append("\n scoutCaption=" + span(cap.rectTransform) + " text='" + cap.text.Replace("\n", "/") + "'");
}
var topElementBottom = Mathf.Min(minScout, capLo);
var tutB = bounds(tut.rectTransform);
var hintB = bounds(hint.Root);
sb.Append("\n measured: optionsTop=" + ob[1].ToString("0.00") + " hint=" + hintB[0].ToString("0.00") + ".." + hintB[1].ToString("0.00") + " tutorial=" + tutB[0].ToString("0.00") + ".." + tutB[1].ToString("0.00") + " topElementBottom=" + topElementBottom.ToString("0.00"));
sb.Append("\n gapsNow: optionsTop->hint=" + (hintB[0] - ob[1]).ToString("0.00") + " hint->tutorial=" + (tutB[0] - hintB[1]).ToString("0.00") + " tutorial->topElement=" + (topElementBottom - tutB[1]).ToString("0.00"));
var topDist = h - topElementBottom;
System.Func<float, string> atH = (H) => {
  var bottom = H - topDist;
  return "H=" + H.ToString("0.0") + " topElBottom=" + bottom.ToString("0.00") + " tutorialTop=" + tutB[1].ToString("0.00") + " gap=" + (bottom - tutB[1]).ToString("0.00");
};
sb.Append("\n predicted: " + atH(180f) + " | " + atH(156.5f) + " | " + atH(156f) + " | " + atH(155f));
return sb.ToString();
