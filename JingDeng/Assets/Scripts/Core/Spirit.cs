// 灯灵预设台词表与预设声音（契约第 4 节；设计文档第 8、15、18.5 节）。
// 切片不接 AI：所有台词都是本地占位句，每句不超过 24 个汉字，只说事实，不替玩家拿主意。
// key 与契约第 8 节的事件表一致；另外补充井台专用 key、五种醒法的预感句、12 件旧物的拾到句。

using System;
using System.Collections.Generic;

namespace JingDeng.Core
{
    public static class Spirit
    {
        // 闲聊间隔（秒）：安静 / 正常 / 话痨（设计 8.4「安静时每 15–25 秒最多一次」）。
        // 建议 Tuning 增加 SpiritChatQuietSec = 25 / SpiritChatNormalSec = 20 / SpiritChatChattySec = 15。
        private const float ChatQuietSec = 25f;
        private const float ChatNormalSec = 20f;
        private const float ChatChattySec = 15f;

        // 契约第 8 节的 24 个事件 key（顺序同契约表）。
        private static readonly string[] ContractEventKeys =
        {
            "depart", "enter_room", "room_exit", "pick_up", "tool_found", "box_open", "box_swap",
            "rock_seen", "rock_hit", "shadow_touch", "dark_hint", "wick_taken", "platform", "choose",
            "scout", "descend", "oil_low", "oil_out", "fail", "return_hub", "wick_delivered", "memory",
            "shelf_add", "group_done"
        };

        // 井台专用 5 个 key。
        private static readonly string[] PlatformEventKeys =
        {
            "platform_margin", "platform_premonition", "platform_memory", "platform_choose", "scout_rejected"
        };

        private static readonly string[] AllEventKeys = BuildEventKeys();
        private static readonly Dictionary<string, string[]> Map = BuildLines();

        /// 事件 key → 台词数组（占位，每句不超过 24 个汉字）。
        public static IReadOnlyDictionary<string, string[]> Lines => Map;

        /// 契约第 8 节全部 key + 井台专用 key。
        public static IReadOnlyList<string> EventKeys => AllEventKeys;

        /// 按事件 key 选一句台词；没有对应 key 时返回 null。
        /// ctx 决定选哪一类子句：
        /// - platform_margin：Bottom 为真返回井底句；否则按 Margin 正 / 零 / 负分档；
        /// - platform_premonition：HasWick 为假用 wake_none；否则按 Wake 取 wake_<醒法>；
        /// - platform_memory：Memory 为空表示下一层没有可想起的事，返回空字符串；
        /// - pick_up：ItemId 是旧物按 id 找 relic_pick_<id>，是用具走 tool_found；
        /// - fail：Reason；memory：Memory；group_done：Group；scout：Rejected。
        /// rng 为 null 时固定取第一句（保证井台等无随机场景可复现）。
        public static string PickLine(string eventKey, LineContext ctx, Rng rng)
        {
            if (string.IsNullOrEmpty(eventKey)) return null;
            if (!Map.ContainsKey(eventKey)) return null;
            var c = ctx ?? new LineContext();

            switch (eventKey)
            {
                case "platform_margin":
                {
                    if (c.Bottom) return Choose(Map["platform_margin_bottom"], rng);
                    var tiers = Map["platform_margin"];
                    if (c.Margin.HasValue)
                    {
                        if (c.Margin.Value > 0) return tiers[0];
                        if (c.Margin.Value == 0) return tiers[1];
                        return tiers[2];
                    }
                    return Choose(tiers, rng);
                }
                case "platform_premonition":
                {
                    if (!c.HasWick) return Choose(Map["wake_none"], rng);
                    if (!string.IsNullOrEmpty(c.Wake))
                    {
                        var key = "wake_" + c.Wake;
                        if (Map.TryGetValue(key, out var wakeLines)) return Choose(wakeLines, rng);
                    }
                    return Choose(Map["platform_premonition"], rng);
                }
                case "platform_memory":
                {
                    // 下一层没有可想起的事时不出话，返回空字符串（设计 18.4）。
                    if (string.IsNullOrEmpty(c.Memory)) return "";
                    return Choose(Map["platform_memory"], rng);
                }
                case "pick_up":
                {
                    if (!string.IsNullOrEmpty(c.ItemId) && ItemCatalog.All.TryGetValue(c.ItemId, out var def))
                    {
                        if (def.Kind == ItemKind.Relic)
                        {
                            var key = "relic_pick_" + def.Id;
                            if (Map.TryGetValue(key, out var relicLines)) return Choose(relicLines, rng);
                        }
                        if (def.Kind == ItemKind.Tool) return Choose(Map["tool_found"], rng);
                    }
                    return Choose(Map["pick_up"], rng);
                }
                case "scout":
                    return c.Rejected ? Choose(Map["scout_rejected"], rng) : Choose(Map["scout"], rng);
                case "fail":
                {
                    if (!string.IsNullOrEmpty(c.Reason))
                    {
                        var key = "fail_" + c.Reason;
                        if (Map.TryGetValue(key, out var failLines)) return Choose(failLines, rng);
                    }
                    return Choose(Map["fail"], rng);
                }
                case "memory":
                {
                    if (!string.IsNullOrEmpty(c.Memory))
                    {
                        var key = "memory_" + c.Memory;
                        if (Map.TryGetValue(key, out var memLines)) return Choose(memLines, rng);
                    }
                    return Choose(Map["memory"], rng);
                }
                case "group_done":
                {
                    if (!string.IsNullOrEmpty(c.Group))
                    {
                        var key = "group_done_" + c.Group;
                        if (Map.TryGetValue(key, out var groupLines)) return Choose(groupLines, rng);
                    }
                    return Choose(Map["group_done"], rng);
                }
                default:
                    return Choose(Map[eventKey], rng);
            }
        }

