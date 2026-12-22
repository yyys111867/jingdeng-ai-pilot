var asm = typeof(UnityEditor.EditorWindow).Assembly;
var gvType = asm.GetType("UnityEditor.GameView");
var gv = UnityEditor.EditorWindow.GetWindow(gvType);
var bf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance;
gvType.GetProperty("selectedSizeIndex", bf).SetValue(gv, 0);
try { gvType.GetMethod("SizeSelectionCallback", bf).Invoke(gv, new object[] { 0, null }); } catch (System.Exception) { }
var cur = gvType.GetProperty("currentGameViewSize", bf).GetValue(gv);
return "restored idx=0 cur=" + cur.GetType().GetProperty("width", bf).GetValue(cur) + "x" + cur.GetType().GetProperty("height", bf).GetValue(cur) + " text=" + cur.GetType().GetProperty("displayText", bf).GetValue(cur);