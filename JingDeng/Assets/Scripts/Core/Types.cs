// 《井灯》共用数据形状（契约第 1 节）。由主持维护，各组只读不改。
// 需要新增字段时，在自己的文件里用 partial 扩展同名类型（这些类型已声明为 partial），并在汇报里写明。

using System;
using System.Collections.Generic;

namespace JingDeng.Core
{
    /// 跨趟存档（唯一持久化的东西）。
    [Serializable]
    public sealed class SaveData
    {
        public string SpiritName = "阿灯";
        public string SpiritMood = "calm";                 // "calm" | "wary" | "glad"
        public bool M1, M2, M3;                           // 已想起的三段记忆
        public List<string> Shelf = new List<string>();   // 失物架已入架的旧物 id
        public bool[] WickDelivered = new bool[3];         // 三层灯芯是否已带回
        public bool LampLit;                               // 旧灯已点亮（结局已看）
        public Item Box;                                  // 灯匣里跨趟保留的那一件（可空）
        public Dictionary<string, string> Keybinds = new Dictionary<string, string>();
        public string SpiritFreq = "normal";               // "quiet" | "normal" | "chatty"
        public bool TutorialOn = true;
        public int Trips, Failures;
        public string LastFailReason;
    }

    public sealed class LogEntry
    {
        public int T;
        public string Event;
        public string Detail;
    }

    public sealed class TripResult
    {
        public string Kind;                                // "return" | "fail"
        public string Reason;                              // oil_out / water / rock_out / wind
        public List<string> ShelfAdded = new List<string>();
        public List<int> WickDelivered = new List<int>();
        public Item BoxKept;
        public List<Item> Lost = new List<Item>();
    }

    /// 一趟的运行时状态（不存档）。
    public sealed partial class TripState
    {
        public int Seed;
        public string Phase = "room";                      // "room" | "platform" | "settled"
        public int LevelIndex;                             // 0 浅井 / 1 暗河 / 2 井底
        public int RoomIndex;
        public int Oil;                                    // 0..5
        public List<Item> Pack = new List<Item>();         // 背篓栈：**末尾是顶件**
        public int Selected;                               // 选中格（Pack 下标）
        public Item Box;                                   // 灯匣
        public int Streak;                                 // 连燃
        public int WicksThisTrip;
        public RoomInstance Room;
        public bool Scouted;
        public List<Item> LostItems = new List<Item>();    // 本趟被井影 / 根须拿走的
        public TripResult Result;
        public List<LogEntry> Log = new List<LogEntry>();
    }

    public struct GridPos
    {
        public int Tx, Ty;
        public GridPos(int tx, int ty) { Tx = tx; Ty = ty; }
    }

    public sealed class Pickup
    {
        public Item Item;
        public int Tx, Ty;
        public bool Hidden;
        public bool Taken;
    }

    public sealed class WickSlot
    {
        public Item Item;
        public int Tx, Ty;
        public bool Taken;
    }

    public sealed class Drop
    {
        public Item Item;
        public int Tx, Ty;
    }

    public sealed class RockLane
    {
        public int Tx;
        public float Period, Phase;
    }

    public sealed class WaterState
    {
        public int StartRow, EndRow;
        public float Duration, Level;
    }

    /// 房间实例（运行时，可变）。
    public sealed partial class RoomInstance
    {
        public string Type;                                // "relic" | "rock" | "water" | "wick"
        public string Wake;                                // 灯芯房醒法；普通房为 null
        public int LevelIndex, Index;
        public string LayoutId;
        public int W, H;
        public string[] Tiles;                             // ASCII 行（只读）
        public GridPos Spawn, Exit;
        public List<Pickup> Pickups = new List<Pickup>();
        public WickSlot Wick;                              // 可空
        public List<Drop> Drops = new List<Drop>();        // 落石掉落 / 主动丢弃，可捡回
        public List<RockLane> RockLanes = new List<RockLane>();
        public WaterState Water;                           // 可空
        public bool Awake;
        public float Elapsed;
    }

    /// 规则函数的小结果对象。
    public sealed class OpResult
    {
        public bool Ok;
        public string Reason;
        public Item Item;
        public int Oil;
    }

    public sealed class Layout
    {
        public string Id, Kind, Name;
        public int W, H;
        public string[] Tiles;
    }

    public sealed class RoomSpec
    {
        public string LayoutId, Type, Wake;
        public int Index;
        public List<string> RelicIds;   // 可空：让 Build 自行推算
        public bool? Tool;              // true 必刷 / false 不刷 / null 按概率
        public bool FixedSlots;
    }

    public sealed class RoomContext
    {
        public int LevelIndex;
        public Rng Rng;
        public SaveData Save;
    }

    public sealed class FallingRock
    {
        public int Tx;
        public float Ty;
        public int LaneIndex;
        public int Id;
        public bool Falling;            // false = 前兆期（只给渲染层提示）
    }

    /// 玩家碰撞盒：X / Y 是左上角（px）。
    public sealed partial class PlayerBody
    {
        public float X, Y, Vx, Vy;
        public float W, H;
        public bool OnGround, OnLadder, Veiled;
        public int Facing = 1;          // -1 / 1
        public float Coyote, JumpBuffer;
    }

    public struct PlayerInput
    {
        public bool Left, Right, Up, Down, Jump;
    }

    public sealed class LevelDef
    {
        public string Id, Name;
        public string[] Pool, Wake;
        public float Speed;
    }

    public sealed class LevelPlan
    {
        public int LevelIndex;
        public bool HasWick;
        public List<RoomInstance> Rooms = new List<RoomInstance>();
    }

    public sealed class TripPlan
    {
        public int Seed;
        public List<LevelPlan> Levels = new List<LevelPlan>();
    }

    public sealed class TutorialStep
    {
        public string Id, Trigger, Line, HudHighlight;
        public bool Once = true;
    }

    public sealed class LineContext
    {
        public int? Margin;
        public bool Bottom;
        public string Wake;
        public bool HasWick = true;
        public string Memory;
        public string ItemId;
        public string Reason;
        public string Group;
        public bool Rejected;
    }

    public sealed class LineEntry
    {
        public string Key, Text;
    }

    public sealed class MemoryIcon
    {
        public string Id;
        public bool Recalled, AvailableNext;
    }

    public sealed class PlatformOption
    {
        public string Id, Label, Sub;
        public bool Enabled = true;
    }

    public sealed class ScoutRoomFact
    {
        public string Type, Wake;
        public bool HasTool;
        public int RelicCount;
    }

    public sealed class ScoutFacts
    {
        public List<ScoutRoomFact> Rooms = new List<ScoutRoomFact>();
    }

    public sealed class ScoutPreview
    {
        public int OilAfter, Need, MarginAfter;
    }

    /// 井台界面数据（18.4 的逻辑部分）。
    public sealed partial class PlatformData
    {
        public string LevelName;
        public int Oil, Need, Have, Margin;
        public List<LineEntry> Lines = new List<LineEntry>();
        public List<MemoryIcon> MemoryIcons = new List<MemoryIcon>();
        public List<PlatformOption> Options = new List<PlatformOption>();
        public ScoutFacts ScoutFacts;
    }
}
