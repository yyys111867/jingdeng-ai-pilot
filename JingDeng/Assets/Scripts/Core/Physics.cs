// 《井灯》平台跳跃物理（设计第 10 节；契约第 3 节）。
// 纯 C# AABB，不引用 Unity、不读时钟、不使用随机数。
// 坐标约定：X / Y 是碰撞盒左上角的像素坐标；单位速度 / 加速度以「格」计，内部乘 Tuning.Tile 换算为 px。

using System;

namespace JingDeng.Core
{
    public sealed partial class PlayerBody
    {
        internal bool JumpHeld; // 上一帧是否按着跳（边沿检测用）
        public bool SparkJump;
        public int SparkJumpsUsed;
    }

    public static class Physics
    {
        // 图例：实心 / 单向平台 / 梯子；其余字符（. P E o D T W R 等）一律视为可穿过。
        private const char Solid = '#';
        private const char OneWay = '=';
        private const char Ladder = 'H';

        // 浮点比较容差；分步碰撞的最大单步位移（格），用于防止大 dt 时穿墙。
        private const float Eps = 1e-6f;
        // 单向平台顶面的判定容差（px）：远大于 float 累计误差，又小到物理上不可感知。
        private const float SurfaceTolerance = 0.01f;
        private const float SubstepTiles = 0.5f;
        private const int MaxSubsteps = 512;

        // 梯子上按跳的小跳高度（格）。Tuning 暂无此项；建议 Tuning 增加 LadderHopHeight。
        private const float LadderHopHeight = 1f;

        // 正常起跳速度（px/秒）：v = sqrt(2 * g * h)，解析跳高恰好 JumpHeight 格。
        private static readonly float JumpVelocityPx =
            (float)Math.Sqrt(2.0 * Tuning.Gravity * Tuning.JumpHeight) * Tuning.Tile;
        private static readonly float LadderHopVelocityPx =
            (float)Math.Sqrt(2.0 * Tuning.Gravity * LadderHopHeight) * Tuning.Tile;

        // 取格字符；越界或行缺失一律视为实心，保证玩家不能离开房间边界。
        private static char TileAt(RoomInstance room, int tx, int ty)
        {
            if (tx < 0 || ty < 0 || tx >= room.W || ty >= room.H) return Solid;
            var row = room.Tiles[ty];
            if (row == null) return Solid;
            if (tx >= row.Length) return Solid;
            return row[tx];
        }

        // 碰撞盒覆盖的首 / 末列（或行）下标。
        private static int SpanStart(float px)
        {
            return (int)Math.Floor(px / Tuning.Tile);
        }

        private static int SpanEnd(float px)
        {
            return (int)Math.Ceiling(px / Tuning.Tile - Eps) - 1;
        }

        // 水平分轴解算：只被岩壁阻挡；碰到就贴边并清零水平速度。
        private static void MoveX(PlayerBody p, RoomInstance room, float dx)
        {
            if (dx == 0f) return;
            p.X += dx;
            var top = SpanStart(p.Y);
            var bottom = SpanEnd(p.Y + p.H);
            var left = SpanStart(p.X);
            var right = SpanEnd(p.X + p.W);
            if (dx > 0f)
            {
                for (var tx = left; tx <= right; tx++)
                {
                    for (var ty = top; ty <= bottom; ty++)
                    {
                        if (TileAt(room, tx, ty) == Solid)
                        {
                            p.X = tx * Tuning.Tile - p.W;
                            p.Vx = 0f;
                            return;
                        }
                    }
                }
            }
            else
            {
                for (var tx = right; tx >= left; tx--)
                {
                    for (var ty = top; ty <= bottom; ty++)
                    {
                        if (TileAt(room, tx, ty) == Solid)
                        {
                            p.X = (tx + 1) * Tuning.Tile;
                            p.Vx = 0f;
                            return;
                        }
                    }
                }
            }
        }

