// 存档读写：用规则层的 Save.ToText / FromText，存到 PlayerPrefs。

using JingDeng.Core;
using UnityEngine;

namespace JingDeng.Game
{
    public static class SaveStore
    {
        public static SaveData Load()
        {
            var text = PlayerPrefs.GetString(Tuning.SaveKey, string.Empty);
            if (string.IsNullOrEmpty(text)) return JingDeng.Core.Save.CreateDefault();
            return JingDeng.Core.Save.FromText(text);
        }

        public static void Write(SaveData data)
        {
            if (data == null) return;
            PlayerPrefs.SetString(Tuning.SaveKey, JingDeng.Core.Save.ToText(data));
            PlayerPrefs.Save();
        }

        public static void Clear()
        {
            PlayerPrefs.DeleteKey(Tuning.SaveKey);
        }
    }
}
