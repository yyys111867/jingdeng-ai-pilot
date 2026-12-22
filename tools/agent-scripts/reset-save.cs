// 只读/清理：清掉验证过程中产生的失败计数与音频 PlayerPrefs 键，把存档恢复到 trips=0 / failures=0、音量默认档 3 的干净状态。
UnityEngine.PlayerPrefs.DeleteKey(JingDeng.Core.Tuning.SaveKey);
UnityEngine.PlayerPrefs.DeleteKey(JingDeng.Core.Tuning.SaveKey + ".audio_level");
UnityEngine.PlayerPrefs.Save();
var s = JingDeng.Game.SaveStore.Load();
return "cleared trips=" + s.Trips + " failures=" + s.Failures
  + " audioPrefHasKey=" + UnityEngine.PlayerPrefs.HasKey(JingDeng.Core.Tuning.SaveKey + ".audio_level");
