// 房间渲染：把 GameController.CurrentRoom 画成场景（瓦片、出口门、物品、灯芯、掉落物、落石、水位），
// 并自己创建一台正交相机跟随玩家。只读 GameController 的公共状态并订阅它的事件。
// 坐标约定：1 格 = 1 个 Unity 单位，世界坐标 = (tx, -ty)；像素坐标除以 Tuning.Tile。
// 美术走 ArtLibrary（Resources/Art 下 PPU=16 的像素精灵，scale = 1 居中在格心）；
// 任何精灵取不到时退回原来的纯色方块，保证缺图不会让房间变空。

using System.Collections.Generic;
using JingDeng.Core;
using UnityEngine;

namespace JingDeng.Game
{
    public sealed class RoomView : MonoBehaviour
    {
        // —— 占位配色（纯色方块） ——
        private static readonly Color BackgroundColor = new Color(0.035f, 0.04f, 0.055f, 1f);
        private static readonly Color WallColor = new Color(0.24f, 0.25f, 0.32f, 1f);
        private static readonly Color PlatformColor = new Color(0.62f, 0.46f, 0.26f, 1f);
        private static readonly Color LadderColor = new Color(0.78f, 0.62f, 0.32f, 1f);
        private static readonly Color DoorColor = new Color(0.98f, 0.76f, 0.34f, 1f);
        private static readonly Color PickupColor = new Color(0.96f, 0.84f, 0.42f, 1f);
        private static readonly Color WickColor = new Color(1f, 0.97f, 0.68f, 1f);
        private static readonly Color DropColor = new Color(0.86f, 0.52f, 0.80f, 1f);
        private static readonly Color FallingRockColor = new Color(0.52f, 0.47f, 0.44f, 1f);
        private static readonly Color DustColor = new Color(0.87f, 0.84f, 0.78f, 1f);
        private static readonly Color WaterColor = new Color(0.08f, 0.23f, 0.27f, 0.42f); // 与 Art/water 主体 #143A44 同色相的深青色（半透明水体）
        private static readonly Color[] BackgroundTints =
        {
            new Color(0.26f, 0.30f, 0.36f),
            new Color(0.18f, 0.30f, 0.34f),
            new Color(0.32f, 0.22f, 0.22f)
        };
        private static readonly Color[] WallTints =
        {
            Color.white,
            new Color(0.85f, 0.95f, 1f),
            new Color(1f, 0.88f, 0.84f)
        };

        // 绘制层级：瓦片 < 结构 < 出口门 < 物品 < 水 < 落石/灰尘 < 角色(40) < 光圈遮罩(1000)
        private const int OrderWall = 0;
        private const int OrderStructure = 1;
        private const int OrderDoor = 2;
        private const int OrderItem = 5;
        private const int OrderWater = 20;
        private const int OrderWaterSurface = OrderWater + 1; // 水面条压在水体上方、落石(30)下方
        private const int OrderRock = 30;
        private const float ShakeDuration = 0.18f;

        private GameController _gc;
        private Camera _cam;
        private bool _ownsCamera;
        private Vector2 _cameraCenter;
        private float _shakeRemaining;

        private Texture2D _whiteTex;
        private Sprite _whiteSprite;
        private Sprite _glowSprite;
        private SpriteRenderer _doorGlow;
        private SpriteRenderer _doorBeacon;
        private SpriteRenderer _wickGlow;
        private SpriteRenderer _wickBeacon;
        private readonly SpriteRenderer[] _motes = new SpriteRenderer[16];
        private FireflyView _fireflies;

        private Transform _root;
        private Transform _tileRoot;
        private Transform _itemRoot;
        private Transform _rockRoot;
        private Transform _waterRoot;

        private SpriteRenderer _waterSr;
        private GameObject _waterGo;
        private readonly List<SpriteRenderer> _rockSprites = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _waterSurface = new List<SpriteRenderer>(); // 水面那一行 water 精灵（每列一个）

