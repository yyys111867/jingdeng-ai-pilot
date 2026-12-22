// 地基自检：数值、物品表、随机数。由主持编写，不属于任何一组。

using System.Collections.Generic;
using System.Linq;
using JingDeng.Core;
using NUnit.Framework;

namespace JingDeng.Core.Tests
{

[TestFixture]
public class FoundationTests
{
    [Test]
    public void 物品占格与灯匣规则()
    {
        var cup = ItemCatalog.Make("cup_half");
        var tray = ItemCatalog.Make("tray_wood");
        var wick = ItemCatalog.Make("wick_0");
        var pot = ItemCatalog.Make("oil_pot");

        Assert.AreEqual(1, cup.Size);
        Assert.AreEqual(2, tray.Size);
        Assert.AreEqual(2, wick.Size);
        Assert.AreEqual(1, pot.Size);

        Assert.IsTrue(ItemCatalog.FitsInBox(cup));
        Assert.IsTrue(ItemCatalog.FitsInBox(pot));
        Assert.IsFalse(ItemCatalog.FitsInBox(tray), "大旧物装不进灯匣");
        Assert.IsFalse(ItemCatalog.FitsInBox(wick), "灯芯装不进灯匣");

        Assert.AreEqual(2, ItemCatalog.HeavyCount(new[] { cup, tray, wick }));
    }

    [Test]
    public void 未知物品抛异常()
    {
        Assert.Throws<System.ArgumentException>(() => ItemCatalog.Make("no_such_item"));
    }

    [Test]
    public void 三层物品分布与目录及失物架一致()
    {
        CollectionAssert.AreEquivalent(new[] { "cup_half", "saucer", "spool", "thimble" }, ItemCatalog.RelicsByLevel(0));
        CollectionAssert.AreEquivalent(new[] { "tea_tin", "scissors", "rattle", "whistle" }, ItemCatalog.RelicsByLevel(1));
        CollectionAssert.AreEquivalent(new[] { "tray_wood", "sewing_box", "kite", "horse" }, ItemCatalog.RelicsByLevel(2));
        var allRelics = new List<string>();
        for (var level = 0; level < 3; level++)
        {
            var wickId = ItemCatalog.WickByLevel(level);
            Assert.AreEqual("wick_" + level, wickId);
            Assert.AreEqual(level, ItemCatalog.All[wickId].Level);
            foreach (var id in ItemCatalog.RelicsByLevel(level))
            {
                Assert.AreEqual(ItemKind.Relic, ItemCatalog.All[id].Kind);
                Assert.AreEqual(level, ItemCatalog.All[id].Level, id);
                allRelics.Add(id);
            }
        }
        Assert.AreEqual(12, allRelics.Distinct().Count());
        CollectionAssert.AreEquivalent(allRelics, ItemCatalog.ShelfGroups.Values.SelectMany(group => group));
    }

    [Test]
    public void 随机数可复现且落在区间内()
    {
        var a = new Rng(42);
        var b = new Rng(42);
        for (var i = 0; i < 100; i++)
        {
            var x = a.Next();
            var y = b.Next();
            Assert.AreEqual(x, y, "同一种子必须给出同一序列");
            Assert.GreaterOrEqual(x, 0.0);
            Assert.Less(x, 1.0);
        }

        var r = new Rng(7);
        for (var i = 0; i < 200; i++)
        {
            var n = r.NextInt(3, 5);
            Assert.GreaterOrEqual(n, 3);
            Assert.LessOrEqual(n, 5);
        }
    }

    [Test]
    public void 洗牌不丢元素()
    {
        var src = new[] { 1, 2, 3, 4, 5, 6 };
        var shuffled = new Rng(9).Shuffle(src);
        Assert.AreEqual(src.Length, shuffled.Count);
        CollectionAssert.AreEquivalent(src, shuffled);
    }

    [Test]
    public void 数值默认值与设计一致()
    {
        Assert.AreEqual(5, Tuning.OilMax);
        Assert.AreEqual(4, Tuning.PackSlots);
        Assert.AreEqual(16, Tuning.Tile);
        Assert.AreEqual(3.2f, Tuning.JumpHeight);
        Assert.AreEqual(0.85f, Tuning.WickWakeCloseRatio);
        Assert.AreEqual(3, Tuning.LevelCount);
    }
}
}
