var sb = new System.Text.StringBuilder();
var t = typeof(JingDeng.Game.UiFactory);
var ff = t.GetField("_font", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
var fv = ff.GetValue(null) as UnityEngine.Object;
var fa = ff.GetValue(null) as TMPro.TMP_FontAsset;
sb.Append("uiFont=" + (fv == null ? "NULL" : fa.name + "/" + fa.atlasPopulationMode));
sb.Append(" defaultFont=" + (TMPro.TMP_Settings.defaultFontAsset == null ? "NULL" : TMPro.TMP_Settings.defaultFontAsset.name));
var texts = UnityEngine.Object.FindObjectsOfType<TMPro.TextMeshProUGUI>(true);
int nulls = 0; var nullNames = new System.Collections.Generic.List<string>();
for (int i = 0; i < texts.Length; i++) { if (texts[i].font == null) { nulls++; if (nullNames.Count < 8) nullNames.Add(texts[i].name); } }
sb.Append(" tmpTotal=" + texts.Length + " fontNull=" + nulls + " nullSample=[" + string.Join(",", nullNames.ToArray()) + "]");
var active = UnityEngine.Object.FindObjectsOfType<TMPro.TextMeshProUGUI>(false);
for (int i = 0; i < active.Length && i < 5; i++) {
  var x = active[i];
  sb.Append(" | '" + x.text + "' font=" + (x.font == null ? "NULL" : x.font.name) + " verts=" + (x.mesh == null ? -1 : x.mesh.vertexCount));
}
return sb.ToString();