        // 垂直分轴解算：
        // 上升只被岩壁阻挡（可从下方穿过单向平台）；
        // 下落被岩壁阻挡；单向平台仅当上一帧底边不低于平台顶面时阻挡（从上方站住）。
        private static void MoveY(PlayerBody p, RoomInstance room, float dy)
        {
            if (dy == 0f) return;
            var prevBottom = p.Y + p.H;
            p.Y += dy;
            var left = SpanStart(p.X);
            var right = SpanEnd(p.X + p.W);
            var top = SpanStart(p.Y);
            var bottom = SpanEnd(p.Y + p.H);
            if (dy > 0f)
            {
                var hasFloor = false;
                var floorTop = 0f;
                for (var ty = top; ty <= bottom; ty++)
                {
                    for (var tx = left; tx <= right; tx++)
                    {
                        var ch = TileAt(room, tx, ty);
                        var tileTop = ty * Tuning.Tile;
                        var blocks = ch == Solid || (ch == OneWay && prevBottom <= tileTop + SurfaceTolerance);
                        if (blocks && (!hasFloor || tileTop < floorTop))
                        {
                            floorTop = tileTop;
                            hasFloor = true;
                        }
                    }
                }
                if (hasFloor)
                {
                    p.Y = floorTop - p.H;
                    p.Vy = 0f;
                    p.OnGround = true;
                }
            }
            else
            {
                var hasCeil = false;
                var ceilBottom = 0f;
                for (var ty = top; ty <= bottom; ty++)
                {
                    for (var tx = left; tx <= right; tx++)
                    {
                        if (TileAt(room, tx, ty) == Solid)
                        {
                            var tileBottom = (ty + 1) * Tuning.Tile;
                            if (!hasCeil || tileBottom > ceilBottom)
                            {
                                ceilBottom = tileBottom;
                                hasCeil = true;
                            }
                        }
                    }
                }
                if (hasCeil)
                {
                    p.Y = ceilBottom;
                    p.Vy = 0f;
                }
            }
        }

        /// 新建玩家：脚底中心对齐 spawn 格底边中点。
        public static PlayerBody CreatePlayer(GridPos spawn)
        {
            var w = Tuning.PlayerW;
            var h = Tuning.PlayerH;
            return new PlayerBody
            {
                X = spawn.Tx * Tuning.Tile + (Tuning.Tile - w) / 2f,
                Y = (spawn.Ty + 1) * Tuning.Tile - h,
                Vx = 0f,
                Vy = 0f,
                W = w,
                H = h,
                OnGround = false,
                OnLadder = false,
                Veiled = false,
                Facing = 1,
                Coyote = 0f,
                JumpBuffer = 0f
            };
        }

