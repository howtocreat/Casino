using System;
using System.Collections.Generic;
using System.Linq;

namespace Casino
{
    public enum ClubZone
    {
        MainConcourse = 0,
        PavilionSalon = 1,
        GoldenReelArcade = 2,
        HoldemRooms = 3
    }

    public enum BlueprintTableShape
    {
        OvalBaccarat,
        SemiCirclePit,
        RouletteWheelTable,
        DiceTubTable,
        OctagonFanTan,
        SlotCabinet,
        PokerOval
    }

    public readonly struct ClubZoneDescriptor
    {
        public ClubZone Zone { get; }
        public string Title { get; }
        public string English { get; }
        public string Subtitle { get; }
        public int ExpectedTables { get; }

        public ClubZoneDescriptor(ClubZone zone, string title, string english, string subtitle, int expectedTables)
        {
            Zone = zone;
            Title = title;
            English = english;
            Subtitle = subtitle;
            ExpectedTables = expectedTables;
        }
    }

    internal readonly struct BlueprintPlacement
    {
        internal readonly CasinoTable Table;
        internal readonly ClubZone Zone;
        internal readonly BlueprintTableShape Shape;
        internal readonly int PitIndex;
        internal readonly int SlotInPit;
        internal readonly float NormalizedX;
        internal readonly float NormalizedY;
        internal readonly string ShortBadge;

        internal BlueprintPlacement(CasinoTable table, ClubZone zone, BlueprintTableShape shape,
            int pitIndex, int slotInPit, float normalizedX, float normalizedY, string shortBadge)
        {
            Table = table;
            Zone = zone;
            Shape = shape;
            PitIndex = pitIndex;
            SlotInPit = slotInPit;
            NormalizedX = normalizedX;
            NormalizedY = normalizedY;
            ShortBadge = shortBadge;
        }
    }

    /// <summary>
    /// Engine-free 2D architectural layout model mapping all 86 tables and slot machines
    /// into four Macau Table Club spatial zones (Main Concourse, Pavilion Salon, Golden Reel Arcade, Hold'em VIP Rooms).
    /// </summary>
    internal static class FloorBlueprint
    {
        internal static readonly IReadOnlyList<ClubZoneDescriptor> Zones = Array.AsReadOnly(new[]
        {
            new ClubZoneDescriptor(ClubZone.MainConcourse, "中场大堂", "MAIN CONCOURSE",
                "百家乐 · 单零轮盘 · 二十一点 · 骰宝（28 桌）", 28),
            new ClubZoneDescriptor(ClubZone.PavilionSalon, "博雅轩", "PAVILION SALON",
                "番摊 · 花旗骰 · 加勒比扑克 · 娱乐场之战（28 桌）", 28),
            new ClubZoneDescriptor(ClubZone.GoldenReelArcade, "金轴长廊", "GOLDEN REEL ARCADE",
                "三轴机械老虎机黄铜走廊（20 台）", 20),
            new ClubZoneDescriptor(ClubZone.HoldemRooms, "德州扑克室", "HOLD'EM VIP ROOMS",
                "练习 / 常规 / 进阶 / 高额 / 贵宾五档包厢（10 桌）", 10)
        });

        internal static ClubZone ZoneFor(GameKind game) => game switch
        {
            GameKind.Baccarat or GameKind.Roulette or GameKind.Blackjack or GameKind.SicBo => ClubZone.MainConcourse,
            GameKind.FanTan or GameKind.Craps or GameKind.StudPoker or GameKind.CasinoWar => ClubZone.PavilionSalon,
            GameKind.Slots => ClubZone.GoldenReelArcade,
            GameKind.Holdem => ClubZone.HoldemRooms,
            _ => ClubZone.MainConcourse
        };

        internal static BlueprintTableShape ShapeFor(GameKind game) => game switch
        {
            GameKind.Baccarat => BlueprintTableShape.OvalBaccarat,
            GameKind.Blackjack or GameKind.StudPoker or GameKind.CasinoWar => BlueprintTableShape.SemiCirclePit,
            GameKind.Roulette => BlueprintTableShape.RouletteWheelTable,
            GameKind.SicBo or GameKind.Craps => BlueprintTableShape.DiceTubTable,
            GameKind.FanTan => BlueprintTableShape.OctagonFanTan,
            GameKind.Slots => BlueprintTableShape.SlotCabinet,
            GameKind.Holdem => BlueprintTableShape.PokerOval,
            _ => BlueprintTableShape.OvalBaccarat
        };

