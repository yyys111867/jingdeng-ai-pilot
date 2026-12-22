var gc = JingDeng.Game.GameController.Instance;
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var timer = typeof(JingDeng.Game.GameController).GetField("_oilCrackleTimer", f).GetValue(gc);
JingDeng.Game.AudioFx.Play("oil_low", 0.55f);
var t = typeof(JingDeng.Game.AudioFx);
var fx = UnityEngine.Object.FindAnyObjectByType<JingDeng.Game.AudioFx>();
var pool = t.GetField("_pool", f).GetValue(fx) as System.Collections.IList;
var names = new System.Collections.Generic.List<string>();
for (int i = 0; i < pool.Count; i++) { var s = pool[i] as UnityEngine.AudioSource; if (s != null && s.isPlaying && s.clip != null) names.Add(s.clip.name); }
return "oilTimer=" + ((float)timer).ToString("0.00") + " synchPlaying=[" + string.Join(",", names.ToArray()) + "]";