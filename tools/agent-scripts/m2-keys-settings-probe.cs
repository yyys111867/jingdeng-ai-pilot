// 探针：设置面板键帽提示条 / 布局 / 音量行 / 设备状态（只读）。
var ui = UnityEngine.Object.FindAnyObjectByType<JingDeng.Game.SettingsUI>();
if (ui == null) return "ui=null";
var t = typeof(JingDeng.Game.SettingsUI);
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
UnityEngine.Canvas.ForceUpdateCanvases();
var sb = new System.Text.StringBuilder();
var open = (bool)t.GetField("_open", f).GetValue(ui);
var capturing = (bool)t.GetField("_capturing", f).GetValue(ui);
var selected = (int)t.GetField("_selected", f).GetValue(ui);
var ib = JingDeng.Game.InputBindings.Instance;
sb.Append("open=" + open + " capturing=" + capturing + " selected=" + selected + " device=" + (ib.UsingGamepad ? "G" : "K") + " suspended=" + ib.Suspended);
var message = t.GetField("_message", f).GetValue(ui) as TMPro.TextMeshProUGUI;
var volValue = t.GetField("_volValue", f).GetValue(ui) as TMPro.TextMeshProUGUI;
var freqValue = t.GetField("_freqValue", f).GetValue(ui) as TMPro.TextMeshProUGUI;
var tutValue = t.GetField("_tutValue", f).GetValue(ui) as TMPro.TextMeshProUGUI;
sb.Append(" msg='" + (message == null ? "" : message.text) + "'");
sb.Append(" vol='" + (volValue == null ? "" : volValue.text) + "'");
sb.Append(" tut='" + (tutValue == null ? "" : tutValue.text) + "'");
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
  return string.Join(" ", parts.ToArray()) + " |pos=" + hb.Root.anchoredPosition.ToString("0.0") + " size=" + hb.Root.rect.size.ToString("0.0");
};
var footer = t.GetField("_footer", f).GetValue(ui) as JingDeng.Game.HintBar;
var resetBar = t.GetField("_resetBar", f).GetValue(ui) as JingDeng.Game.HintBar;
if (footer != null && footer.Root != null) {
  sb.Append(" footerH=" + footer.Root.rect.height.ToString("0.0") + " footerBottom=" + (footer.Root.anchoredPosition.y - footer.Root.rect.height).ToString("0.0"));
}
sb.Append("\n footer=[" + dump(footer) + "]");
sb.Append("\n reset=[" + dump(resetBar) + "]");
var canvas = t.GetField("_canvas", f).GetValue(ui) as UnityEngine.Canvas;
var panelTr = canvas.transform.Find("Panel") as UnityEngine.RectTransform;
if (panelTr != null) {
  sb.Append("\n panel=" + panelTr.rect.width.ToString("0.0") + "x" + panelTr.rect.height.ToString("0.0"));
  var rr = panelTr.Find("ResetRow") as UnityEngine.RectTransform;
  if (rr != null) sb.Append(" resetRowTop=" + rr.anchoredPosition.y.ToString("0.0") + " resetRowBottom=" + (rr.anchoredPosition.y - rr.rect.height).ToString("0.0"));
  var lastAction = panelTr.Find("Row15") as UnityEngine.RectTransform;
  if (lastAction != null) sb.Append(" row15Top=" + lastAction.anchoredPosition.y.ToString("0.0") + " row15Bottom=" + (lastAction.anchoredPosition.y - lastAction.rect.height).ToString("0.0"));
  var volRow = panelTr.Find("VolumeRow") as UnityEngine.RectTransform;
  if (volRow != null) sb.Append(" volRowTop=" + volRow.anchoredPosition.y.ToString("0.0") + " volRowBottom=" + (volRow.anchoredPosition.y - volRow.rect.height).ToString("0.0"));
}
return sb.ToString();