        private void Awake()
        {
            _whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _whiteTex.filterMode = FilterMode.Point;
            _whiteTex.wrapMode = TextureWrapMode.Clamp;
            _whiteTex.SetPixel(0, 0, Color.white);
            _whiteTex.Apply();
            _whiteSprite = Sprite.Create(_whiteTex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            _glowSprite = LightMask.CreateGlowSprite();

            BuildContainers();
            EnsureCamera();
            TryBind();
        }

        private void OnDestroy()
        {
            Unbind();
            _fireflies?.ReleaseSprites();
            if (_ownsCamera && _cam != null) Destroy(_cam.gameObject);
            if (_root != null) Destroy(_root.gameObject);
            if (_glowSprite != null)
            {
                Destroy(_glowSprite.texture);
                Destroy(_glowSprite);
            }
            if (_whiteSprite != null) Destroy(_whiteSprite);
            if (_whiteTex != null) Destroy(_whiteTex);
        }

        // —— 场景容器 ——

        private void BuildContainers()
        {
            var rootGo = new GameObject("RoomWorld");
            rootGo.transform.SetParent(transform, false);
            _root = rootGo.transform;
            _fireflies = new FireflyView(_root, _whiteSprite, _glowSprite);
            _tileRoot = NewChild("Tiles", _root);
            _itemRoot = NewChild("Items", _root);
            _rockRoot = NewChild("Rocks", _root);
            _waterRoot = NewChild("WaterSurface", _root);
            _waterSr = NewSprite("Water", _root, WaterColor, OrderWater, Vector2.zero, Vector2.one);
            _waterGo = _waterSr.gameObject;
            _waterGo.SetActive(false);
            var dustRoot = NewChild("Motes", _root);
            for (var i = 0; i < _motes.Length; i++)
            {
                _motes[i] = NewSprite("Mote", dustRoot, Color.clear, OrderItem - 1,
                    Vector2.zero, Vector2.one / Tuning.Tile);
            }
            _root.gameObject.SetActive(false);
        }

        private static Transform NewChild(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// 用 1×1 白色贴图生成一个纯色方块精灵：size 以格（Unity 单位）为单位。
        private SpriteRenderer NewSprite(string name, Transform parent, Color color, int order, Vector2 center, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _whiteSprite;
            sr.color = color;
            sr.sortingOrder = order;
            go.transform.localPosition = new Vector3(center.x, center.y, 0f);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            return sr;
        }

        /// 优先用艺术精灵（scale = 1，居中在 center）；取不到精灵时退回纯色方块（沿用旧尺寸 fallbackSize）。
        private SpriteRenderer NewVisual(string name, Transform parent, string artId, Color fallbackColor, int order, Vector2 center, Vector2 fallbackSize)
        {
            var sprite = ArtLibrary.Get(artId);
            if (sprite == null)
            {
                return NewSprite(name, parent, fallbackColor, order, center, fallbackSize);
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = Color.white;
            sr.sortingOrder = order;
            go.transform.localPosition = new Vector3(center.x, center.y, 0f);
            go.transform.localScale = Vector3.one;
            return sr;
        }

        private static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (var i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        private static Vector2 CellCenter(int tx, int ty)
        {
            return new Vector2(tx + 0.5f, -(ty + 0.5f));
        }

        // —— 相机 ——

        private void EnsureCamera()
        {
            if (_cam != null) return;
            _cam = Camera.main;
            if (_cam == null)
            {
                var go = new GameObject("WorldCamera");
                go.transform.SetParent(transform, false);
                _cam = go.AddComponent<Camera>();
                go.tag = "MainCamera";
                _ownsCamera = true;
            }
            _cam.orthographic = true;
            _cam.orthographicSize = 5.5f;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = BackgroundColor;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 100f;
        }

        internal static Vector2 PlayerCenter(PlayerBody p)
        {
            var w = p.W > 0f ? p.W : Tuning.PlayerW;
            var h = p.H > 0f ? p.H : Tuning.PlayerH;
            return new Vector2(p.X + w * 0.5f, -(p.Y + h * 0.5f)) / Tuning.Tile;
        }

        private Vector2 ClampToRoom(Vector2 target, RoomInstance room)
        {
            var halfHeight = Mathf.Min(_cam.orthographicSize, room.H * 0.5f);
            var halfWidth = Mathf.Min(_cam.orthographicSize * _cam.aspect, room.W * 0.5f);
            return new Vector2(
                Mathf.Clamp(target.x, halfWidth, room.W - halfWidth),
                Mathf.Clamp(target.y, halfHeight - room.H, -halfHeight));
        }

        private void UpdateCamera(RoomInstance room, bool snap)
        {
            if (_cam == null) return;
            if (!snap && (_gc.Paused || _gc.BoxOpen)) return;
            var player = _gc.Player;
            var target = player == null ? new Vector2(room.W * 0.5f, -room.H * 0.5f)
                : PlayerCenter(player) + new Vector2(player.Facing * 1.1f, 0.25f);
            target = ClampToRoom(target, room);
            var dt = Time.deltaTime;
            _cameraCenter = snap ? target : Vector2.Lerp(_cameraCenter, target, 1f - Mathf.Exp(-9f * dt));

            // 震动只作用于当前帧，不能作为下一帧插值的起点。
            var offset = Vector2.zero;
            if (_shakeRemaining > 0f)
            {
                var phase = (ShakeDuration - _shakeRemaining) * 105f;
                offset = new Vector2(Mathf.Cos(phase), Mathf.Sin(phase * 1.3f)) *
                    (0.18f * _shakeRemaining / ShakeDuration);
                _shakeRemaining = Mathf.Max(0f, _shakeRemaining - dt);
            }
            if (room.Water != null && room.Awake)
            {
                offset.y += Mathf.Sin(room.Elapsed * 4.5f) * 0.03f;
            }
            var position = ClampToRoom(_cameraCenter + offset, room);
            _cam.transform.position = new Vector3(position.x, position.y, -10f);
        }

        // —— 事件绑定 ——

        private void TryBind()
        {
            var gc = GameController.Instance;
            if (gc == null || gc == _gc) return;
            Unbind();
            _gc = gc;
            _gc.RoomChanged += OnRoomChanged;
            _gc.StateChanged += OnStateChanged;
            _gc.ScreenChanged += OnScreenChanged;
            _gc.LogAdded += OnLogAdded;
            OnScreenChanged();
            if (_gc.Screen == "room" && _gc.CurrentRoom != null) OnRoomChanged();
        }

        private void Unbind()
        {
            if (_gc == null) return;
            _gc.RoomChanged -= OnRoomChanged;
            _gc.StateChanged -= OnStateChanged;
            _gc.ScreenChanged -= OnScreenChanged;
            _gc.LogAdded -= OnLogAdded;
            _gc = null;
        }

        private void OnLogAdded(LogEntry entry)
        {
            if (entry.Event == "rock_hit" && _gc.Screen == "room") _shakeRemaining = ShakeDuration;
        }

        private void OnRoomChanged()
        {
            if (_gc == null) return;
            var room = _gc.CurrentRoom;
            if (room == null) return;
            BuildTiles(room);
            _fireflies.Enter(room, _gc.Player);
            BuildItems();
            ClearRocks();
            ClearWaterSurface();
            if (_root != null) _root.gameObject.SetActive(true);
            _shakeRemaining = 0f;
            UpdateCamera(room, true);
        }

        private void OnStateChanged()
        {
            // 物品被捡走 / 掉落物变化 / 灯油变化导致暗处物品可见性变化：只重建物品部分
            if (_gc == null || _gc.Screen != "room" || _gc.CurrentRoom == null) return;
            BuildItems();
        }

        private void OnScreenChanged()
        {
            var show = _gc != null && _gc.Screen == "room" && _gc.CurrentRoom != null;
            if (_root != null && _root.gameObject.activeSelf != show) _root.gameObject.SetActive(show);
        }

        // —— 瓦片 ——

        private void BuildTiles(RoomInstance room)
        {
            ClearChildren(_tileRoot);
            _doorGlow = _doorBeacon = null;
            if (room.Tiles == null) return;
            var depth = Mathf.Clamp(room.LevelIndex, 0, BackgroundTints.Length - 1);
            var backSize = new Vector2(room.W - 2, room.H - 2);
            var back = NewVisual("BackWall", _tileRoot, "tile_wall", WallColor, OrderWall - 5,
                new Vector2(room.W * 0.5f, -room.H * 0.5f), backSize);
            if (back.sprite != _whiteSprite)
            {
                // 同一张整格砖纹铺满井壁，避免为每个背景格各建一个物体。
                back.drawMode = SpriteDrawMode.Tiled;
                back.size = backSize;
            }
            back.color *= BackgroundTints[depth];
            for (var ty = 0; ty < room.H && ty < room.Tiles.Length; ty++)
            {
                var row = room.Tiles[ty];
                if (string.IsNullOrEmpty(row)) continue;
                for (var tx = 0; tx < row.Length && tx < room.W; tx++)
                {
                    var c = row[tx];
                    var center = CellCenter(tx, ty);
                    if (c == '#')
                    {
                        var wall = NewVisual("Wall", _tileRoot, "tile_wall", WallColor, OrderWall, center, Vector2.one);
                        wall.color *= WallTints[depth];
                    }
                    else if (c == '=')
                    {
                        NewVisual("Platform", _tileRoot, "tile_platform", PlatformColor, OrderStructure, center, Vector2.one);
                    }
                    else if (c == 'H')
                    {
                        NewVisual("Ladder", _tileRoot, "tile_ladder", LadderColor, OrderStructure, center, Vector2.one);
                    }
                    else if (c == 'E')
                    {
                        // 出口门：一个 tile_door 精灵居中在格心
                        NewVisual("Door", _tileRoot, "tile_door", DoorColor, OrderDoor, center, new Vector2(0.92f, 1f));
                        _doorGlow = NewGlow("DoorGlow", _tileRoot, center, 3.8f, OrderDoor + 1);
                        _doorBeacon = NewGlow("DoorBeacon", _tileRoot, center, 1.6f, LightMask.Order + 2);
                    }
                    // P / o / D / T / W / R 及 . 都是可通行标记格（不画墙）
                }
            }
        }

        private SpriteRenderer NewGlow(string name, Transform parent, Vector2 center, float diameter, int order)
        {
            var glow = NewSprite(name, parent, Color.clear, order, center, Vector2.one * diameter);
            glow.sprite = _glowSprite;
            return glow;
        }

        private void UpdateGlow(SpriteRenderer glow, SpriteRenderer beacon, Color tint, float brightness)
        {
            if (glow == null || _gc.Player == null) return;
            tint.a = brightness;
            glow.color = tint;
            // 只在光圈外显出引路微光，玩家走近时不让遮罩上层的精灵盖住角色。
            var distance = Vector2.Distance(glow.transform.localPosition, PlayerCenter(_gc.Player));
            var radius = _gc.LightRadius;
            tint.a *= 0.85f * Mathf.InverseLerp(radius * 0.85f, radius * 1.15f, distance);
            beacon.color = tint;
        }

        private void UpdateAtmosphere(RoomInstance room)
        {
            var t = room.Elapsed;
            UpdateGlow(_doorGlow, _doorBeacon, DoorColor, 0.35f + 0.1f * Mathf.Sin(t * 2.4f));
            UpdateGlow(_wickGlow, _wickBeacon, WickColor, 0.425f + 0.125f * Mathf.Sin(t * 3.8f));
            for (var i = 0; i < _motes.Length; i++)
            {
                var phase = i * 2.4f;
                var x = 1.6f + (room.W - 3.2f) * ((i + 0.5f) / _motes.Length) + 0.45f * Mathf.Sin(t * 0.45f + phase);
                var y = 1.5f + Mathf.Repeat(i * 3.72f - t * (0.14f + i % 3 * 0.06f), room.H - 3f);
                var mote = _motes[i];
                mote.transform.localPosition = new Vector3(x, -y, 0f);
                var pulse = 0.5f + 0.5f * Mathf.Sin(t * 1.4f + phase);
                var edgeFade = Mathf.Clamp01(Mathf.Min(y - 1.5f, room.H - 1.5f - y));
                var alpha = IsWallAt(room, (int)x, (int)y) ? 0f : edgeFade * (0.12f + pulse * 0.38f);
                mote.color = new Color(1f, 0.89f, 0.67f, alpha);
            }
        }

        // —— 物品（可拾取物 / 灯芯 / 掉落物） ——

        private void BuildItems()
        {
            ClearChildren(_itemRoot);
            _wickGlow = _wickBeacon = null;
            if (_gc == null) return;
            var room = _gc.CurrentRoom;
            if (room == null) return;
            var oil = _gc.Oil;

            if (room.Pickups != null)
            {
                for (var i = 0; i < room.Pickups.Count; i++)
                {
                    var p = room.Pickups[i];
                    if (p == null || p.Taken || !Rooms.IsPickupVisible(p, oil)) continue;
                    var pickupId = p.Item != null ? "item_" + p.Item.Id : "";
                    NewVisual("Pickup", _itemRoot, pickupId, PickupColor, OrderItem, CellCenter(p.Tx, p.Ty), new Vector2(0.42f, 0.42f));
                }
            }

            if (room.Wick != null && !room.Wick.Taken)
            {
                var center = CellCenter(room.Wick.Tx, room.Wick.Ty);
                NewVisual("Wick", _itemRoot, "item_wick", WickColor, OrderItem, center, new Vector2(0.55f, 0.55f));
                _wickGlow = NewGlow("WickGlow", _itemRoot, center, 3.1f, OrderItem - 1);
                _wickBeacon = NewGlow("WickBeacon", _itemRoot, center, 1.4f, LightMask.Order + 2);
            }

            if (room.Drops != null)
            {
                for (var i = 0; i < room.Drops.Count; i++)
                {
                    var d = room.Drops[i];
                    if (d == null) continue;
                    var dropId = d.Item != null ? "item_" + d.Item.Id : "";
                    NewVisual("Drop", _itemRoot, dropId, DropColor, OrderItem, CellCenter(d.Tx, d.Ty), new Vector2(0.42f, 0.42f));
                }
            }
        }

        // —— 落石与灰尘前兆 ——

        private SpriteRenderer GetRockSprite(int index)
        {
            while (_rockSprites.Count <= index)
            {
                var sr = NewSprite("Rock", _rockRoot, FallingRockColor, OrderRock, Vector2.zero, new Vector2(0.72f, 0.72f));
                _rockSprites.Add(sr);
            }
            var s = _rockSprites[index];
            if (!s.gameObject.activeSelf) s.gameObject.SetActive(true);
            return s;
        }

        private void ClearRocks()
        {
            for (var i = 0; i < _rockSprites.Count; i++)
            {
                if (_rockSprites[i] != null) _rockSprites[i].gameObject.SetActive(false);
            }
        }

        private void DrawRockPart(int index, Sprite sprite, Vector2 center, Vector2 size, Color color)
        {
            var renderer = GetRockSprite(index);
            renderer.sprite = sprite != null ? sprite : _whiteSprite;
            renderer.color = color;
            renderer.transform.localPosition = center;
            renderer.transform.localScale = new Vector3(size.x, size.y, 1f);
        }

        private void UpdateRocks(RoomInstance room)
        {
            if (room.RockLanes == null || room.RockLanes.Count == 0) return;
            var rocks = Rooms.RocksAt(room, room.Elapsed);
            var rockSprite = ArtLibrary.Get("rock");
            var dustSprite = ArtLibrary.Get("dust");
            var dustSize = dustSprite != null ? Vector2.one : new Vector2(0.5f, 0.12f);
            var dashSize = new Vector2(1f / Tuning.Tile, 0.24f);
            var used = 0;
            for (var i = 0; i < rocks.Count; i++)
            {
                var rock = rocks[i];
                var x = rock.Tx + 0.5f;
                var center = new Vector2(x, -(rock.Ty + 0.5f));
                var pulse = Mathf.Sin(room.Elapsed * 14f + rock.Tx * 0.9f);
                var dust = dustSprite != null ? Color.white : DustColor;
                dust.a = rock.Falling ? 0.48f : 0.73f + pulse * 0.25f;
                if (rock.Falling)
                {
                    DrawRockPart(used++, rockSprite, center, rockSprite != null ? Vector2.one : Vector2.one * 0.72f,
                        rockSprite != null ? Color.white : FallingRockColor);
                }
                else
                {
                    DrawRockPart(used++, dustSprite, center, dustSize, dust);
                }

                // 落石穿过中间平台。每层落点持续预警到石头经过，低油时也能看清脚边的危险。
                var dash = new Color(1f, 0.73f, 0.44f, rock.Falling ? 0.24f : 0.4f + 0.15f * pulse);
                for (var row = Mathf.FloorToInt(rock.Ty) + 1; row < room.H; row++)
                {
                    var tile = room.Tiles[row][rock.Tx];
                    if ((tile == '#' || tile == '=') && !IsWallAt(room, rock.Tx, row - 1))
                    {
                        DrawRockPart(used++, dustSprite, new Vector2(x, -row + 0.42f), dustSize, dust);
                    }
                    if (tile == '#') continue;
                    var y = -row - 0.25f - Mathf.Repeat(room.Elapsed * 1.8f, 0.5f);
                    DrawRockPart(used++, null, new Vector2(x, y), dashSize, dash);
                }
            }
            for (var i = used; i < _rockSprites.Count; i++)
            {
                var sr = _rockSprites[i];
                if (sr.gameObject.activeSelf) sr.gameObject.SetActive(false);
            }
        }

        // —— 水位 ——

        private void UpdateWater(RoomInstance room)
        {
            var w = room.Water;
            var on = w != null;
            if (_waterGo.activeSelf != on) _waterGo.SetActive(on);
            if (!on) return;
            // Level 是“水面向下的行号”（可为小数）；水占据 Level..H 行，世界 y 从 -H 到 -Level
            var top = -w.Level;
            var bottom = -room.H;
            if (top < bottom) top = bottom;
            var height = Mathf.Max(0.02f, top - bottom);
            var width = room.W > 0 ? room.W : 1;
            _waterSr.color = WaterColor;
            _waterGo.transform.localPosition = new Vector3(width * 0.5f, (top + bottom) * 0.5f, 0f);
            _waterGo.transform.localScale = new Vector3(width, height, 1f);
            UpdateWaterSurface(room, w, top);
        }

        private void ClearWaterSurface()
        {
            _waterGo.SetActive(false);
            ClearChildren(_waterRoot);
            _waterSurface.Clear();
        }

        private void HideWaterSurface()
        {
            for (var i = 0; i < _waterSurface.Count; i++)
            {
                var sr = _waterSurface[i];
                if (sr != null && sr.gameObject.activeSelf) sr.gameObject.SetActive(false);
            }
        }

        /// 水面最上沿铺一行 water 精灵（每列一个，精灵上沿对齐水面线 y = top），非水列（两侧岩壁）不铺。
        private void UpdateWaterSurface(RoomInstance room, WaterState w, float top)
        {
            var waterSprite = ArtLibrary.Get("water");
            if (waterSprite == null)
            {
                // 缺图：只保留原来的半透明水体方块
                HideWaterSurface();
                return;
            }
            var cols = room.W > 0 ? room.W : 0;
            while (_waterSurface.Count < cols)
            {
                var go = new GameObject("WaterRow");
                go.transform.SetParent(_waterRoot, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = waterSprite;
                sr.color = Color.white;
                sr.sortingOrder = OrderWaterSurface;
                go.transform.localScale = Vector3.one;
                _waterSurface.Add(sr);
            }
            var row = Mathf.Clamp(Mathf.FloorToInt(w.Level), 0, Mathf.Max(0, room.H - 1));
            var above = Mathf.Clamp(row - 1, 0, Mathf.Max(0, room.H - 1));
            for (var tx = 0; tx < _waterSurface.Count; tx++)
            {
                var sr = _waterSurface[tx];
                var draw = tx < cols && !(IsWallAt(room, tx, row) && IsWallAt(room, tx, above));
                if (sr.gameObject.activeSelf != draw) sr.gameObject.SetActive(draw);
                if (!draw) continue;
                sr.transform.localPosition = new Vector3(tx + 0.5f, top - 0.5f, 0f);
            }
        }

        private static bool IsWallAt(RoomInstance room, int tx, int ty)
        {
            if (room.Tiles == null || ty < 0 || ty >= room.Tiles.Length) return false;
            var row = room.Tiles[ty];
            return row != null && tx >= 0 && tx < row.Length && row[tx] == '#';
        }

        // —— 每帧更新 ——

        private void LateUpdate()
        {
            if (_gc != GameController.Instance) TryBind();
            if (_gc == null || _gc.Screen != "room") return;
            var room = _gc.CurrentRoom;
            if (room == null) return;
            if (!_gc.Paused && !_gc.BoxOpen)
            {
                UpdateWater(room);
                UpdateRocks(room);
            }
            UpdateCamera(room, false);
            UpdateAtmosphere(room);
            _fireflies.Draw(room, _gc.Player);
        }
    }
}
