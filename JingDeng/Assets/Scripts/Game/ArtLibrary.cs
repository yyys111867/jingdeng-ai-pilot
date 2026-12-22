// 美术资源静态加载器：按 id 从 Resources/Art 取已量化好的像素精灵，带缓存。
// 取不到时返回 null，由调用方（RoomView）退回纯色方块——缺图不能让房间变空。
// 注意：缓存字典挂在惰性创建的单例实例上（_instance ?? (_instance = new ArtLibrary())），
// 不要用 public static Instance { get; } = new ...()，否则静态字段初始化顺序会踩坑。

using System.Collections.Generic;
using UnityEngine;

namespace JingDeng.Game
{
    public sealed class ArtLibrary
    {
        private static ArtLibrary _instance;
        private static ArtLibrary Instance => _instance ?? (_instance = new ArtLibrary());

        private readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();
        private readonly HashSet<string> _missing = new HashSet<string>();
        private Sprite _spirit;

        private ArtLibrary() { }

        // 头像与肩后小灯共用这张点采样图。关闭域重载时，下一次进 Play 也要重建已释放的贴图。
        internal static Sprite SpiritFlame
        {
            get
            {
                if (Instance._spirit == null) Instance._spirit = CreateSpiritFlame();
                return Instance._spirit;
            }
        }

        private static Sprite CreateSpiritFlame()
        {
            var rows = new[]
            {
                ".........o......",
                "........oy......",
                ".......oyy......",
                "......oyyyo.....",
                "...o..oywyyo....",
                "...yooywwyyo....",
                "..oyyywwwwyyo...",
                "..oywwwwwwwyyo..",
                ".oywwwawwwawyyo.",
                ".oywwwawwwawwyo.",
                ".oywppwwwwwppyo.",
                "..oywwwwwwwwyo..",
                "..royywwwwyyor..",
                "...rooyyyyoo....",
                ".....roooor.....",
                "................"
            };
            var pixels = new Color32[16 * 16];
            for (var y = 0; y < rows.Length; y++)
            for (var x = 0; x < rows[y].Length; x++)
            {
                pixels[(15 - y) * 16 + x] = rows[y][x] switch
                {
                    'r' => new Color32(188, 80, 43, 255),
                    'o' => new Color32(244, 136, 54, 255),
                    'y' => new Color32(255, 209, 85, 255),
                    'w' => new Color32(255, 242, 181, 255),
                    'p' => new Color32(251, 157, 93, 255),
                    'a' => new Color32(53, 33, 32, 255),
                    _ => default
                };
            }
            var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false)
            {
                name = "SpiritFlame",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f,
                0, SpriteMeshType.FullRect);
        }

        /// 按 id 取精灵：文件在 Assets/Resources/Art/<id>.png。取不到返回 null。
        public static Sprite Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return Instance.Load(id);
        }

        private Sprite Load(string id)
        {
            Sprite sprite;
            if (_cache.TryGetValue(id, out sprite) && sprite != null) return sprite;
            if (_missing.Contains(id)) return null;

            sprite = Resources.Load<Sprite>("Art/" + id);
            if (sprite == null)
            {
                _missing.Add(id);
                return null;
            }
            _cache[id] = sprite;
            return sprite;
        }
    }
}
