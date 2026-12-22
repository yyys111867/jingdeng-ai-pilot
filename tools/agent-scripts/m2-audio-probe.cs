var t = typeof(JingDeng.Game.AudioFx);
var fx = UnityEngine.Object.FindAnyObjectByType<JingDeng.Game.AudioFx>();
if (fx == null) return "fx=null";
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var pool = t.GetField("_pool", f).GetValue(fx) as System.Collections.IList;
int playing = 0; var names = new System.Collections.Generic.List<string>();
for (int i = 0; i < pool.Count; i++) { var s = pool[i] as UnityEngine.AudioSource; if (s != null && s.isPlaying) { playing++; if (names.Count < 3) names.Add(s.clip == null ? "?" : s.clip.name); } }
var loops = t.GetField("_loops", f).GetValue(fx) as System.Collections.IDictionary;
var sb = new System.Text.StringBuilder("play=" + playing + "[" + string.Join(",", names.ToArray()) + "]");
if (loops != null) { foreach (System.Collections.DictionaryEntry e in loops) { var s = e.Value as UnityEngine.AudioSource; if (s != null && s.isPlaying) sb.Append(" loop[" + e.Key + "]=" + s.volume.ToString("0.00")); } }
var gc = JingDeng.Game.GameController.Instance;
if (gc != null) sb.Append(" screen=" + gc.Screen + " room=" + (gc.CurrentRoom == null ? "-" : gc.CurrentRoom.LayoutId) + " oil=" + gc.Oil);
return sb.ToString();