        internal static ClubZoneDescriptor Describe(ClubZone zone) => Zones[(int)zone];

        internal static IReadOnlyList<BlueprintPlacement> BuildPlacements(IReadOnlyList<CasinoTable> tables)
        {
            if (tables == null)
                throw new ArgumentNullException(nameof(tables));

            var list = new List<BlueprintPlacement>(tables.Count);

            // 1. Main Concourse (4 rows x 7 tables = 28 tables) -> top-left quadrant [0.04..0.48, 0.06..0.48]
            GameKind[] concourseOrder = { GameKind.Baccarat, GameKind.Roulette, GameKind.Blackjack, GameKind.SicBo };
            for (int row = 0; row < concourseOrder.Length; row++)
            {
                GameKind kind = concourseOrder[row];
                CasinoTable[] group = tables.Where(t => t.Game == kind).OrderBy(t => t.Number).ToArray();
                for (int col = 0; col < group.Length; col++)
                {
                    float nx = 0.05f + col * (0.42f / Math.Max(1, group.Length - 1));
                    float ny = 0.08f + row * 0.12f;
                    list.Add(new BlueprintPlacement(group[col], ClubZone.MainConcourse, ShapeFor(kind),
                        row, col, nx, ny, $"{ShortGameCode(kind)}{group[col].Number:00}"));
                }
            }

            // 2. Pavilion Salon (4 rows x 7 tables = 28 tables) -> top-right quadrant [0.52..0.96, 0.06..0.48]
            GameKind[] pavilionOrder = { GameKind.FanTan, GameKind.Craps, GameKind.StudPoker, GameKind.CasinoWar };
            for (int row = 0; row < pavilionOrder.Length; row++)
            {
                GameKind kind = pavilionOrder[row];
                CasinoTable[] group = tables.Where(t => t.Game == kind).OrderBy(t => t.Number).ToArray();
                for (int col = 0; col < group.Length; col++)
                {
                    float nx = 0.53f + col * (0.42f / Math.Max(1, group.Length - 1));
                    float ny = 0.08f + row * 0.12f;
                    list.Add(new BlueprintPlacement(group[col], ClubZone.PavilionSalon, ShapeFor(kind),
                        row, col, nx, ny, $"{ShortGameCode(kind)}{group[col].Number:00}"));
                }
            }

            // 3. Golden Reel Arcade (2 rows x 10 machines = 20 machines) -> bottom-left gallery [0.05..0.47, 0.58..0.88]
            CasinoTable[] slots = tables.Where(t => t.Game == GameKind.Slots).OrderBy(t => t.Number).ToArray();
            for (int i = 0; i < slots.Length; i++)
            {
                int row = i / 10;
                int col = i % 10;
                float nx = 0.05f + col * (0.42f / 9f);
                float ny = 0.62f + row * 0.18f;
                list.Add(new BlueprintPlacement(slots[i], ClubZone.GoldenReelArcade, BlueprintTableShape.SlotCabinet,
                    row, col, nx, ny, $"机{slots[i].Number:00}"));
            }

            // 4. Five-Stakes Hold'em VIP Rooms (5 alcoves x 2 tables = 10 tables) -> bottom-right suite [0.53..0.95, 0.58..0.88]
            for (int tier = 0; tier < PokerStakes.Levels.Length; tier++)
            {
                PokerStakes stakes = PokerStakes.Levels[tier];
                CasinoTable[] roomTables = tables.Where(t => t.Stakes == stakes).OrderBy(t => t.Number).ToArray();
                for (int j = 0; j < roomTables.Length; j++)
                {
                    float nx = 0.54f + tier * 0.10f;
                    float ny = 0.62f + j * 0.18f;
                    string prefix = stakes.Name.Substring(0, 2);
                    list.Add(new BlueprintPlacement(roomTables[j], ClubZone.HoldemRooms, BlueprintTableShape.PokerOval,
                        tier, j, nx, ny, $"{prefix}{roomTables[j].Number}"));
                }
            }

            return list.AsReadOnly();
        }

        internal static string ShortGameCode(GameKind kind) => kind switch
        {
            GameKind.Baccarat => "百",
            GameKind.Blackjack => "廿",
            GameKind.SicBo => "骰",
            GameKind.Roulette => "轮",
            GameKind.Craps => "花",
            GameKind.StudPoker => "梭",
            GameKind.FanTan => "番",
            GameKind.CasinoWar => "战",
            GameKind.Slots => "机",
            GameKind.Holdem => "德",
            _ => "桌"
        };
    }
}
