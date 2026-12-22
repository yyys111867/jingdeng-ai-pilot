var gc = JingDeng.Game.GameController.Instance;
if (gc == null || gc.Trip == null) return "no-trip";
var t = typeof(JingDeng.Game.AudioFx);
var fx = UnityEngine.Object.FindAnyObjectByType<JingDeng.Game.AudioFx>();
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var pool = t.GetField("_pool", f).GetValue(fx) as System.Collections.IList;
System.Func<string> playing = delegate {
  var names = new System.Collections.Generic.List<string>();
  for (int i = 0; i < pool.Count; i++) { var s = pool[i] as UnityEngine.AudioSource; if (s != null && s.isPlaying && s.clip != null) names.Add(s.clip.name); }
  return "[" + string.Join(",", names.ToArray()) + "]";
};
var sb = new System.Text.StringBuilder();
if (gc.BoxOpen) gc.ToggleBox();
gc.ToggleBox();
sb.Append("afterOpen=" + playing());
gc.ToggleBox();
sb.Append(" afterClose=" + playing());
var room = gc.CurrentRoom;
if (room != null && room.Pickups != null) {
  for (var i = 0; i < room.Pickups.Count; i++) {
    if (room.Pickups[i].Item != null && !room.Pickups[i].Taken && !room.Pickups[i].Hidden) { gc.PickUp(i); sb.Append(" afterPick=" + playing()); break; }
  }
}
gc.TakeWick();
sb.Append(" afterWick=" + playing());
return sb.ToString();