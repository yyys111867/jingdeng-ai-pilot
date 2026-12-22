// 净空探针（只读）：计算角色精灵头顶与 HUD 最低文本（气泡底边）在 16:9 虚拟 320x180 下的坐标与净空。
var gc = JingDeng.Game.GameController.Instance;
if (gc == null) return "no-gc";
var hv = UnityEngine.Object.FindAnyObjectByType<JingDeng.Game.HudView>();
if (hv == null) return "no-hud";
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var ht = typeof(JingDeng.Game.HudView);
var canvas = ht.GetField("_canvas", f).GetValue(hv) as UnityEngine.Canvas;
var rootRt = canvas.transform as UnityEngine.RectTransform;
var bubble = ht.GetField("_bubble", f).GetValue(hv) as UnityEngine.RectTransform;
var tut = ht.GetField("_tutorialRoot", f).GetValue(hv) as UnityEngine.RectTransform;
var obj = ht.GetField("_objectiveRoot", f).GetValue(hv) as UnityEngine.RectTransform;
var cam = UnityEngine.Camera.main;
var pvs = UnityEngine.Object.FindObjectsByType<JingDeng.Game.PlayerView>(UnityEngine.FindObjectsSortMode.None);
UnityEngine.SpriteRenderer sprite = null;
for (var i = 0; i < pvs.Length && sprite == null; i++) { var t = pvs[i].transform.Find("PlayerVisual/Sprite"); if (t != null) sprite = t.GetComponent<UnityEngine.SpriteRenderer>(); }
UnityEngine.Canvas.ForceUpdateCanvases();
System.Func<UnityEngine.RectTransform, float[]> topBottom = (rt) => {
  if (rt == null || !rt.gameObject.activeInHierarchy) return null;
  var c = new UnityEngine.Vector3[4]; rt.GetWorldCorners(c);
  var cr = rootRt.rect;
  float ymin = float.MaxValue, ymax = float.MinValue;
  for (var i = 0; i < 4; i++) { var q = canvas.transform.InverseTransformPoint(c[i]); if (q.y < ymin) ymin = q.y; if (q.y > ymax) ymax = q.y; }
  return new[] { cr.yMax - ymax, cr.yMax - ymin };
};
var W = rootRt.rect.width; var H = rootRt.rect.height;
var sb = new System.Text.StringBuilder();
sb.Append("screen=" + UnityEngine.Screen.width + "x" + UnityEngine.Screen.height + " canvas=" + W.ToString("0.0") + "x" + H.ToString("0.0") + " scale=" + canvas.scaleFactor.ToString("0.000"));
var o = topBottom(obj); var t2 = topBottom(tut); var b = topBottom(bubble);
sb.Append("\n objectiveTopBottom=(" + (o == null ? "hidden" : o[0].ToString("0.0") + "," + o[1].ToString("0.0")) + ") tutorial=(" + (t2 == null ? "hidden" : t2[0].ToString("0.0") + "," + t2[1].ToString("0.0")) + ") bubble=(" + (b == null ? "hidden" : b[0].ToString("0.0") + "," + b[1].ToString("0.0")) + ")");
if (cam == null) { sb.Append("\n no-camera"); return sb.ToString(); }
sb.Append("\n camera: orthoSize=" + cam.orthographicSize.ToString("0.00") + " aspect=" + cam.aspect.ToString("0.000") + " pos=" + cam.transform.position.x.ToString("0.00") + "," + cam.transform.position.y.ToString("0.00") + " pixelRect=" + cam.pixelRect.width.ToString("0") + "x" + cam.pixelRect.height.ToString("0"));
if (sprite == null || !sprite.gameObject.activeInHierarchy) { sb.Append("\n no-sprite"); return sb.ToString(); }
var bd = sprite.bounds;
var headWorldY = bd.max.y;
// 视口比例（从底往上）：相机中心为 0.5
var vpHead = cam.WorldToViewportPoint(new UnityEngine.Vector3(bd.center.x, headWorldY, 0f));
var vpFeet = cam.WorldToViewportPoint(new UnityEngine.Vector3(bd.center.x, bd.min.y, 0f));
sb.Append("\n sprite: worldY=" + bd.min.y.ToString("0.000") + ".." + bd.max.y.ToString("0.000") + " heightUnits=" + bd.size.y.ToString("0.000") + " bounds=" + bd.size.x.ToString("0.000") + "x" + bd.size.y.ToString("0.000"));
sb.Append("\n viewport: headY=" + vpHead.y.ToString("0.0000") + " feetY=" + vpFeet.y.ToString("0.0000"));
// 当前画布虚拟 y（距顶，向下）：用视口比例映射到画布高度
var headTopCur = (1f - vpHead.y) * H;
var headTop169 = (1f - vpHead.y) * 180f;
sb.Append("\n headTopVirtual: current=" + headTopCur.ToString("0.0") + " (canvasH=" + H.ToString("0.0") + ") | at16:9(180)=" + headTop169.ToString("0.0"));
if (b != null) {
  sb.Append("\n clearance: current=" + (headTopCur - b[1]).ToString("0.0") + " | at16:9=" + (headTop169 - b[1]).ToString("0.0") + " (bubble bottom topDown=" + b[1].ToString("0.0") + ")");
}
if (t2 != null && b != null) sb.Append("\n bubbleActive=" + bubble.gameObject.activeSelf + " tutorialActive=" + tut.gameObject.activeSelf);
return sb.ToString();
