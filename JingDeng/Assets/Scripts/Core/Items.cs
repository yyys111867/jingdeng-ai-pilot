// 《井灯》物品表（设计第 5、9 节）：12 件旧物 + 油壶 + 3 枚灯芯全部启用。
// 每层会出现的旧物与灯芯由 RelicsByLevel / WickByLevel 给出。

using System;
using System.Collections.Generic;

namespace JingDeng.Core
{

public enum ItemKind { Relic, Tool, Wick }

/// 一件物品的实例。不可变；需要分组、层级等完整定义时查 ItemCatalog.All。
public sealed class Item
{
    public string Id { get; }
    public string Name { get; }
    public ItemKind Kind { get; }
    public int Size { get; }   // 占格：1 或 2

    internal Item(string id, string name, ItemKind kind, int size)
    {
        Id = id; Name = name; Kind = kind; Size = size;
    }

    public override string ToString() => Name + "(" + Id + ")";
}

public sealed class ItemDef
{
    public string Id = "";
    public string Name = "";
    public ItemKind Kind;
    public int Size;
    public string Group = "";   // 旧物分组：tea / sewing / toy
    public int Level = -1;      // 所属层：0 浅井 / 1 暗河 / 2 井底
    public int Oil;             // 用具：使用后灯油变化
}

public static class ItemCatalog
{
    private static readonly Dictionary<string, ItemDef> Defs = Build();
    private static readonly Dictionary<string, Item> Cache = new();

    public static IReadOnlyDictionary<string, ItemDef> All => Defs;

    /// 生成一件物品实例（同 id 返回同一个不可变实例）。未知 id 抛异常。
    public static Item Make(string id)
    {
        if (Cache.TryGetValue(id, out var cached)) return cached;
        if (!Defs.TryGetValue(id, out var def)) throw new ArgumentException("未知物品 id: " + id);
        var item = new Item(def.Id, def.Name, def.Kind, def.Size);
        Cache[id] = item;
        return item;
    }

    public static bool IsRelic(Item item) => item != null && item.Kind == ItemKind.Relic;
    public static bool IsTool(Item item) => item != null && item.Kind == ItemKind.Tool;
    public static bool IsWick(Item item) => item != null && item.Kind == ItemKind.Wick;
    public static bool IsHeavy(Item item) => item != null && item.Size >= 2;

    /// 灯匣只装小件：灯芯和大旧物装不进去。
    public static bool FitsInBox(Item item) => item != null && item.Size == 1 && item.Kind != ItemKind.Wick;

    /// 背篓里的大件数量（每件 -10% 移动与爬梯）。
    public static int HeavyCount(IReadOnlyList<Item> pack)
    {
        var n = 0;
        if (pack == null) return 0;
        for (var i = 0; i < pack.Count; i++) if (IsHeavy(pack[i])) n++;
        return n;
    }

    /// 失物架分组（12 件，3 组）。
    public static IReadOnlyDictionary<string, string[]> ShelfGroups { get; } = new Dictionary<string, string[]>
    {
        ["tea"] = new[] { "cup_half", "saucer", "tea_tin", "tray_wood" },
        ["sewing"] = new[] { "spool", "thimble", "scissors", "sewing_box" },
        ["toy"] = new[] { "rattle", "whistle", "kite", "horse" }
    };

    /// 每层会出现的旧物（未入架的才会刷；设计 9：浅井 4 小、暗河 3 小 1 大、井底 2 小 2 大）。
    public static IReadOnlyList<string> RelicsByLevel(int level)
    {
        switch (level)
        {
            case 0: return new[] { "cup_half", "saucer", "spool", "thimble" };
            case 1: return new[] { "tea_tin", "scissors", "rattle", "whistle" };
            case 2: return new[] { "tray_wood", "sewing_box", "kite", "horse" };
            default: return Array.Empty<string>();
        }
    }

    /// 每层的灯芯 id（三层各 1 枚）；越界返回 null。
    public static string WickByLevel(int level)
    {
        switch (level)
        {
            case 0: return "wick_0";
            case 1: return "wick_1";
            case 2: return "wick_2";
            default: return null;
        }
    }

    private static Dictionary<string, ItemDef> Build()
    {
        var d = new Dictionary<string, ItemDef>();
        void Relic(string id, string name, int size, string group, int level)
            => d[id] = new ItemDef { Id = id, Name = name, Kind = ItemKind.Relic, Size = size, Group = group, Level = level };

        // —— 茶具组 ——
        Relic("cup_half", "半只杯子", 1, "tea", 0);
        Relic("saucer", "茶碟", 1, "tea", 0);
        Relic("tea_tin", "锡茶壶", 2, "tea", 1);
        Relic("tray_wood", "木托盘", 2, "tea", 2);
        // —— 针线组 ——
        Relic("spool", "线轴", 1, "sewing", 0);
        Relic("thimble", "顶针", 1, "sewing", 0);
        Relic("scissors", "裁缝剪", 1, "sewing", 1);
        Relic("sewing_box", "针线盒", 1, "sewing", 2);
        // —— 玩物组 ——
        Relic("rattle", "拨浪鼓", 1, "toy", 1);
        Relic("whistle", "竹哨", 1, "toy", 1);
        Relic("kite", "纸鸢", 1, "toy", 2);
        Relic("horse", "小木马", 2, "toy", 2);

        // —— 用具（本轮仍只有油壶）——
        d["oil_pot"] = new ItemDef { Id = "oil_pot", Name = "油壶", Kind = ItemKind.Tool, Size = 1, Oil = 2 };

        // —— 灯芯（每层 1 枚，占 2 格，装不进灯匣）——
        d["wick_0"] = new ItemDef { Id = "wick_0", Name = "浅井灯芯", Kind = ItemKind.Wick, Size = 2, Level = 0 };
        d["wick_1"] = new ItemDef { Id = "wick_1", Name = "暗河灯芯", Kind = ItemKind.Wick, Size = 2, Level = 1 };
        d["wick_2"] = new ItemDef { Id = "wick_2", Name = "井底灯芯", Kind = ItemKind.Wick, Size = 2, Level = 2 };
        return d;
    }
}
}
