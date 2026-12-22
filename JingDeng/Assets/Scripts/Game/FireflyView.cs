using System.Collections.Generic;
using JingDeng.Core;
using UnityEngine;

namespace JingDeng.Game
{
    // 房间共用一套萤火和粒子。位置、收集进度和动画时钟均取自当前房间。
    internal sealed class FireflyView
    {
        private const int TrailDots = 7;
        private const int NearOrder = 15;
        private const int FarOrder = LightMask.Order + 3;
        private const float Pixel = 1f / Tuning.Tile;
        private static readonly Color Aqua = new Color(0.18f, 1f, 0.86f);
        private static readonly Color Mint = new Color(0.77f, 1f, 0.92f);

        private readonly Transform _root;
        private readonly Sprite[] _frames;
        private readonly SpriteRenderer[] _flies = new SpriteRenderer[3];
        private readonly SpriteRenderer[] _glows = new SpriteRenderer[3];
        private readonly SpriteRenderer[] _trail = new SpriteRenderer[TrailDots * 2];
        private readonly SpriteRenderer[] _charge = new SpriteRenderer[2];
        private readonly Burst _collect;
        private readonly Burst _jump;
        private IReadOnlyList<GridPos> _route;
        private int _collected;
        private int _jumpsUsed;

        internal FireflyView(Transform parent, Sprite pixel, Sprite glow)
        {
            _root = new GameObject("Fireflies").transform;
            _root.SetParent(parent, false);
            _frames = CreateFrames();
            for (var i = 0; i < _flies.Length; i++)
            {
                _flies[i] = AddSprite("Firefly", _root, _frames[0], 1f);
                _glows[i] = AddSprite("Halo", _flies[i].transform, glow, 1f);
            }
            for (var i = 0; i < _trail.Length; i++)
                _trail[i] = AddSprite("Trail", _root, pixel, Pixel);
            for (var i = 0; i < _charge.Length; i++)
                _charge[i] = AddSprite("Charge", _root, pixel, Pixel);
            _collect = new Burst(_root, pixel, false);
            _jump = new Burst(_root, pixel, true);
            _root.gameObject.SetActive(false);
        }

        internal void ReleaseSprites()
        {
            if (_frames[0] != null) Object.Destroy(_frames[0].texture);
            foreach (var frame in _frames) Object.Destroy(frame);
        }

        internal void Enter(RoomInstance room, PlayerBody player)
        {
            _route = Fireflies.Route(room);
            _collected = room.SparkCount;
            _jumpsUsed = player?.SparkJumpsUsed ?? 0;
            _collect.Hide();
            _jump.Hide();
            _root.gameObject.SetActive(_route.Count > 0);
        }

        internal void Draw(RoomInstance room, PlayerBody player)
        {
            if (_route == null || _route.Count == 0 || player == null) return;
            var t = room.Elapsed;
            var center = RoomView.PlayerCenter(player);
            var feet = center + Vector2.down * (player.H * 0.5f / Tuning.Tile);
            if (room.SparkCount > _collected)
                _collect.Start(Position(room.SparkCount - 1), t);
            if (player.SparkJumpsUsed > _jumpsUsed)
                _jump.Start(feet, t);
            _collected = room.SparkCount;
            _jumpsUsed = player.SparkJumpsUsed;
            _collect.Draw(t);
            _jump.Draw(t);

            for (var i = 0; i < _charge.Length; i++)
            {
                var spark = _charge[i];
                spark.enabled = player.SparkJump;
                if (!spark.enabled) continue;
                var side = i == 0 ? -1f : 1f;
                var wave = Mathf.Sin(t * 6f + i * Mathf.PI);
                spark.transform.localPosition = feet + new Vector2(side * (0.43f + 0.06f * wave), 0.13f + 0.08f * wave);
                spark.color = Color.Lerp(Aqua, Mint, 0.5f + 0.5f * wave);
            }

            for (var i = 0; i < _flies.Length; i++)
            {
                var fly = _flies[i];
                var visible = i >= _collected && i < _route.Count;
                if (fly.gameObject.activeSelf != visible) fly.gameObject.SetActive(visible);
                if (!visible) continue;
                var current = i == _collected;
                var phase = t * 4f + i * 2.1f;
                var urgency = current && _collected > 0 ? Mathf.Clamp01(1f - room.SparkTime) : 0f;
                var pulse = 0.5f + 0.5f * Mathf.Sin(phase + 9f * urgency);
                var position = Position(i) + new Vector2(0.08f * Mathf.Cos(phase * 0.6f), 0.12f * Mathf.Sin(phase));
                fly.transform.localPosition = position;
                // 近处交给场景排序，避免遮挡玩家、落石和灯灵。远处只透出萤火自身。
                var order = (position - center).sqrMagnitude < 2.25f ? NearOrder : FarOrder;
                fly.sortingOrder = order + 1;
                fly.sprite = _frames[(int)(t * 11f + i) % 2];
                fly.color = current ? Color.white : new Color(0.55f, 0.88f, 1f, 0.52f + pulse * 0.13f);
                var halo = _glows[i];
                halo.sortingOrder = order;
                halo.transform.localScale = Vector3.one * (current ? 2.1f + pulse * 0.65f : 1.6f);
                var tint = Aqua;
                tint.a = current ? 0.38f + pulse * 0.28f : 0.22f;
                halo.color = tint;
            }

            DrawTrail(room, center);
        }

