// 探针：井台前路框 / 记忆行图标与布局核对（只读）。输出每个元素的 sprite/active/color/rect 与越界/重叠检查。
var ui = UnityEngine.Object.FindAnyObjectByType<JingDeng.Game.PlatformUI>();
if (ui == null) return "ui=null";
var gc = JingDeng.Game.GameController.Instance;
if (gc == null || gc.Trip == null) return "gc=null";
var t = typeof(JingDeng.Game.PlatformUI);
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
UnityEngine.Canvas.ForceUpdateCanvases();
var canvas = t.GetField("_canvas", f).GetValue(ui) as UnityEngine.Canvas;
var canvasRt = canvas.transform as UnityEngine.RectTransform;
var sb = new System.Text.StringBuilder();
var issues = new System.Collections.Generic.List<string>();
var data = gc.GetPlatformData();
sb.Append("screen=" + gc.Screen + " level=" + gc.Trip.LevelIndex + " oil=" + gc.Oil + " scouted=" + gc.Trip.Scouted + " preview=" + gc.ScoutPreviewOn);
sb.Append(" mem=[m1 recalled=" + data.MemoryIcons[0].Recalled + " next=" + data.MemoryIcons[0].AvailableNext
  + " m2 recalled=" + data.MemoryIcons[1].Recalled + " next=" + data.MemoryIcons[1].AvailableNext
  + " m3 recalled=" + data.MemoryIcons[2].Recalled + " next=" + data.MemoryIcons[2].AvailableNext + "]");

System.Func<UnityEngine.RectTransform, UnityEngine.RectTransform, float[]> lb = (rt, parent) => {
  var c = new UnityEngine.Vector3[4];
  rt.GetWorldCorners(c);
  var x0 = float.MaxValue; var x1 = float.MinValue; var y0 = float.MaxValue; var y1 = float.MinValue;
  for (var i = 0; i < 4; i++) {
    var p = parent.InverseTransformPoint(c[i]);
    if (p.x < x0) x0 = p.x; if (p.x > x1) x1 = p.x;
    if (p.y < y0) y0 = p.y; if (p.y > y1) y1 = p.y;
  }
  return new[] { x0, x1, y0, y1 };
};
System.Func<float[], string> rs = (b) => "x=" + b[0].ToString("0.0") + ".." + b[1].ToString("0.0") + " y=" + b[2].ToString("0.0") + ".." + b[3].ToString("0.0");
System.Func<UnityEngine.UI.Image, UnityEngine.RectTransform, string> dumpImg = (img, parent) => {
  if (img == null) return "null";
  var rt = img.rectTransform;
  var b = lb(rt, parent);
  return "active=" + img.gameObject.activeSelf + " enabled=" + img.enabled
    + " sprite=" + (img.sprite == null ? "null" : img.sprite.name)
    + " color=" + UnityEngine.ColorUtility.ToHtmlStringRGBA(img.color)
    + " rect=[" + rs(b) + "]";
};
System.Func<TMPro.TextMeshProUGUI, UnityEngine.RectTransform, string> dumpTxt = (txt, parent) => {
  if (txt == null) return "null";
  var b = lb(txt.rectTransform, parent);
  return "active=" + txt.gameObject.activeSelf + " text='" + txt.text + "' color=" + UnityEngine.ColorUtility.ToHtmlStringRGBA(txt.color)
    + " rect=[" + rs(b) + "]";
};
System.Func<float[], float[], bool> hit = (a, b) => {
  var ox = Mathf.Min(a[1], b[1]) - Mathf.Max(a[0], b[0]);
  var oy = Mathf.Min(a[3], b[3]) - Mathf.Max(a[2], b[2]);
  return ox > 0.25f && oy > 0.25f;
};
System.Func<float[], string, bool> insideBox = (b, name) => {
  var ok = b[0] >= -0.05f && b[1] <= 80.05f && b[2] >= -22.05f && b[3] <= 0.05f;
  if (!ok) issues.Add(name + " out-of-box " + rs(b));
  return ok;
};

