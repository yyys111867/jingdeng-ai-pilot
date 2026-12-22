
using System;
using System.Collections.Generic;

namespace JingDeng.Core
{
    /// 背篓与灯匣的格子规则（设计 18.2：背篓是栈，不能换位）。
    /// 只提供栈操作，不提供排序、两格交换或「把某件提到顶上」的接口。
    public static class Backpack
    {
        /// 背篓已占格数：每件按 Size 累加。
        public static int UsedSlots(IReadOnlyList<Item> pack)
        {
            if (pack == null) return 0;
            var n = 0;
            for (var i = 0; i < pack.Count; i++)
            {
                var item = pack[i];
                if (item != null) n += item.Size;
            }
            return n;
        }

        /// 还能不能放进这件东西。
        public static bool CanAdd(IReadOnlyList<Item> pack, Item item)
        {
            if (item == null) return false;
            return UsedSlots(pack) + item.Size <= Tuning.PackSlots;
        }

        /// 压到背篓顶（列表末尾）；放不下返回 null，否则返回新列表，不改原列表。
        public static List<Item> Push(IReadOnlyList<Item> pack, Item item)
        {
            if (!CanAdd(pack, item)) return null;
            var next = Copy(pack);
            next.Add(item);
            return next;
        }

        /// 顶件（列表末尾），空包返回 null。
        public static Item Top(IReadOnlyList<Item> pack)
        {
            if (pack == null || pack.Count == 0) return null;
            return pack[pack.Count - 1];
        }

        /// 取出任意一格，上面的件自然下落；无效下标返回原内容的拷贝与 null。
        public static (List<Item> pack, Item item) RemoveAt(IReadOnlyList<Item> pack, int index)
        {
            var next = Copy(pack);
            if (index < 0 || index >= next.Count) return (next, null);
            var item = next[index];
            next.RemoveAt(index);
            return (next, item);
        }

        /// 危险拿走顶件；空包 item 为 null。
        public static (List<Item> pack, Item item) TakeTop(IReadOnlyList<Item> pack)
        {
            var next = Copy(pack);
            if (next.Count == 0) return (next, null);
            var item = next[next.Count - 1];
            next.RemoveAt(next.Count - 1);
            return (next, item);
        }

        /// 选中格与灯匣互换。
        /// 灯匣为空：选中件放入灯匣；非空：选中件放入灯匣，灯匣原来的件压到背篓顶。
        /// 选中件放不进灯匣（灯芯 / 大件）、下标无效或互换后灯匣件装不下时返回 (null, null, null, null)。
        public static (List<Item> pack, Item box, Item put, Item took) SwapWithBox(IReadOnlyList<Item> pack, int index, Item box)
        {
            var next = Copy(pack);
            if (index < 0 || index >= next.Count) return (null, null, null, null);
            var put = next[index];
            if (!ItemCatalog.FitsInBox(put)) return (null, null, null, null);
            var took = box;
            next.RemoveAt(index);
            if (took != null)
            {
                if (!ItemCatalog.FitsInBox(took)) return (null, null, null, null);
                if (UsedSlots(next) + took.Size > Tuning.PackSlots) return (null, null, null, null);
                next.Add(took);
            }
            return (next, put, put, took);
        }

        /// 背篓内容变化后，选中格回到顶件（空包为 0，非空为末尾下标）。
        public static int ReindexSelection(IReadOnlyList<Item> pack, int selected)
        {
            var len = pack == null ? 0 : pack.Count;
            if (len == 0) return 0;
            var top = len - 1;
            var max = Math.Max(0, Tuning.PackSlots - 1);
            return Math.Min(Math.Max(top, 0), max);
        }

        private static List<Item> Copy(IReadOnlyList<Item> pack)
        {
            return pack == null ? new List<Item>() : new List<Item>(pack);
        }
    }
}
