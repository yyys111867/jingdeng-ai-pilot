// 验证：预览态隐藏底部键帽条并清掉残留 notice；取消预览后键帽条恢复且不再带旧 notice。
var gc = JingDeng.Game.GameController.Instance;
var ui = UnityEngine.Object.FindAnyObjectByType<JingDeng.Game.PlatformUI>();
if (gc == null || ui == null || gc.Screen != "platform") return "not-platform";
var t = typeof(JingDeng.Game.PlatformUI);
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
System.Func<JingDeng.Game.HintBar, string> dump = (hb) => {
  if (hb == null) return "null";
  UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(hb.Root);
  var texts = new System.Collections.Generic.List<string>();
  for (var i = 0; i < hb.Root.childCount; i++) {
    var tmp = hb.Root.GetChild(i).GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
    if (tmp != null) texts.Add(tmp.text);
  }
  return "active=" + hb.Root.gameObject.activeSelf + " [" + string.Join(" ", texts.ToArray()) + "]";
};
var sb = new System.Text.StringBuilder();
var hb = t.GetField("_keyHintBar", f).GetValue(ui) as JingDeng.Game.HintBar;
t.GetMethod("ShowNotice", f).Invoke(ui, new object[] { "测试提示" });
t.GetMethod("UpdateDynamic", f).Invoke(ui, null);
sb.Append("noticeShown: notice='" + t.GetField("_noticeText", f).GetValue(ui) + "' keyHint=" + dump(hb));
gc.Choose("scout");
t.GetMethod("Refresh", f).Invoke(ui, null);
t.GetMethod("UpdateDynamic", f).Invoke(ui, null);
sb.Append("\n preview: previewOn=" + t.GetField("_previewOn", f).GetValue(ui) + " notice=" + (t.GetField("_noticeText", f).GetValue(ui) == null ? "null" : "'" + t.GetField("_noticeText", f).GetValue(ui) + "'") + " keyHint=" + dump(hb));
gc.CancelScout();
t.GetMethod("Refresh", f).Invoke(ui, null);
t.GetMethod("UpdateDynamic", f).Invoke(ui, null);
sb.Append("\n afterCancel: previewOn=" + t.GetField("_previewOn", f).GetValue(ui) + " keyHint=" + dump(hb));
return sb.ToString();
