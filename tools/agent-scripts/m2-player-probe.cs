var gc = JingDeng.Game.GameController.Instance;
var pv = UnityEngine.Object.FindObjectOfType<JingDeng.Game.PlayerView>();
if (gc == null || pv == null || gc.Player == null) return "no-player";
var p = gc.Player;
var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
var state = typeof(JingDeng.Game.PlayerView).GetField("_animState", f).GetValue(pv);
var sr = typeof(JingDeng.Game.PlayerView).GetField("_sprite", f).GetValue(pv) as UnityEngine.SpriteRenderer;
return "state=" + state + " frame=" + (sr == null || sr.sprite == null ? "null" : sr.sprite.name) + " onGround=" + p.OnGround + " onLadder=" + p.OnLadder + " vx=" + p.Vx.ToString("0.0") + " vy=" + p.Vy.ToString("0.0") + " facing=" + p.Facing + " grid=" + JingDeng.Core.Physics.PlayerGrid(p).Tx + "," + JingDeng.Core.Physics.PlayerGrid(p).Ty;