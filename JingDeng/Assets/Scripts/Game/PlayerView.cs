// 角色显示：每帧把 GameController.Player 的碰撞盒（X/Y 为左上角，px）换算成世界坐标并移动显示物体，
// 画出 Tuning.PlayerW × Tuning.PlayerH 的方块、按 Facing 翻转，并始终带 1 格自发光轮廓（设计第 10 节）。
// 显示物体是子物体 PlayerVisual（组件与 GameController 挂在同一物体上，不能直接移动自身 transform）。

using JingDeng.Core;
using UnityEngine;

namespace JingDeng.Game
{
    public sealed class PlayerView : MonoBehaviour
    {
        private const int BodyOrder = 40;
        private const int EyeOrder = 41;
        // 角色轮廓柔光：压在角色精灵（40）之下、房间物件（0–30）与光圈遮罩（1000）之间，避免盖糊角色细节。
        private const int GlowOrder = 35;

        private static readonly Color BodyColor = new Color(0.98f, 0.93f, 0.74f, 1f);
        private static readonly Color EyeColor = new Color(0.16f, 0.13f, 0.10f, 1f);
        private static readonly Color GlowColor = new Color(1f, 0.90f, 0.58f, 0.55f);

        // 角色 10 帧精灵（16×24，Resources/Art/player_00..09，行优先）：
        // 0–1 站立呼吸；2–4 行走左/并/右；5–6 爬梯；7–8 起跳/上升；9 下落。缺图时退回方块。
        private const int FrameCount = 10;
        private static readonly int[] WalkSeq = { 2, 3, 4, 3 };
        private GameController _gc;
        private Transform _visual;
        private SpriteRenderer _body;
        private SpriteRenderer _eye;
        private SpriteRenderer _glow;
        private SpriteRenderer _sprite;
        private SpriteRenderer _wisp;
        private SpriteRenderer _wispGlow;
        private Vector3 _spiritPosition;
        private float _drift;
        private float _hitTime;
        private PlayerBody _lastBody;
        private Sprite[] _frames;
        private int _animState = -1;
        private float _animTime;
        private float _stepTimer;
        private float _climbTimer;
        private bool _wasGrounded = true;
        private bool _audioActive;

        private Texture2D _whiteTex;
        private Sprite _whiteSprite;
        private Texture2D _glowTex;
        private Sprite _glowSprite;

