// 光圈始终以玩家为中心，镜头前瞻、触边或震动都不会移动光源。

using JingDeng.Core;
using UnityEngine;

namespace JingDeng.Game
{
    public sealed class LightMask : MonoBehaviour
    {
        public const int Order = 1000;

        private const float InnerScale = 0.82f;
        private const float OuterScale = 1.15f;
        private const float MaskHalfSize = 1.2f;
        private const float RadiusLerpSpeed = 24f;

        private GameObject _maskGo;
        private Sprite _maskSprite;
        private Sprite _edgeSprite;
        private RoomInstance _room;
        private float _shownRadius;
        private float _flameTime;

        private void Awake()
        {
            _maskSprite = CreateRadialSprite(160, true);
            _maskGo = new GameObject("LightMaskOverlay");
            _maskGo.transform.SetParent(transform, false);
            var mask = _maskGo.AddComponent<SpriteRenderer>();
            mask.sprite = _maskSprite;
            mask.sortingOrder = Order;

            // 复用遮罩角落的纯黑像素。四边随光圈缩放，略微搭接在不透明边缘内。
            _edgeSprite = Sprite.Create(_maskSprite.texture, new Rect(0, 0, 1, 1),
                new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);
            const float depth = 24f;
            const float offset = depth * 0.5f + 0.49f;
            var horizontal = new Vector2(1f + depth * 2f, depth);
            var vertical = new Vector2(depth, 1f);
            AddEdge(Vector2.left * offset, vertical);
            AddEdge(Vector2.right * offset, vertical);
            AddEdge(Vector2.up * offset, horizontal);
            AddEdge(Vector2.down * offset, horizontal);
            _maskGo.SetActive(false);
        }

        private void AddEdge(Vector2 position, Vector2 size)
        {
            var edge = new GameObject("Shade");
            edge.transform.SetParent(_maskGo.transform, false);
            edge.transform.localPosition = position;
            edge.transform.localScale = new Vector3(size.x, size.y, 1f);
            var renderer = edge.AddComponent<SpriteRenderer>();
            renderer.sprite = _edgeSprite;
            renderer.sortingOrder = Order;
        }

        private void OnDestroy()
        {
            if (_maskGo != null) Destroy(_maskGo);
            if (_edgeSprite != null) Destroy(_edgeSprite);
            if (_maskSprite != null)
            {
                Destroy(_maskSprite.texture);
                Destroy(_maskSprite);
            }
        }

        // 生成 1×1 单位的白色柔光，调用方负责销毁精灵与纹理。
        internal static Sprite CreateGlowSprite() => CreateRadialSprite(64, false);

        private static Sprite CreateRadialSprite(int size, bool shadow)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                var dy = (y + 0.5f) * 2f / size - 1f;
                for (var x = 0; x < size; x++)
                {
                    var dx = (x + 0.5f) * 2f / size - 1f;
                    var distance = Mathf.Sqrt(dx * dx + dy * dy);
                    var light = Mathf.Max(0f, 1f - distance);
                    var alpha = shadow
                        ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(InnerScale, OuterScale, distance * MaskHalfSize))
                        : light * light;
                    var color = shadow ? Color.black : Color.white;
                    color.a = alpha;
                    pixels[y * size + x] = color;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                size, 0, SpriteMeshType.FullRect);
        }

        private void LateUpdate()
        {
            var gc = GameController.Instance;
            var room = gc != null && gc.Screen == "room" && gc.Player != null ? gc.CurrentRoom : null;
            if (_maskGo.activeSelf != (room != null)) _maskGo.SetActive(room != null);
            if (room == null)
            {
                _room = null;
                return;
            }

            var target = Mathf.Max(0.5f, gc.LightRadius);
            if (_room != room)
            {
                _room = room;
                _shownRadius = target;
                _flameTime = 0f;
            }
            var dt = gc.Paused || gc.BoxOpen ? 0f : Time.deltaTime;
            _shownRadius = Mathf.MoveTowards(_shownRadius, target, RadiusLerpSpeed * dt);
            var low = gc.Oil == 1;
            _flameTime += dt * (low ? 1.2f : 1f);
            var phase = _flameTime * (2f * Mathf.PI);
            var pulse = 0.7f * Mathf.Sin(phase * 2.3f) + 0.3f * Mathf.Sin(phase * 5.7f);
            var radius = _shownRadius + pulse * (low ? 0.18f : 0.12f);
            var diameter = 2f * MaskHalfSize * radius;
            _maskGo.transform.localScale = new Vector3(diameter, diameter, 1f);
            _maskGo.transform.localPosition = RoomView.PlayerCenter(gc.Player);
        }
    }
}