        private Vector2 Position(int index)
        {
            var cell = _route[index];
            return new Vector2(cell.Tx + 0.5f, -cell.Ty - 0.5f);
        }

        private void DrawTrail(RoomInstance room, Vector2 player)
        {
            for (var i = 0; i < _trail.Length; i++)
            {
                var dot = _trail[i];
                var end = i / TrailDots + 1;
                dot.enabled = end >= _collected && end < _route.Count;
                if (!dot.enabled) continue;

                var u = (i % TrailDots + 1f) / (TrailDots + 1f);
                var point = Vector2.Lerp(Position(end - 1), Position(end), u);
                point.y += 0.9f * Mathf.Sin(u * Mathf.PI);
                var tile = room.Tiles[(int)-point.y][(int)point.x];
                if (tile == '#' || tile == '=' || tile == 'H' || tile == 'o' || tile == 'D' || tile == 'T')
                {
                    dot.enabled = false;
                    continue;
                }
                dot.transform.localPosition = point;
                dot.sortingOrder = (point - player).sqrMagnitude < 2.25f ? NearOrder - 1 : FarOrder - 1;
                var wave = Mathf.Repeat(room.Elapsed * 0.95f - u, 1f);
                var color = Aqua;
                color.a = (0.22f + 0.6f * Mathf.Max(0f, 1f - wave * 3f)) * (end == _collected ? 1f : 0.6f);
                dot.color = color;
            }
        }

        private static SpriteRenderer AddSprite(string name, Transform parent, Sprite sprite, float size)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.transform.localScale = Vector3.one * size;
            renderer.sprite = sprite;
            renderer.sortingOrder = 37;
            return renderer;
        }

        private static Sprite[] CreateFrames()
        {
            // 双翼扇动，两帧共用一张点采样图，腹尾的白芯保持在碰撞点附近。
            var rows = new[]
            {
                ".ww.....ww." + "...........",
                ".wma...amw." + "...........",
                "..mmd.ddm.." + "....d.d....",
                "...addda..." + "wwmadddamww",
                "...dmmmd..." + ".maammmaam.",
                "...dmwmd..." + "...dmwmd...",
                "....awa...." + "....awa....",
                ".....a....." + ".....a....."
            };
            const int width = 11;
            var texture = new Texture2D(width * 2, rows.Length, TextureFormat.RGBA32, false)
            {
                name = "FireflyWings",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            for (var y = 0; y < rows.Length; y++)
            for (var x = 0; x < rows[y].Length; x++)
            {
                var color = rows[y][x] switch
                {
                    'w' => Color.white,
                    'm' => Mint,
                    'a' => Aqua,
                    'd' => new Color(0.02f, 0.38f, 0.39f),
                    _ => Color.clear
                };
                texture.SetPixel(x, rows.Length - 1 - y, color);
            }
            texture.Apply(false, true);
            var frames = new Sprite[2];
            for (var i = 0; i < frames.Length; i++)
                frames[i] = Sprite.Create(texture, new Rect(i * width, 0, width, rows.Length),
                    new Vector2(0.5f, 0.5f), Tuning.Tile, 0, SpriteMeshType.FullRect);
            return frames;
        }

        private sealed class Burst
        {
            private readonly SpriteRenderer[] _parts = new SpriteRenderer[10];
            private readonly bool _downward;
            private Vector2 _origin;
            private float _start;
            private bool _active;

            internal Burst(Transform parent, Sprite pixel, bool downward)
            {
                _downward = downward;
                for (var i = 0; i < _parts.Length; i++)
                    _parts[i] = AddSprite(downward ? "AirJump" : "Caught", parent, pixel, Pixel);
            }

            internal void Start(Vector2 origin, float time)
            {
                _origin = origin;
                _start = time;
                _active = true;
            }

            internal void Hide()
            {
                foreach (var part in _parts) part.enabled = false;
                _active = false;
            }

            internal void Draw(float time)
            {
                if (!_active) return;
                var age = (time - _start) / 0.4f;
                if (age >= 1f)
                {
                    Hide();
                    return;
                }
                for (var i = 0; i < _parts.Length; i++)
                {
                    var part = _parts[i];
                    var angle = _downward ? Mathf.Lerp(-1.32f, 1.32f, (float)i / (_parts.Length - 1))
                        : i * 2f * Mathf.PI / _parts.Length;
                    var travel = 0.16f + age * (2f - age) * (0.65f + i % 3 * 0.18f);
                    var direction = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
                    if (_downward) direction.x *= 1.25f;
                    part.enabled = true;
                    part.transform.localPosition = _origin + direction * travel;
                    part.transform.localScale = Vector3.one * (Pixel * (1.8f - age));
                    var tint = i % 2 == 0 ? Aqua : Mint;
                    tint.a = 1f - age;
                    part.color = tint;
                }
            }
        }
    }
}
