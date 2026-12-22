// 可复现随机数（mulberry32）。规则层不允许用 System.Random / UnityEngine.Random —— 每趟布局要能用种子重放。

using System.Collections.Generic;

namespace JingDeng.Core
{

public sealed class Rng
{
    private uint _state;

    public Rng(int seed)
    {
        _state = unchecked((uint)seed);
        if (_state == 0u) _state = 1u;
    }

    /// [0,1) 的均匀随机数。
    public double Next()
    {
        unchecked
        {
            _state += 0x6D2B79F5u;
            var t = _state;
            t = (t ^ (t >> 15)) * (t | 1u);
            t ^= t + ((t ^ (t >> 7)) * (t | 61u));
            return (t ^ (t >> 14)) / 4294967296.0;
        }
    }

    /// 整数 [min, max] 闭区间。
    public int NextInt(int min, int max)
    {
        if (max < min) return min;
        return min + (int)(Next() * (max - min + 1));
    }

    /// 从列表里抽一个；空列表返回 default。
    public T Pick<T>(IReadOnlyList<T> list)
    {
        if (list == null || list.Count == 0) return default;
        return list[(int)(Next() * list.Count)];
    }

    /// 洗牌，返回新列表。
    public List<T> Shuffle<T>(IReadOnlyList<T> list)
    {
        var result = new List<T>(list);
        for (var i = result.Count - 1; i > 0; i--)
        {
            var j = (int)(Next() * (i + 1));
            var tmp = result[i];
            result[i] = result[j];
            result[j] = tmp;
        }
        return result;
    }
}
}
