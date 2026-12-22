// 同步验证音量档位对 AudioSource.volume 的实际影响（短音效在同一个 eval 内读）。
var gc = JingDeng.Game.GameController.Instance;
var fx = JingDeng.Game.AudioFx.Ensure();
var t = typeof(JingDeng.Game.AudioFx);
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var bgm = t.GetField("_bgm", f).GetValue(fx) as UnityEngine.AudioSource;
var pool = t.GetField("_pool", f).GetValue(fx) as System.Collections.IList;
var loops = t.GetField("_loops", f).GetValue(fx) as System.Collections.IDictionary;
var old = JingDeng.Game.AudioFx.Level;
var sb = new System.Text.StringBuilder("old=" + old + " bgmClip=" + (bgm == null || bgm.clip == null ? "null" : bgm.clip.name));
JingDeng.Game.AudioFx.SetLoop("water", true, 0.5f);
for (var lv = 0; lv <= 3; lv++) {
  JingDeng.Game.AudioFx.SetLevel(lv);
  JingDeng.Game.AudioFx.Play("ui_confirm", 0.4f);
  var nxt = (int)t.GetField("_next", f).GetValue(fx);
  var idx = (nxt - 1 + pool.Count) % pool.Count;
  var src = pool[idx] as UnityEngine.AudioSource;
  var vol = src == null ? -1f : src.volume;
  var playing = src != null && src.isPlaying;
  var loopVol = -1f; var loopPlaying = false;
  if (loops != null && loops.Contains("water")) {
    var ls = loops["water"] as UnityEngine.AudioSource;
    if (ls != null) { loopVol = ls.volume; loopPlaying = ls.isPlaying; }
  }
  sb.Append(" | lv=" + lv + " factor=" + JingDeng.Game.AudioFx.FactorFor(lv).ToString("0.00") + " ui_confirm=" + vol.ToString("0.000") + "/playing=" + playing + " bgm=" + (bgm == null ? -1f : bgm.volume).ToString("0.000") + "/playing=" + (bgm != null && bgm.isPlaying) + " water=" + loopVol.ToString("0.000") + "/playing=" + loopPlaying);
}
JingDeng.Game.AudioFx.SetLoop("water", false, 0.5f);
JingDeng.Game.AudioFx.SetLevel(old);
sb.Append(" restored=" + JingDeng.Game.AudioFx.Level + " bgm=" + (bgm == null ? -1f : bgm.volume).ToString("0.000"));
return sb.ToString();