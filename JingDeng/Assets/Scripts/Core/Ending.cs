using System.Collections.Generic;

namespace JingDeng.Core
{
    public sealed class EndingData
    {
        public int MemoryCount;
        public int CompletedGroups;
        public int MissingRelics;
        public string Title;
        public string Body;
        public string Closing;
    }

    public static class Ending
    {
        private static readonly string[] Titles =
        {
            "一盏灯留在井口",
            "还有回声",
            "认得回去的路",
            "灯下有人等"
        };

        private static readonly string[] Stories =
        {
            "三枚灯芯在旧灯里聚成一点火。阿灯静了很久，把灯挪到离井口近些的地方。井里的路在它心里还是一片黑，刚才同你走过的脚步声却还听得清。它请你明早再来，顺手把窗边的凳子拖过来。今晚就让这点火留在这里，照着井沿上那些没擦去的泥脚印。",
            "灯罩里的火苗一动，阿灯便想起了一件旧事。它把仅记得的那一小段讲给你听，讲到忘了的地方，就停下来听井里的回声。你们把凳子挪到井沿边坐了一会儿。等天亮，若还有东西留在井里，你们可以提着这盏灯，沿来时的脚印慢慢找。",
            "阿灯记得了两件旧事。它顺着第二件去找第一件，中间还隔着一段很长的空白。它在桌上画了两道短痕，留出一小块地方，等以后想起来再添。灯火把你们一路带回来的泥点都照亮了。阿灯瞧着那些泥点，轻声问你，下回还从这里出发吗？",
            "暗河的水声、井底的回音、两枚灯芯并在一起的火光，阿灯都想起来了。很久以前，它也提着灯走过这条路，到了最后一段梯子，总有人在上面伸手等它。如今你把灯放回窗边，它把凳子往你那边推了一点，留出一双脚的位置。井口亮着，够你们坐到天明。"
        };

        public static bool CanLight(SaveData save) => AllWicksDelivered(save) && !save.LampLit;

        internal static bool AllWicksDelivered(SaveData save)
        {
            var wicks = save?.WickDelivered;
            return wicks != null && wicks.Length >= 3 && wicks[0] && wicks[1] && wicks[2];
        }

        public static int MemoryCount(SaveData save)
        {
            if (save == null) return 0;
            return (save.M1 ? 1 : 0) + (save.M2 ? 1 : 0) + (save.M3 ? 1 : 0);
        }

        public static int CompletedGroupCount(SaveData save) => Trip.CompletedGroups(save).Count;

        public static int MissingRelicCount(SaveData save)
        {
            var owned = new HashSet<string>();
            if (save?.Shelf != null) owned.UnionWith(save.Shelf);
            var missing = 0;
            foreach (var def in ItemCatalog.All.Values)
            {
                if (def.Kind == ItemKind.Relic && !owned.Contains(def.Id)) missing++;
            }
            return missing;
        }

        public static EndingData Build(SaveData save)
        {
            var memoryCount = MemoryCount(save);
            var groups = CompletedGroupCount(save);
            var closing = groups switch
            {
                0 => "灯光落在架上的空格里。阿灯说，给井里的旧物留个位置吧。",
                3 => "失物架的三盏小灯都亮了，阿灯把小屋的门掩到一半。",
                _ => "架上有几盏小灯陪着旧灯，空格等着下一趟带回的东西。"
            };
            return new EndingData
            {
                MemoryCount = memoryCount,
                CompletedGroups = groups,
                MissingRelics = MissingRelicCount(save),
                Title = Titles[memoryCount],
                Body = Stories[memoryCount],
                Closing = closing
            };
        }
    }
}
