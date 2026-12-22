// 探针：井台底部键帽提示 / 预览提示 / 选项数字芯片 / 设备状态（只读）。
var ui = UnityEngine.Object.FindAnyObjectByType<JingDeng.Game.PlatformUI>();
if (ui == null) return "ui=null";
var t = typeof(JingDeng.Game.PlatformUI);
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
UnityEngine.Canvas.ForceUpdateCanvases();
var sb = new System.Text.StringBuilder();
var ib = JingDeng.Game.InputBindings.Instance;
var gc = JingDeng.Game.GameController.Instance;
sb.Append("screen=" + (gc == null ? "null" : gc.Screen) + " device=" + (ib.UsingGamepad ? "G" : "K") + " preview=" + (gc != null && gc.ScoutPreviewOn));
var lines = t.GetField("_lines", f).GetValue(ui) as System.Collections.IList;
var shown = (int)t.GetField("_linesShown", f).GetValue(ui);
sb.Append(" lines=" + shown + "/" + (lines == null ? 0 : lines.Count));
System.Func<JingDeng.Game.HintBar, string> dump = (hb) => {
  if (hb == null) return "null";
  UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(hb.Root);
  var ht = typeof(JingDeng.Game.HintBar);
  var items = ht.GetField("_items", f).GetValue(hb) as System.Collections.IList;
  var parts = new System.Collections.Generic.List<string>();
  for (var i = 0; i < items.Count; i++) {
    var go = items[i] as UnityEngine.GameObject;
    if (go == null) { parts.Add("null"); continue; }
    var tmp = go.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
    var img = go.GetComponent<UnityEngine.UI.Image>();
    var s = go.name + "=" + (tmp == null ? "?" : tmp.text);
    if (img != null) s += "(" + UnityEngine.ColorUtility.ToHtmlStringRGB(img.color) + ")";
    parts.Add(s);
  }
  return string.Join(" ", parts.ToArray()) + " |pos=" + hb.Root.anchoredPosition.ToString("0.0") + " size=" + hb.Root.rect.size.ToString("0.0") + " active=" + hb.Root.gameObject.activeInHierarchy;
};
var keyHint = t.GetField("_keyHintBar", f).GetValue(ui) as JingDeng.Game.HintBar;
var previewBar = t.GetField("_previewBar", f).GetValue(ui) as JingDeng.Game.HintBar;
sb.Append("\n keyHint=[" + dump(keyHint) + "]");
sb.Append("\n previewHint=[" + dump(previewBar) + "]");
var roots = t.GetField("_optRoots", f).GetValue(ui) as System.Array;
var titles = t.GetField("_optTitles", f).GetValue(ui) as System.Array;
var subs = t.GetField("_optSubs", f).GetValue(ui) as System.Array;
var digits = t.GetField("_optDigitFrames", f).GetValue(ui) as System.Array;
var parts2 = new System.Collections.Generic.List<string>();
for (var i = 0; i < 3; i++) {
  var root = roots.GetValue(i) as UnityEngine.RectTransform;
  var title = titles.GetValue(i) as TMPro.TextMeshProUGUI;
  var sub = subs.GetValue(i) as TMPro.TextMeshProUGUI;
  var digit = digits.GetValue(i) as UnityEngine.UI.Image;
  if (root == null || title == null || sub == null || digit == null) continue;
  parts2.Add("opt" + i + "[active=" + root.gameObject.activeSelf + " digit=" + digit.gameObject.activeSelf + " title='" + title.text + "' titlePos=" + title.rectTransform.anchoredPosition.ToString("0.0") + " sub='" + sub.text + "']");
}
sb.Append("\n " + string.Join(" ", parts2.ToArray()));
var tut = t.GetField("_tutorialText", f).GetValue(ui) as TMPro.TextMeshProUGUI;
sb.Append("\n tutorial='" + (tut == null ? "" : tut.text) + "' active=" + (tut != null && tut.gameObject.activeSelf));
return sb.ToString();