// —— 前路框 ——
var boxes = t.GetField("_scoutBoxes", f).GetValue(ui) as System.Array;
var frames = t.GetField("_scoutFrames", f).GetValue(ui) as System.Array;
var fills = t.GetField("_scoutFills", f).GetValue(ui) as System.Array;
var titles = t.GetField("_scoutTitles", f).GetValue(ui) as System.Array;
var subs = t.GetField("_scoutSubs", f).GetValue(ui) as System.Array;
var roomIcons = t.GetField("_scoutRoomIcons", f).GetValue(ui) as System.Array;
var wakeIcons = t.GetField("_scoutWakeIcons", f).GetValue(ui) as System.Array;
var toolIcons = t.GetField("_scoutToolIcons", f).GetValue(ui) as System.Array;
var toolTexts = t.GetField("_scoutToolTexts", f).GetValue(ui) as System.Array;
var relicIcons = t.GetField("_scoutRelicIcons", f).GetValue(ui) as System.Array;
var relicTexts = t.GetField("_scoutRelicTexts", f).GetValue(ui) as System.Array;
var facts = data.ScoutFacts;
var boxCount = 0;
for (var i = 0; i < 3; i++) {
  var box = boxes.GetValue(i) as UnityEngine.RectTransform;
  if (box == null || !box.gameObject.activeSelf) { sb.Append("\nbox" + i + " inactive"); continue; }
  boxCount++;
  var frame = frames.GetValue(i) as UnityEngine.UI.Image;
  var fill = fills.GetValue(i) as UnityEngine.UI.Image;
  var title = titles.GetValue(i) as TMPro.TextMeshProUGUI;
  var sub = subs.GetValue(i) as TMPro.TextMeshProUGUI;
  var roomIcon = roomIcons.GetValue(i) as UnityEngine.UI.Image;
  var wakeIcon = wakeIcons.GetValue(i) as UnityEngine.UI.Image;
  var toolIcon = toolIcons.GetValue(i) as UnityEngine.UI.Image;
  var toolText = toolTexts.GetValue(i) as TMPro.TextMeshProUGUI;
  var relicIcon = relicIcons.GetValue(i) as UnityEngine.UI.Image;
  var relicText = relicTexts.GetValue(i) as TMPro.TextMeshProUGUI;
  var scouted = facts != null;
  JingDeng.Core.ScoutRoomFact fact = scouted && facts.Rooms != null && i < facts.Rooms.Count ? facts.Rooms[i] : null;
  var factStr = fact == null ? "null" : fact.Type + "/wake=" + (fact.Wake ?? "-") + "/tool=" + fact.HasTool + "/relics=" + fact.RelicCount;
  sb.Append("\nbox" + i + " fact=[" + factStr + "] fill=" + UnityEngine.ColorUtility.ToHtmlStringRGBA(fill.color) + " frame=" + UnityEngine.ColorUtility.ToHtmlStringRGBA(frame.color));
  sb.Append("\n  title " + dumpTxt(title, box));
  sb.Append("\n  sub   " + dumpTxt(sub, box));
  sb.Append("\n  RoomIcon  " + dumpImg(roomIcon, box));
  sb.Append("\n  WakeIcon  " + dumpImg(wakeIcon, box));
  sb.Append("\n  ToolIcon  " + dumpImg(toolIcon, box));
  sb.Append("\n  ToolNum   " + dumpTxt(toolText, box));
  sb.Append("\n  RelicIcon " + dumpImg(relicIcon, box));
  sb.Append("\n  RelicNum  " + dumpTxt(relicText, box));

  var visible = new System.Collections.Generic.List<string>();
  var rects = new System.Collections.Generic.List<float[]>();
  System.Action<string, UnityEngine.RectTransform, bool> add = (name, rt, isOn) => {
    if (!isOn) return;
    var b = lb(rt, box);
    visible.Add(name);
    rects.Add(b);
    insideBox(b, "box" + i + "." + name);
  };
  add("RoomIcon", roomIcon.rectTransform, roomIcon.gameObject.activeSelf && roomIcon.enabled);
  add("WakeIcon", wakeIcon.rectTransform, wakeIcon.gameObject.activeSelf && wakeIcon.enabled);
  add("ToolIcon", toolIcon.rectTransform, toolIcon.gameObject.activeSelf && toolIcon.enabled);
  add("ToolNum", toolText.rectTransform, toolText.gameObject.activeSelf && toolText.text.Length > 0);
  add("RelicIcon", relicIcon.rectTransform, relicIcon.gameObject.activeSelf && relicIcon.enabled);
  add("RelicNum", relicText.rectTransform, relicText.gameObject.activeSelf && relicText.text.Length > 0);
  add("Title", title.rectTransform, title.gameObject.activeSelf && title.text.Length > 0);
  add("Sub", sub.rectTransform, sub.gameObject.activeSelf && sub.text.Length > 0);
  var ov = new System.Collections.Generic.List<string>();
  for (var a = 0; a < rects.Count; a++) for (var b = a + 1; b < rects.Count; b++) if (hit(rects[a], rects[b])) ov.Add(visible[a] + "x" + visible[b]);
  if (ov.Count > 0) { issues.Add("box" + i + " overlap " + string.Join(",", ov.ToArray())); sb.Append("\n  overlaps=" + string.Join(",", ov.ToArray())); }
  else sb.Append("\n  overlaps=none");

  if (!scouted || fact == null) {
    if (roomIcon.gameObject.activeSelf || wakeIcon.gameObject.activeSelf || toolIcon.gameObject.activeSelf || relicIcon.gameObject.activeSelf || toolText.gameObject.activeSelf || relicText.gameObject.activeSelf) issues.Add("box" + i + " unscouted residual icon");
    if (title.text != "?") issues.Add("box" + i + " unscouted title");
    if (UnityEngine.ColorUtility.ToHtmlStringRGB(fill.color) != UnityEngine.ColorUtility.ToHtmlStringRGB(JingDeng.Game.UiFactory.PanelBg)) issues.Add("box" + i + " unscouted fill");
  } else {
    var expRoom = "icon_room_" + fact.Type;
    if (!roomIcon.gameObject.activeSelf || roomIcon.sprite == null || roomIcon.sprite.name != expRoom) issues.Add("box" + i + " roomIcon expected " + expRoom);
    var hasWake = !string.IsNullOrEmpty(fact.Wake);
    if (hasWake) {
      var expWake = "icon_wake_" + fact.Wake;
      if (!wakeIcon.gameObject.activeSelf || wakeIcon.sprite == null || wakeIcon.sprite.name != expWake) issues.Add("box" + i + " wakeIcon expected " + expWake);
    } else if (wakeIcon.gameObject.activeSelf || wakeIcon.sprite != null) issues.Add("box" + i + " wakeIcon should be off");
    if (toolIcon.gameObject.activeSelf != fact.HasTool) issues.Add("box" + i + " toolIcon mismatch");
    if (fact.HasTool) {
      if (toolIcon.sprite == null || toolIcon.sprite.name != "item_oil_pot") issues.Add("box" + i + " toolIcon sprite");
      if (!toolText.gameObject.activeSelf || toolText.text != (i + 1).ToString()) issues.Add("box" + i + " toolText mismatch '" + toolText.text + "'");
    } else if (toolText.gameObject.activeSelf) issues.Add("box" + i + " toolText should be off");
    if (relicIcon.gameObject.activeSelf != (fact.RelicCount > 0)) issues.Add("box" + i + " relicIcon mismatch");
    if (fact.RelicCount > 0) {
      if (relicIcon.sprite == null || relicIcon.sprite.name != "icon_sub_relic") issues.Add("box" + i + " relicIcon sprite");
      var expTxt = (i + 1) + "×" + fact.RelicCount;
      if (!relicText.gameObject.activeSelf || relicText.text != expTxt) issues.Add("box" + i + " relicText expected " + expTxt + " got '" + relicText.text + "'");
    } else if (relicText.gameObject.activeSelf) issues.Add("box" + i + " relicText should be off");
    if (title.gameObject.activeSelf) issues.Add("box" + i + " title should be hidden");
    if (sub.gameObject.activeSelf) issues.Add("box" + i + " sub should be hidden");
    if (UnityEngine.ColorUtility.ToHtmlStringRGB(fill.color) != UnityEngine.ColorUtility.ToHtmlStringRGB(JingDeng.Game.UiFactory.PanelLight)) issues.Add("box" + i + " scouted fill not PanelLight");
    var expFrame = fact.Type == "wick" ? JingDeng.Game.UiFactory.Gold : JingDeng.Game.UiFactory.Border;
    if (UnityEngine.ColorUtility.ToHtmlStringRGB(frame.color) != UnityEngine.ColorUtility.ToHtmlStringRGB(expFrame)) issues.Add("box" + i + " frame color");
  }
}