        /// 预设声音，对齐设计文档 8.6 的 ISpiritVoice 形状：切片不接 AI，永远返回预设台词。
        /// 只有 "chat" 受 freq / sinceLastChat 影响（quiet 25 秒 / normal 20 秒 / chatty 15 秒）；
        /// 大变动一律出句。sinceLastChat 为负表示还没有闲聊记录，直接开口。
        public static string Say(string eventKey, LineContext ctx, Rng rng, string freq, float sinceLastChat)
        {
            if (string.IsNullOrEmpty(eventKey)) return null;
            if (eventKey == "chat")
            {
                var interval = ChatInterval(freq);
                if (sinceLastChat >= 0f && sinceLastChat < interval) return null;
                return PickLine("chat", ctx, rng);
            }
            return PickLine(eventKey, ctx, rng);
        }

        private static float ChatInterval(string freq)
        {
            if (freq == "quiet") return ChatQuietSec;
            if (freq == "chatty") return ChatChattySec;
            return ChatNormalSec;
        }

        private static string Choose(string[] lines, Rng rng)
        {
            if (lines == null || lines.Length == 0) return null;
            if (rng == null) return lines[0];
            return rng.Pick(lines);
        }

        private static string[] BuildEventKeys()
        {
            var keys = new string[ContractEventKeys.Length + PlatformEventKeys.Length];
            Array.Copy(ContractEventKeys, 0, keys, 0, ContractEventKeys.Length);
            Array.Copy(PlatformEventKeys, 0, keys, ContractEventKeys.Length, PlatformEventKeys.Length);
            return keys;
        }