        /// 推进一帧：就地更新 p。heavy = 背篓里的大件数量（每件 -10% 移动与爬梯）。
        public static void Step(PlayerBody p, RoomInstance room, PlayerInput input, float dt, int heavy)
        {
            if (p == null || room == null) return;
            if (!(dt > 0f) || float.IsNaN(dt) || float.IsInfinity(dt)) return;

            var left = input.Left;
            var right = input.Right;
            var up = input.Up;
            var down = input.Down;
            var jump = input.Jump;
            var wasGrounded = p.OnGround;

            // 大件减速：每件 -10%，同时作用于移动与爬梯；按 0 兜底避免负速度。
            var heavyCount = heavy > 0 ? heavy : 0;
            var slow = 1f - Tuning.HeavySlowPerItem * heavyCount;
            if (slow < 0f) slow = 0f;
            var walkPx = Tuning.WalkSpeed * slow * Tuning.Tile;
            var climbPx = Tuning.ClimbSpeed * slow * Tuning.Tile;
            var gravityPx = Tuning.Gravity * Tuning.Tile;
            var maxFallPx = Tuning.MaxFallSpeed * Tuning.Tile;

            if (float.IsNaN(p.Coyote) || float.IsInfinity(p.Coyote)) p.Coyote = 0f;
            if (float.IsNaN(p.JumpBuffer) || float.IsInfinity(p.JumpBuffer)) p.JumpBuffer = 0f;

            // 朝向：按最后一次水平输入。
            if (left && !right) p.Facing = -1;
            else if (right && !left) p.Facing = 1;

            // 跳跃缓冲：仅在按下的边沿刷新，否则逐帧衰减。
            var jumpPressed = jump && !p.JumpHeld;
            var jumpReleased = !jump && p.JumpHeld;
            p.JumpHeld = jump;
            if (jumpPressed) p.JumpBuffer = Tuning.JumpBuffer;
            else p.JumpBuffer = Math.Max(0f, p.JumpBuffer - dt);

            // 土狼时间：上一帧在地面上就刷新，否则逐帧衰减。
            if (p.OnGround) p.Coyote = Tuning.CoyoteTime;
            else p.Coyote = Math.Max(0f, p.Coyote - dt);

            // 梯子判定：玩家中心所在格是 "H"。
            var centerTx = (int)Math.Floor((p.X + p.W / 2f) / Tuning.Tile);
            var centerTy = (int)Math.Floor((p.Y + p.H / 2f) / Tuning.Tile);
            var centerIsLadder = TileAt(room, centerTx, centerTy) == Ladder;

            // 中心离开梯子格，或站在梯脚（着地）松开上下键时脱离梯子。
            if (p.OnLadder && !centerIsLadder) p.OnLadder = false;
            if (p.OnLadder && p.OnGround && !up && !down) p.OnLadder = false;

            // 起跳：着地或土狼时间内给正常跳；悬在梯子上（未着地）给一个小跳并脱离。
            var jumped = false;
            var canJump = p.JumpBuffer > 0f && (p.OnGround || p.OnLadder || p.Coyote > 0f);
            if (canJump)
            {
                if (!p.OnGround && p.OnLadder)
                {
                    p.OnLadder = false;
                    p.Vy = -LadderHopVelocityPx;
                }
                else
                {
                    p.OnLadder = false;
                    p.OnGround = false;
                    p.Vy = -JumpVelocityPx;
                }
                p.Coyote = 0f;
                p.JumpBuffer = 0f;
                jumped = true;
            }
            // 萤火在物理帧末触碰，仍在缓冲期的跳跃输入可在下一帧使用蓄跳。
            else if (p.JumpBuffer > 0f && p.SparkJump)
            {
                p.SparkJump = false;
                p.SparkJumpsUsed++;
                p.Vy = -JumpVelocityPx;
                p.JumpBuffer = 0f;
                jumped = true;
            }

            // 进入爬梯：中心在 "H" 上且按了上 / 下；刚起跳或仍在上升时不抓梯，避免抵消跳跃。
            if (!p.OnLadder && centerIsLadder && (up || down) && !jumped && p.Vy >= 0f)
            {
                p.OnLadder = true;
                p.OnGround = false;
            }

            // 跳键提前松开，或缓冲的短按在落地后触发时，截断上升速度。
            if (!p.OnLadder && p.Vy < 0f && !jump && (jumpReleased || jumped))
                p.Vy *= Tuning.JumpCutMultiplier;

            // 梯子上直接响应横移，地面和空中逐步加速。
            var dirX = (right ? 1 : 0) - (left ? 1 : 0);
            var targetVx = dirX * walkPx;
            if (p.OnLadder)
            {
                p.Vx = targetVx;
            }
            else
            {
                var rate = wasGrounded ? (dirX == 0 ? Tuning.GroundDecel : Tuning.GroundAccel) : Tuning.AirAccel;
                var speed = Math.Clamp(p.Vx, -walkPx, walkPx);
                var delta = rate * Tuning.Tile * dt;
                p.Vx = speed < targetVx ? Math.Min(targetVx, speed + delta) : Math.Max(targetVx, speed - delta);
            }

            // 垂直速度与本帧位移。
            float dy;
            if (p.OnLadder)
            {
                // 爬梯：不受重力，垂直速度 = ClimbSpeed（大件已计入减速）。
                var dirY = (down ? 1 : 0) - (up ? 1 : 0);
                p.Vy = dirY * climbPx;
                dy = p.Vy * dt;
            }
            else
            {
                // 重力 + 下落速度上限；位移用初末平均速度（匀加速精确积分），跳高贴合解析值。
                var vy0 = p.Vy;
                p.Vy = Math.Min(vy0 + gravityPx * dt, maxFallPx);
                dy = (vy0 + p.Vy) * 0.5f * dt;
            }
            var dx = p.Vx * dt;

            // 分轴、分步解算：每步位移不超过半格，任何 dt 下都不会穿墙。
            var maxDisp = Math.Max(Math.Abs(dx), Math.Abs(dy));
            var steps = (int)Math.Min(MaxSubsteps, Math.Max(1, Math.Ceiling(maxDisp / (Tuning.Tile * SubstepTiles))));
            var stepX = dx / steps;
            var stepY = dy / steps;
            p.OnGround = false;
            for (var i = 0; i < steps; i++)
            {
                MoveX(p, room, stepX);
                MoveY(p, room, stepY);
            }

            // 兜底：位置必须留在房间边界内。
            var maxX = Math.Max(0f, room.W * Tuning.Tile - p.W);
            var maxY = Math.Max(0f, room.H * Tuning.Tile - p.H);
            if (p.X < 0f) p.X = 0f;
            else if (p.X > maxX) p.X = maxX;
            if (p.Y < 0f) p.Y = 0f;
            else if (p.Y > maxY) p.Y = maxY;

            // Veiled 由调用方（掩灯键）维护，这里不读写。
        }

        /// 玩家中心所在格。
        public static GridPos PlayerGrid(PlayerBody p)
        {
            return new GridPos(
                (int)Math.Floor((p.X + p.W / 2f) / Tuning.Tile),
                (int)Math.Floor((p.Y + p.H / 2f) / Tuning.Tile));
        }
    }
}
