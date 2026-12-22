var asm = typeof(UnityEditor.EditorWindow).Assembly;
var st = asm.GetType("UnityEditor.GameViewSizes");
var gvType = asm.GetType("UnityEditor.GameView");
var gv = UnityEditor.EditorWindow.GetWindow(gvType);
var bf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance;
var sizes = st.BaseType.GetProperty("instance", bf).GetValue(null);
if (sizes == null) return "no-sizes-instance";
var group = st.GetProperty("currentGroup", bf).GetValue(sizes);
var gType = group.GetType();
var getCount = gType.GetMethod("GetTotalCount", bf);
var getSize = gType.GetMethod("GetGameViewSize", bf);
var count = (int)getCount.Invoke(group, null);
var idx = -1;
for (var i = 0; i < count; i++) {
  var s = getSize.Invoke(group, new object[] { i });
  var w = (int)s.GetType().GetProperty("width", bf).GetValue(s);
  var h = (int)s.GetType().GetProperty("height", bf).GetValue(s);
  var ty = s.GetType().GetProperty("sizeType", bf).GetValue(s).ToString();
  var txt = (string)s.GetType().GetProperty("displayText", bf).GetValue(s);
  if (w == 1280 && h == 720 && ty == "FixedResolution") { idx = i; break; }
  if (ty == "FixedResolution" && w == 1280) { }
}
if (idx < 0) {
  var sizeType = asm.GetType("UnityEditor.GameViewSize");
  var enumType = asm.GetType("UnityEditor.GameViewSizeType");
  var fixedVal = System.Enum.Parse(enumType, "FixedResolution");
  var ctor = sizeType.GetConstructor(bf, null, new[] { enumType, typeof(int), typeof(int), typeof(string) }, null);
  var ns = ctor.Invoke(new object[] { fixedVal, 1280, 720, "1280x720" });
  var add = gType.GetMethod("AddCustomSize", bf);
  if (add == null) return "no-AddCustomSize count=" + count + " methods=" + string.Join(",", System.Array.ConvertAll(gType.GetMethods(bf), m => m.Name));
  add.Invoke(group, new[] { ns });
  count = (int)getCount.Invoke(group, null);
  idx = count - 1;
}
gvType.GetProperty("selectedSizeIndex", bf).SetValue(gv, idx);
var cb = gvType.GetMethod("SizeSelectionCallback", bf);
try { cb.Invoke(gv, new object[] { idx, null }); } catch (System.Exception e) { }
var cur = gvType.GetProperty("currentGameViewSize", bf).GetValue(gv);
return "picked idx=" + idx + " count=" + count + " cur=" + cur.GetType().GetProperty("width", bf).GetValue(cur) + "x" + cur.GetType().GetProperty("height", bf).GetValue(cur) + " type=" + cur.GetType().GetProperty("sizeType", bf).GetValue(cur) + " screen=" + UnityEngine.Screen.width + "x" + UnityEngine.Screen.height;