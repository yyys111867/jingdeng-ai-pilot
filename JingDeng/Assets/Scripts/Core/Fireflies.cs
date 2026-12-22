using System;
using System.Collections.Generic;

namespace JingDeng.Core
{
    public sealed partial class RoomInstance
    {
        public int SparkCount;
        public float SparkTime;
    }

    public static class Fireflies
    {
        public const float Window = 4f;
        private const float TouchPadding = 0.55f * Tuning.Tile;

        private static readonly IReadOnlyList<GridPos> RelicA = Array.AsReadOnly(new[]
        {
            new GridPos(5, 14), new GridPos(8, 10), new GridPos(12, 7)
        });
        private static readonly IReadOnlyList<GridPos> RelicB = Array.AsReadOnly(new[]
        {
            new GridPos(30, 14), new GridPos(27, 10), new GridPos(23, 7)
        });
        private static readonly IReadOnlyList<GridPos> RelicBottom = Array.AsReadOnly(new[]
        {
            new GridPos(6, 12), new GridPos(9, 8), new GridPos(13, 5)
        });
        private static readonly IReadOnlyList<GridPos> RockA = Array.AsReadOnly(new[]
        {
            new GridPos(8, 14), new GridPos(11, 11), new GridPos(15, 14)
        });
        private static readonly IReadOnlyList<GridPos> WaterA = Array.AsReadOnly(new[]
        {
            new GridPos(6, 11), new GridPos(10, 8), new GridPos(15, 5)
        });

        public static IReadOnlyList<GridPos> Route(RoomInstance room)
        {
            switch (room?.LayoutId)
            {
                case "relic_a": return RelicA;
                case "relic_b": return RelicB;
                case "relic_bottom": return RelicBottom;
                case "rock_a": return RockA;
                case "water_a": return WaterA;
                default: return Array.Empty<GridPos>();
            }
        }

        /// 返回新触碰序号，超时返回 -1，其他情况返回 0。
        public static int Step(TripState trip, PlayerBody player, float dt)
        {
            if (trip == null || player == null || !(dt > 0f) || float.IsInfinity(dt)) return 0;
            var room = trip.Room;
            var route = Route(room);
            if (route.Count == 0 || room.SparkCount >= route.Count) return 0;

            if (room.SparkCount > 0)
            {
                room.SparkTime -= dt;
                if (room.SparkTime <= 0f)
                {
                    room.SparkCount = 0;
                    room.SparkTime = 0f;
                    player.SparkJump = false;
                    return -1;
                }
            }

            var target = route[room.SparkCount];
            var x = (target.Tx + 0.5f) * Tuning.Tile;
            var y = (target.Ty + 0.5f) * Tuning.Tile;
            if (x < player.X - TouchPadding || x > player.X + player.W + TouchPadding ||
                y < player.Y - TouchPadding || y > player.Y + player.H + TouchPadding) return 0;

            room.SparkCount++;
            player.SparkJump = true;
            if (room.SparkCount == route.Count)
            {
                room.SparkTime = 0f;
                Oil.Add(trip, 1, "fireflies");
            }
            else
            {
                room.SparkTime = Window;
            }
            return room.SparkCount;
        }
    }
}
