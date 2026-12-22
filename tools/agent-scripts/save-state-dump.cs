// 只读探针：打印当前存档里的改键 / 频率 / 引导开关，以及编辑器是否在播放模式。不改任何东西。
var saved = JingDeng.Game.SaveStore.Load();
var parts = new System.Collections.Generic.List<string>();
if (saved.Keybinds != null) { foreach (var kv in saved.Keybinds) parts.Add(kv.Key + "=" + kv.Value); }
return "isPlaying=" + UnityEngine.Application.isPlaying
  + " freq=" + saved.SpiritFreq + " tutorial=" + saved.TutorialOn
  + " keybinds=[" + string.Join(",", parts.ToArray()) + "]"
  + " trips=" + saved.Trips + " failures=" + saved.Failures;