        private void Awake()
        {
            _whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _whiteTex.filterMode = FilterMode.Point;
            _whiteTex.wrapMode = TextureWrapMode.Clamp;
            _whiteTex.SetPixel(0, 0, Color.white);
            _whiteTex.Apply();
            _whiteSprite = Sprite.Create(_whiteTex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

            _glowSprite = LightMask.CreateGlowSprite();
            _glowTex = _glowSprite.texture;

            var go = new GameObject("PlayerVisual");
            go.transform.SetParent(transform, false);
            _visual = go.transform;

            // 自发光轮廓：比碰撞盒四周各宽 1 格的径向柔光
            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(_visual, false);
            _glow = glowGo.AddComponent<SpriteRenderer>();
            _glow.sprite = _glowSprite;
            _glow.color = GlowColor;
            _glow.sortingOrder = GlowOrder;
            var gw = (Tuning.PlayerW + Tuning.Tile * 2f) / Tuning.Tile;
            var gh = (Tuning.PlayerH + Tuning.Tile * 2f) / Tuning.Tile;
            glowGo.transform.localScale = new Vector3(gw, gh, 1f);

            _body = NewSprite("Body", BodyColor, BodyOrder, Vector2.zero, new Vector2(Tuning.PlayerW / Tuning.Tile, Tuning.PlayerH / Tuning.Tile));
            // 眼睛偏向右侧，用来表现 Facing 翻转
            _eye = NewSprite("Eye", EyeColor, EyeOrder, new Vector2(0.15f, 0.26f), new Vector2(0.16f, 0.22f));

            // 角色精灵：10 帧都在才启用，否则保持原来的方块 + 眼睛。
            _frames = new Sprite[FrameCount];
            var all = true;
            for (var i = 0; i < FrameCount; i++)
            {
                _frames[i] = ArtLibrary.Get("player_" + i.ToString("00"));
                if (_frames[i] == null) all = false;
            }
            if (all)
            {
                var spriteGo = new GameObject("Sprite");
                spriteGo.transform.SetParent(_visual, false);
                _sprite = spriteGo.AddComponent<SpriteRenderer>();
                _sprite.sprite = _frames[0];
                _sprite.sortingOrder = BodyOrder;
                // 精灵 16×24（PPU 16 → 1×1.5 单位）：底边对齐碰撞盒底边（设计：脚底在碰撞盒底）。
                var spriteH = 24f / Tuning.Tile;
                var boxH = Tuning.PlayerH / Tuning.Tile;
                spriteGo.transform.localPosition = new Vector3(0f, -boxH * 0.5f + spriteH * 0.5f, 0f);
                _body.enabled = false;
                _eye.enabled = false;
            }

            _wisp = NewSprite("SpiritWisp", Color.white, BodyOrder - 1, Vector2.zero, Vector2.one);
            _wisp.sprite = ArtLibrary.SpiritFlame;
            _wispGlow = NewSprite("SpiritGlow", GlowColor, GlowOrder, Vector2.zero, Vector2.one);
            _wispGlow.sprite = _glowSprite;
            _wispGlow.transform.SetParent(_wisp.transform, false);
            _wispGlow.transform.localScale = new Vector3(3f, 3f, 1f);

            _visual.gameObject.SetActive(false);
            TryBind();
        }

        private void OnDestroy()
        {
            Unbind();
            if (_visual != null) Destroy(_visual.gameObject);
            if (_glowSprite != null) Destroy(_glowSprite);
            if (_glowTex != null) Destroy(_glowTex);
            if (_whiteSprite != null) Destroy(_whiteSprite);
            if (_whiteTex != null) Destroy(_whiteTex);
        }

        private SpriteRenderer NewSprite(string name, Color color, int order, Vector2 center, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_visual, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _whiteSprite;
            sr.color = color;
            sr.sortingOrder = order;
            go.transform.localPosition = new Vector3(center.x, center.y, 0f);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            return sr;
        }

        private void TryBind()
        {
            var gc = GameController.Instance;
            if (gc == null || gc == _gc) return;
            Unbind();
            _gc = gc;
            _gc.LogAdded += OnLog;
        }

        private void Unbind()
        {
            if (_gc != null) _gc.LogAdded -= OnLog;
            _gc = null;
        }

        private void Update()
        {
            if (_gc != GameController.Instance) TryBind();
            if (_visual == null) return;
            var on = _gc != null && _gc.Screen == "room" && _gc.Player != null;
            if (_visual.gameObject.activeSelf != on) _visual.gameObject.SetActive(on);
            if (!on) { _audioActive = false; return; }

            var p = _gc.Player;
            var dt = _gc.Paused || _gc.BoxOpen ? 0f : Time.deltaTime;
            if (dt > 0f) UpdateMoveAudio(p, dt);
            _visual.localPosition = RoomView.PlayerCenter(p);

            var facing = p.Facing >= 0 ? 1f : -1f;
            if (!Mathf.Approximately(_visual.localScale.x, facing))
            {
                _visual.localScale = new Vector3(facing, 1f, 1f);
            }

            if (_sprite != null) _sprite.sprite = _frames[PickFrame(p, dt)];
            UpdateSpirit(p, facing, dt);
            UpdateHitFlash(dt);
        }

        private void OnLog(LogEntry entry)
        {
            if (entry.Event == "rock_hit") _hitTime = 0.22f;
        }

        private void UpdateHitFlash(float dt)
        {
            if (_hitTime <= 0f) return;
            _hitTime = Mathf.Max(0f, _hitTime - dt);
            var pulse = _hitTime % 0.11f;
            var tint = pulse > 0.055f ? new Color(1f, 0.32f, 0.24f) : Color.white;
            if (_sprite != null) _sprite.color = tint;
            else _body.color = BodyColor * tint;
            _glow.color = _hitTime > 0f ? new Color(1f, 0.45f, 0.26f, 0.9f) : GlowColor;
        }

        private void UpdateSpirit(PlayerBody player, float facing, float dt)
        {
            _drift += dt;
            var lowOil = _gc.Oil <= 1;
            var scale = lowOil ? 0.46f : 0.64f;
            var alpha = _gc.Veiled ? 0.33f : 1f;
            var target = _visual.position + new Vector3(-0.62f * facing, 0.48f + 0.08f * Mathf.Sin(_drift * 3.6f), 0f);
            var spirit = _wisp.transform;
            if (_lastBody != player)
            {
                _lastBody = player;
                spirit.position = target;
            }
            else
            {
                // 抵消父物体的移动与翻转，使灯灵可以稍晚一步跟上。
                spirit.position = Vector3.Lerp(_spiritPosition, target, 1f - Mathf.Exp(-10f * dt));
            }
            _spiritPosition = spirit.position;
            spirit.localScale = new Vector3(scale, scale, 1f);
            _wisp.color = lowOil ? new Color(1f, 0.61f, 0.33f, alpha) : new Color(1f, 1f, 1f, alpha);
            _wispGlow.color = new Color(1f, lowOil ? 0.36f : 0.72f, 0.19f, alpha * 0.72f);
        }

        // 移动音效：起跳（离地上升沿）、落地、着地行走脚步、爬梯敲击；缺帧或方块回退时同样有声音。
        private void UpdateMoveAudio(PlayerBody p, float dt)
        {
            if (!_audioActive)
            {
                _audioActive = true;
                _wasGrounded = p.OnGround;
                _stepTimer = 0f;
                _climbTimer = 0f;
            }
            if (p.OnLadder)
            {
                _wasGrounded = false;
                _stepTimer = 0f;
                if (Mathf.Abs(p.Vy) > 0.5f)
                {
                    _climbTimer -= dt;
                    if (_climbTimer <= 0f)
                    {
                        AudioFx.Play("ladder", 0.45f, 0.94f + 0.12f * Mathf.PingPong(Time.time * 3.1f, 1f));
                        _climbTimer = 0.26f;
                    }
                }
                else _climbTimer = 0f;
                return;
            }
            _climbTimer = 0f;
            if (!p.OnGround)
            {
                if (_wasGrounded && p.Vy < -1f) AudioFx.Play("jump", 0.5f, 1f);
                _wasGrounded = false;
                _stepTimer = 0f;
                return;
            }
            if (!_wasGrounded)
            {
                AudioFx.Play("land", 0.5f, 1f);
                _wasGrounded = true;
            }
            if (Mathf.Abs(p.Vx) > 1f)
            {
                _stepTimer -= dt;
                if (_stepTimer <= 0f)
                {
                    AudioFx.Play("step", 0.38f, 0.92f + 0.16f * Mathf.PingPong(Time.time * 4.3f, 1f));
                    _stepTimer = 0.28f;
                }
            }
            else _stepTimer = 0f;
        }

        // 动画状态机（设计 18.x / 美术顾问映射）：
        // 爬梯 [5,6] 仅移动时播（5fps），静止停在 5；空中上升 [7,8]（起跳 0.12s 后保持 8）；
        // 下落 [9]；地面移动 [2,3,4,3]（9fps）；站立呼吸 [0,1]（2.5fps）。
        private int PickFrame(PlayerBody p, float dt)
        {
            if (p.OnLadder)
            {
                var moving = Mathf.Abs(p.Vy) > 0.5f;
                if (_animState != 2) { _animState = 2; _animTime = 0f; }
                if (moving) _animTime += dt;
                return 5 + ((int)(_animTime * 5f) % 2);
            }
            if (!p.OnGround)
            {
                if (p.Vy < -0.5f)
                {
                    if (_animState != 3) { _animState = 3; _animTime = 0f; }
                    _animTime += dt;
                    return _animTime < 0.12f ? 7 : 8;
                }
                _animState = 4;
                return 9;
            }
            if (Mathf.Abs(p.Vx) > 1f)
            {
                if (_animState != 1) { _animState = 1; _animTime = 0f; }
                _animTime += dt;
                return WalkSeq[(int)(_animTime * 9f) % WalkSeq.Length];
            }
            if (_animState != 0) { _animState = 0; _animTime = 0f; }
            _animTime += dt;
            return ((int)(_animTime * 2.5f)) % 2;
        }
    }
}
