
using System;
using System.Collections.Generic;

namespace JingDeng.Core
{
    /// 灯油与光圈（设计 5.1）。只改传入的 trip，不读时钟、不碰任何外部状态。
    public static class Oil
    {
        /// 减灯油：减到 0 为止（不会为负）。降到 1 记 oil_low，降到 0 记 oil_out。
        public static void Spend(TripState trip, int amount, string reason)
        {
            if (trip == null) return;
            var before = trip.Oil;
            var n = amount > 0 ? amount : 0;
            var after = Math.Max(0, before - n);
            trip.Oil = after;
            if (after == 0 && before > 0)
            {
                TripLog.Record(trip, "oil_out", reason);
            }
            else if (after == 1 && before > 1)
            {
                TripLog.Record(trip, "oil_low", "oil=" + after);
            }
        }

        /// 加灯油：不超过 Tuning.OilMax。
        public static void Add(TripState trip, int amount, string reason)
        {
            if (trip == null) return;
            var before = trip.Oil;
            var n = amount > 0 ? amount : 0;
            trip.Oil = Math.Min(Tuning.OilMax, before + n);
        }

        /// 光圈档位：5–4 大 / 3–2 中 / 1 小（0 时灯灭，仍归入 small 档）。
        public static string LightTier(int oil)
        {
            if (oil >= Tuning.OilMax - 1) return "large";
            if (oil >= Tuning.OilMax - 3) return "mid";
            return "small";
        }

        /// 光圈半径（格）。掩灯固定 1.5 格；风屋降一档（掩灯时不再受风屋影响）。
        public static float LightRadius(int oil, bool wind, bool veiled)
        {
            if (veiled) return Tuning.LightVeiled;
            var tier = LightTier(oil);
            if (wind)
            {
                if (tier == "large") tier = "mid";
                else if (tier == "mid") tier = "small";
            }
            if (tier == "large") return Tuning.LightLarge;
            if (tier == "mid") return Tuning.LightMid;
            return Tuning.LightSmall;
        }
    }

    /// 往 trip.Log 写一条事件；T 取已记录条数，作为确定性的逻辑序号（规则层不读时钟）。
    internal static class TripLog
    {
        public static LogEntry Record(TripState trip, string evt, string detail = null)
        {
            if (trip == null) return null;
            if (trip.Log == null) trip.Log = new List<LogEntry>();
            var entry = new LogEntry { T = trip.Log.Count, Event = evt, Detail = detail };
            trip.Log.Add(entry);
            return entry;
        }
    }
}
