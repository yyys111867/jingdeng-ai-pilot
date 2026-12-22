var asm = typeof(UnityEditor.EditorWindow).Assembly;
var gvType = asm.GetType("UnityEditor.GameView");
var gv = UnityEditor.EditorWindow.GetWindow(gvType);
var bf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance;
var tp = gvType.GetProperty("targetSize", bf);
var before = (UnityEngine.Vector2)tp.GetValue(gv);
try { tp.SetValue(gv, new UnityEngine.Vector2(1280f, 720f)); } catch (System.Exception e) { return "set-targetSize-err=" + e.Message; }
var after = (UnityEngine.Vector2)tp.GetValue(gv);
return "targetSize before=" + before + " after=" + after + " selectedIndex=" + gvType.GetProperty("selectedSizeIndex", bf).GetValue(gv) + " screen=" + UnityEngine.Screen.width + "x" + UnityEngine.Screen.height + " isPlaying=" + UnityEditor.EditorApplication.isPlaying;