// —— 记忆行 ——
var memFrames = t.GetField("_memFrames", f).GetValue(ui) as System.Array;
var memFills = t.GetField("_memFills", f).GetValue(ui) as System.Array;
var memIcons = t.GetField("_memIcons", f).GetValue(ui) as System.Array;
var memLabels = t.GetField("_memLabels", f).GetValue(ui) as System.Array;
var bubble = t.GetField("_bubble", f).GetValue(ui) as UnityEngine.RectTransform;
var bubbleB = bubble == null ? null : lb(bubble, canvasRt);
sb.Append("\nmemory:");
for (var i = 0; i < 3; i++) {
  var frame = memFrames.GetValue(i) as UnityEngine.UI.Image;
  var fill = memFills.GetValue(i) as UnityEngine.UI.Image;
  var icon = memIcons.GetValue(i) as UnityEngine.UI.Image;
  var label = memLabels.GetValue(i) as TMPro.TextMeshProUGUI;
  var mi = data.MemoryIcons[i];
  var recalled = mi.Recalled;
  var next = mi.AvailableNext && !recalled;
  var boxB = lb(frame.rectTransform, canvasRt);
  var iconB = lb(icon.rectTransform, frame.rectTransform);
  sb.Append("\n  m" + (i + 1) + " state=" + (recalled ? "recalled" : (next ? "next" : "locked"))
    + " framePos=" + frame.rectTransform.anchoredPosition.ToString("0.0") + " frameSize=" + frame.rectTransform.sizeDelta.ToString("0.0")
    + " frameColor=" + UnityEngine.ColorUtility.ToHtmlStringRGBA(frame.color) + " fillColor=" + UnityEngine.ColorUtility.ToHtmlStringRGBA(fill.color)
    + "\n    icon " + dumpImg(icon, frame.rectTransform) + " label active=" + label.gameObject.activeSelf + " text='" + label.text + "'");
  if (!icon.gameObject.activeSelf || !icon.enabled || icon.sprite == null || icon.sprite.name != "icon_memory_" + (i + 1)) issues.Add("mem" + (i + 1) + " icon");
  if (label.gameObject.activeSelf) issues.Add("mem" + (i + 1) + " label should be hidden");
  var expFill = recalled ? JingDeng.Game.UiFactory.Gold : (next ? JingDeng.Game.UiFactory.PanelLight : JingDeng.Game.UiFactory.OilEmpty);
  if (UnityEngine.ColorUtility.ToHtmlStringRGB(fill.color) != UnityEngine.ColorUtility.ToHtmlStringRGB(expFill)) issues.Add("mem" + (i + 1) + " fill color");
  var expTint = recalled ? JingDeng.Game.UiFactory.Bg : (next ? JingDeng.Game.UiFactory.Cyan : JingDeng.Game.UiFactory.Hex("9A9FAB"));
  if (UnityEngine.ColorUtility.ToHtmlStringRGB(icon.color) != UnityEngine.ColorUtility.ToHtmlStringRGB(expTint)) issues.Add("mem" + (i + 1) + " tint color");
  if (frame.rectTransform.sizeDelta.x != 14f || frame.rectTransform.sizeDelta.y != 14f) issues.Add("mem" + (i + 1) + " frame size");
  if (!(iconB[0] >= 0.9f && iconB[1] <= 13.1f && iconB[2] >= -13.1f && iconB[3] <= -0.9f)) issues.Add("mem" + (i + 1) + " icon outside frame inner " + rs(iconB));
  if (bubbleB != null && hit(boxB, bubbleB)) issues.Add("mem" + (i + 1) + " overlaps bubble");
  for (var k = 0; k < 3; k++) {
    var sbx = boxes.GetValue(k) as UnityEngine.RectTransform;
    if (sbx == null || !sbx.gameObject.activeSelf) continue;
    if (hit(boxB, lb(sbx, canvasRt))) issues.Add("mem" + (i + 1) + " overlaps scout" + k);
  }
}
sb.Append("\nissues=" + issues.Count);
for (var i = 0; i < issues.Count; i++) sb.Append(" | " + issues[i]);
return sb.ToString();
