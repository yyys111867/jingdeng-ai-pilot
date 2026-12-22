// 看前路预览「−1」标签探针：OilStrip 标签 active / 文本 / 颜色 / 位置尺寸，与闪烁油格的重叠关系；同时报 HUD OilStrip 标签状态。
var gc = JingDeng.Game.GameController.Instance;
if (gc == null) return "gc=null";
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var sb = new System.Text.StringBuilder();
var hv = UnityEngine.Object.FindAnyObjectByType<JingDeng.Game.HudView>();
if (hv != null) {
  var ho = typeof(JingDeng.Game.HudView).GetField("_oil", f).GetValue(hv) as JingDeng.Game.OilStrip;
  if (ho != null) {
    var hl = typeof(JingDeng.Game.OilStrip).GetField("_minusLabel", f).GetValue(ho) as TMPro.TextMeshProUGUI;
    sb.Append("hudMinusActive=" + (hl != null && hl.gameObject.activeSelf) + " screen=" + gc.Screen + " ");
  }
}
if (gc.Screen != "platform") return sb.ToString() + "not-platform";
var ui = UnityEngine.Object.FindAnyObjectByType<JingDeng.Game.PlatformUI>();
if (ui == null || gc.Trip == null) return sb.ToString() + "ui/trip=null";
var pt = typeof(JingDeng.Game.PlatformUI);
var oil = pt.GetField("_oil", f).GetValue(ui) as JingDeng.Game.OilStrip;
var previewAfter = (int)pt.GetField("_previewAfter", f).GetValue(ui);
var ot = typeof(JingDeng.Game.OilStrip);
var label = ot.GetField("_minusLabel", f).GetValue(oil) as TMPro.TextMeshProUGUI;
var frames = ot.GetField("_frames", f).GetValue(oil) as System.Array;
var fills = ot.GetField("_fills", f).GetValue(oil) as System.Array;
var root = oil.Root;
UnityEngine.Canvas.ForceUpdateCanvases();
var blink = new System.Collections.Generic.List<string>();
for (var i = 0; i < fills.Length; i++) {
  var fill = fills.GetValue(i) as UnityEngine.UI.Image;
  if (fill == null) continue;
  var c = fill.color;
  if (c.r > 0.8f && c.g < 0.45f && c.b < 0.45f) blink.Add(i + "(a=" + c.a.ToString("0.00") + ")");
}
var lblRt = label.rectTransform;
var lp = lblRt.anchoredPosition;
var ls = lblRt.sizeDelta;
var lc = label.color;
var sb2 = new System.Text.StringBuilder();
sb2.Append(sb.ToString());
sb2.Append("previewOn=" + gc.ScoutPreviewOn + " oil=" + gc.Trip.Oil + " previewAfter=" + previewAfter);
sb2.Append("\n label=" + label.gameObject.name + " active=" + label.gameObject.activeSelf + " text='" + label.text + "' code0=U+" + ((int)label.text[0]).ToString("X4")
  + " color=(" + lc.r.ToString("0.00") + "," + lc.g.ToString("0.00") + "," + lc.b.ToString("0.00") + ")");
sb2.Append("\n oilRoot(" + root.rect.width.ToString("0.0") + "x" + root.rect.height.ToString("0.0") + ") labelAnchoredPos=(" + lp.x.ToString("0.00") + "," + lp.y.ToString("0.00") + ") size=(" + ls.x.ToString("0.00") + "x" + ls.y.ToString("0.00") + ")");
sb2.Append("\n flashCells=[" + string.Join(",", blink.ToArray()) + "]");
if (previewAfter >= 0 && previewAfter < frames.Length) {
  var frt = (frames.GetValue(previewAfter) as UnityEngine.UI.Image).rectTransform;
  var cp = frt.anchoredPosition;
  var cs = frt.sizeDelta;
  sb2.Append("\n cell" + previewAfter + " anchoredPos=(" + cp.x.ToString("0.00") + "," + cp.y.ToString("0.00") + ") size=(" + cs.x.ToString("0.00") + "x" + cs.y.ToString("0.00") + ")");
  var inside = lp.x >= cp.x - 0.01f && lp.x + ls.x <= cp.x + cs.x + 0.01f && lp.y <= cp.y + 0.01f && lp.y - ls.y >= cp.y - cs.y - 0.01f;
  sb2.Append(" labelInsideCell=" + inside + " xExact=" + (Mathf.Abs(lp.x - cp.x) < 0.01f) + " sizeExact=" + (Mathf.Abs(ls.x - cs.x) < 0.01f && Mathf.Abs(ls.y - cs.y) < 0.01f));
}
return sb2.ToString();