        private static Dictionary<string, string[]> BuildLines()
        {
            var d = new Dictionary<string, string[]>();

            // —— 一趟的主流程 ——
            d["depart"] = new[] { "灯燃着了。往下走，我跟着你。", "出发了。灯油五格，我替你数着。" };
            d["enter_room"] = new[] { "又进了一间。灯油少一格。", "这间屋子凉。灯还亮着。" };
            d["room_exit"] = new[] { "过了这扇门，就回不去了。", "门在身后合上了。没拿的带不走。" };
            d["pick_up"] = new[] { "拿上了。它进了背篓。", "放进了背篓。最上面那件是它。" };
            d["tool_found"] = new[] { "油壶能补两格油。用了就没了。", "一只油壶。补两格灯油，用完就空。" };
            d["box_open"] = new[] { "灯匣只装小件。灯芯太大，我记不住。", "打开灯匣了。它只收小件。" };
            d["box_swap"] = new[]
            {
                "灯匣里的东西，井拿不走。",
                "放进灯匣的那件，下一趟还在。",
                "换出来了。灯匣里原来那件压到背篓顶。"
            };
            d["rock_seen"] = new[] { "上面有灰落下来。", "灰先落了。石头跟着就来。" };
            d["rock_hit"] = new[] { "砸着了。灯油少一格，最上面那件掉了。", "被砸中。灯油一格，顶件落在原地。" };
            d["shadow_touch"] = new[] { "它拿走了……井会替你收着的。", "井影拿走了最上面那件。本趟拿不回来了。" };
            d["dark_hint"] = new[] { "这屋暗处好像还有东西。灯再亮点就看得见。", "暗处还有东西。光圈再大些才照得出来。" };
            d["wick_taken"] = new[] { "拿到灯芯，这间房就醒了。", "灯芯到手了。屋里的东西醒了。" };
            d["platform"] = new[] { "到井台了。灯油补两格。", "井台。灯油回来两格。" };
            d["choose"] = new[] { "回井，继续，还是看前路？你定。", "三条路摆在这儿，我等你选。" };
            d["scout"] = new[] { "看清了。下面就是这些。", "前路摆出来了。看完了就下。" };
            d["descend"] = new[] { "下去了。这一层回不去了。", "往下走。灯还亮着。" };
            d["oil_low"] = new[] { "灯油只剩一格了。火变小了。", "灯快见底了。我有点冷。" };
            d["oil_out"] = new[] { "灯灭了。这一趟井会忘掉。", "油尽了。灯熄了。" };
            d["fail"] = new[] { "井忘了这一趟。灯匣里的，我带回来了。", "井忘了这一趟。灯还在，灯匣里的也还在。" };
            d["fail_oil_out"] = new[] { "油尽了，灯熄了。井忘了这一趟。", "灯自己灭了。井忘了这一趟。" };
            d["fail_water"] = new[] { "水漫上来了。井忘了这一趟。", "被水淹了。这一趟井忘了。" };
            d["fail_rock_out"] = new[] { "落石把路埋了。井忘了这一趟。" };
            d["fail_wind"] = new[] { "被风吹出去了。井忘了这一趟。" };
            d["return_hub"] = new[] { "回井了。背篓里这些，都带回来了。", "回到井口了。灯还亮着。" };
            d["wick_delivered"] = new[] { "灯芯带回来了。旧灯又亮了一点。", "灯芯放上架了。井口多了一点光。" };
            d["memory"] = new[] { "我想起来了一点。就一点。", "刚才那一下，我好像记起了什么。" };
            d["memory_m1"] = new[] { "暗河的水声，我很久以前听过。" };
            d["memory_m2"] = new[] { "井底。我到过这里，不是今天。" };
            d["memory_m3"] = new[] { "两枚灯芯一起亮着。以前也有过。" };
            d["shelf_add"] = new[] { "它回架上了。又多了一件。", "这件旧物回架了。它原来的位置空太久了。" };
            d["group_done"] = new[] { "这一组，齐了。", "架子上又满了一格。" };
            d["group_done_tea"] = new[] { "茶具齐了。像谁把一桌茶收好了。", "一套茶具，这回全了。" };
            d["group_done_sewing"] = new[] { "针线齐了。这一盒，从前是有人用的。" };
            d["group_done_toy"] = new[] { "玩物齐了。孩子的动静，我记得一点。" };

            // —— 井台专用 ——
            // 余量句三档顺序固定：[0] 有余、[1] 刚好、[2] 不够。
            d["platform_margin"] = new[]
            {
                "下一层要的油够了，还有余。",
                "油只够到第二间，进第三间就灯灭，要么赌油壶。",
                "下一层要的油不够，走不到头。"
            };
            d["platform_margin_bottom"] = new[] { "到井底了，这趟只能回井。" };
            d["platform_premonition"] = new[] { "下面灯芯房会醒成什么，我说不好。", "下一层的灯芯房，我预感不清。" };
            d["wake_rock"] = new[] { "下一层的灯芯房，醒了会落石。" };
            d["wake_water"] = new[] { "下一层的灯芯房，醒了会涨水。" };
            d["wake_wind"] = new[] { "下一层的灯芯房，醒了会起风。" };
            d["wake_shadow"] = new[] { "下一层的灯芯房，醒了会聚来井影。" };
            d["wake_root"] = new[] { "下一层的灯芯房，醒了会生根须。" };
            d["wake_none"] = new[] { "下面的灯芯已经拿走了，那间房不会再醒。" };
            d["platform_memory"] = new[] { "再往下，我好像能想起点什么。", "下一层，我好像有件旧事要想起来。" };
            d["platform_choose"] = new[] { "回井，继续，还是看前路？选吧。", "三选一。选哪个，我都跟着。" };
            d["scout_rejected"] = new[] { "火不够亮，看不清下面。" };

            // —— 表现层直接问的两条提示（背篓放不下、灯匣装不下）——
            d["pack_full"] = new[] { "背篓满了，这件放不下了。" };
            d["box_reject"] = new[] { "这个我记不住。它太亮了。" };

            // —— 12 件旧物的拾到句（名字用 ItemCatalog 的中文名）——
            d["relic_pick_cup_half"] = new[] { "半只杯子。缺的那半，不知道在哪。" };
            d["relic_pick_saucer"] = new[] { "茶碟。底下还留着一点茶渍。" };
            d["relic_pick_tea_tin"] = new[] { "锡茶壶。壶嘴朝着门的方向。" };
            d["relic_pick_tray_wood"] = new[] { "木托盘。比看上去要沉。" };
            d["relic_pick_spool"] = new[] { "线轴。线还剩小半卷。" };
            d["relic_pick_thimble"] = new[] { "顶针。上面有细小的凹点。" };
            d["relic_pick_scissors"] = new[] { "裁缝剪。合着，刃口还很齐。" };
            d["relic_pick_sewing_box"] = new[] { "针线盒。扣子是扣好的。" };
            d["relic_pick_rattle"] = new[] { "拨浪鼓。摇一摇，还有响。" };
            d["relic_pick_whistle"] = new[] { "竹哨。吹口磨得发亮。" };
            d["relic_pick_kite"] = new[] { "纸鸢。骨架还完整。" };
            d["relic_pick_horse"] = new[] { "小木马。轮子还能转。" };

            // —— 安静时的闲聊种子（AI 关闭时轮播，三档频率只影响闲聊间隔）——
            d["chat"] = new[]
            {
                "井口的风，今天也是这个味道。",
                "你走一步，火苗就晃一下。",
                "油烧着，我就想得起一点事。",
                "下面很静。只有你的脚步声。",
                "我记不太清，自己原来是谁了。",
                "失物架上的东西，都有过主人。",
                "水声要是近了，我会先说一声。",
                "我认得这口井。别的不太记得。"
            };

            return d;
        }
    }
}
