using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    /// <summary>
    /// Miniature top-down architectural table/slot node drawn with UI Toolkit Painter2D.
    /// Reflects real-time seat occupancy pips, active reveal shimmer, unclaimed winnings, and queue badges.
    /// </summary>
    internal sealed class BlueprintTableNode : Button
    {
        private readonly CasinoTable table;
        private readonly BlueprintTableShape shape;
        private readonly Label codeLabel;
        private readonly Label queueBadge;

        private int occupiedSeats = -1;
        private bool isBusy;
        private bool bettingOpen;
        private bool isSelected;
        private bool isBookedOrSeated;
        private bool hasUnclaimed;
        private int queueCount = -1;

        public BlueprintTableNode(BlueprintPlacement placement, Action onClick) : base(onClick)
        {
            table = placement.Table;
            shape = placement.Shape;
            name = "floor-table-" + table.Id;
            AddToClassList("blueprint-node");
            if (shape == BlueprintTableShape.SlotCabinet)
                AddToClassList("blueprint-node-slot");
            else if (shape == BlueprintTableShape.PokerOval)
                AddToClassList("blueprint-node-poker");

            codeLabel = new Label(placement.ShortBadge) { pickingMode = PickingMode.Ignore, enableRichText = false };
            codeLabel.AddToClassList("blueprint-node-code");
            Add(codeLabel);

            queueBadge = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
            queueBadge.AddToClassList("blueprint-node-queue");
            queueBadge.style.display = DisplayStyle.None;
            Add(queueBadge);

            generateVisualContent += DrawTable;
        }

        public void SyncState(int guests, bool busy, bool openBetting, bool selected, bool bookedOrSeated, bool unclaimed, int pitQueue, bool showQueueOnNode)
        {
            int shownQueue = showQueueOnNode ? pitQueue : 0;
            if (occupiedSeats == guests && isBusy == busy && bettingOpen == openBetting &&
                isSelected == selected && isBookedOrSeated == bookedOrSeated &&
                hasUnclaimed == unclaimed && queueCount == shownQueue)
            {
                return;
            }

            occupiedSeats = guests;
            isBusy = busy;
            bettingOpen = openBetting;
            isSelected = selected;
            isBookedOrSeated = bookedOrSeated;
            hasUnclaimed = unclaimed;
            queueCount = shownQueue;

            EnableInClassList("choice-selected", selected);
            EnableInClassList("blueprint-node-revealing", busy && !openBetting);
            EnableInClassList("blueprint-node-betting", openBetting);

            if (shownQueue > 0)
            {
                queueBadge.text = $"排{shownQueue}";
                queueBadge.style.display = DisplayStyle.Flex;
            }
            else
            {
                queueBadge.style.display = DisplayStyle.None;
            }

            string stakesNote = table.Stakes != null ? $" · 盲注 {table.Stakes.SmallBlind}/{table.Stakes.BigBlind}" : $" · 最低 {table.Minimum} QM";
            tooltip = $"{table.Name}{stakesNote}\n{table.Status} · 在座 {guests}/{table.Capacity} 席" +
                      (unclaimed ? $"\n待领赢款 {table.UnclaimedProfit:#,0.##} QM" : string.Empty);

            MarkDirtyRepaint();
        }

        private void DrawTable(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            if (r.width < 12f || r.height < 12f)
                return;

            Painter2D p = mgc.painter2D;
            float w = r.width;
            float h = r.height;
            float cx = w * 0.5f;
            float cy = h * 0.46f;

            // 1. Active reveal / open-betting ambient halo
            if (isBusy && !bettingOpen)
            {
                p.strokeColor = new Color32(242, 208, 134, 155);
                p.lineWidth = 2.0f;
                VectorPlayingCard.DrawRoundedRect(p, 1.5f, 1.5f, w - 3f, h - 3f, 6f);
                p.Stroke();
            }
            else if (bettingOpen)
            {
                p.strokeColor = new Color32(108, 208, 152, 130);
                p.lineWidth = 1.5f;
                VectorPlayingCard.DrawRoundedRect(p, 1.5f, 1.5f, w - 3f, h - 3f, 6f);
                p.Stroke();
            }

            // 2. Selected architectural corner reticle
            if (isSelected)
            {
                p.strokeColor = new Color32(248, 222, 162, 255);
                p.lineWidth = 1.8f;
                VectorPlayingCard.DrawRoundedRect(p, 0.8f, 0.8f, w - 1.6f, h - 1.6f, 6f);
                p.Stroke();
            }

            // 3. Top-down miniature table geometry
            Color32 brassRail = isSelected
                ? new Color32(236, 198, 126, 255)
                : new Color32(172, 136, 78, 235);
            Color32 feltColor = shape switch
            {
                BlueprintTableShape.PokerOval => new Color32(22, 68, 52, 255),
                BlueprintTableShape.SlotCabinet => new Color32(84, 30, 36, 255),
                BlueprintTableShape.OctagonFanTan => new Color32(26, 66, 56, 255),
                BlueprintTableShape.RouletteWheelTable => new Color32(24, 62, 46, 255),
                _ => new Color32(20, 60, 46, 255)
            };
            if (isBusy && !bettingOpen)
                feltColor = new Color32((byte)Math.Min(255, feltColor.r + 22), (byte)Math.Min(255, feltColor.g + 24), (byte)Math.Min(255, feltColor.b + 14), 255);

            switch (shape)
            {
                case BlueprintTableShape.SlotCabinet:
                    float cabW = w * 0.68f;
                    float cabH = h * 0.56f;
                    p.fillColor = feltColor;
                    p.strokeColor = brassRail;
                    p.lineWidth = 1.2f;
                    VectorPlayingCard.DrawRoundedRect(p, cx - cabW * 0.5f, 4f, cabW, cabH, 3f);
                    p.Fill();
                    p.Stroke();

                    // Three tinyivory reel strips
                    p.fillColor = new Color32(240, 228, 202, 225);
                    float rw = (cabW - 6f) / 3f;
                    for (int rl = 0; rl < 3; rl++)
                    {
                        VectorPlayingCard.DrawRoundedRect(p, cx - cabW * 0.5f + 2.2f + rl * (rw + 0.8f), 6.5f, rw - 0.6f, cabH * 0.42f, 1f);
                        p.Fill();
                    }
                    break;

                case BlueprintTableShape.RouletteWheelTable:
                    float tw = w * 0.76f;
                    float th = h * 0.52f;
                    p.fillColor = feltColor;
                    p.strokeColor = brassRail;
                    p.lineWidth = 1.2f;
                    VectorPlayingCard.DrawRoundedRect(p, cx - tw * 0.5f, cy - th * 0.5f, tw, th, 4f);
                    p.Fill();
                    p.Stroke();

                    p.fillColor = new Color32(126, 44, 46, 255);
                    p.BeginPath();
                    p.Arc(new Vector2(cx - tw * 0.22f, cy), Mathf.Min(tw, th) * 0.30f, 0f, 360f);
                    p.Fill();
                    p.Stroke();
                    break;

                case BlueprintTableShape.OctagonFanTan:
                    float rad = Mathf.Min(w * 0.36f, h * 0.28f);
                    p.fillColor = feltColor;
                    p.strokeColor = brassRail;
                    p.lineWidth = 1.2f;
                    p.BeginPath();
                    for (int k = 0; k < 8; k++)
                    {
                        float a = (k * 45f + 22.5f) * Mathf.Deg2Rad;
                        Vector2 pt = new Vector2(cx + Mathf.Cos(a) * rad * 1.18f, cy + Mathf.Sin(a) * rad);
                        if (k == 0) p.MoveTo(pt); else p.LineTo(pt);
                    }
                    p.ClosePath();
                    p.Fill();
                    p.Stroke();
                    break;

                case BlueprintTableShape.SemiCirclePit:
                    float pw = w * 0.76f;
                    float ph = h * 0.50f;
                    p.fillColor = feltColor;
                    p.strokeColor = brassRail;
                    p.lineWidth = 1.2f;
                    VectorPlayingCard.DrawRoundedRect(p, cx - pw * 0.5f, cy - ph * 0.48f, pw, ph, ph * 0.48f);
                    p.Fill();
                    p.Stroke();
                    break;

                default:
                    float ow = w * 0.78f;
                    float oh = h * 0.50f;
                    p.fillColor = feltColor;
                    p.strokeColor = brassRail;
                    p.lineWidth = 1.3f;
                    VectorPlayingCard.DrawRoundedRect(p, cx - ow * 0.5f, cy - oh * 0.5f, ow, oh, oh * 0.5f);
                    p.Fill();
                    p.Stroke();
                    break;
            }

            // 4. Seat occupancy light dots along bottom arc/row
            int cap = Math.Max(1, table.Capacity);
            float dotY = h - 5.5f;
            float spanX = Mathf.Min(w - 10f, (cap - 1) * 7.2f);
            float startX = cx - spanX * 0.5f;
            for (int s = 0; s < cap; s++)
            {
                float dx = cap == 1 ? cx : startX + s * (spanX / (cap - 1));
                bool isPlayerDot = isBookedOrSeated && s == 0;
                bool litGuest = s < occupiedSeats || isPlayerDot;
                p.fillColor = isPlayerDot
                    ? new Color32(118, 242, 178, 255)
                    : litGuest
                        ? new Color32(246, 214, 142, 255)
                        : new Color32(42, 68, 56, 210);
                p.BeginPath();
                p.Arc(new Vector2(dx, dotY), litGuest ? 2.4f : 1.9f, 0f, 360f);
                p.Fill();
            }

            // 5. Unclaimed winnings beacon (top-left gold diamond)
            if (hasUnclaimed)
            {
                p.fillColor = new Color32(255, 218, 118, 255);
                p.BeginPath();
                p.MoveTo(new Vector2(6f, 3f));
                p.LineTo(new Vector2(9.5f, 6.5f));
                p.LineTo(new Vector2(6f, 10f));
                p.LineTo(new Vector2(2.5f, 6.5f));
                p.ClosePath();
                p.Fill();
            }
        }
    }

    public sealed partial class CasinoView
    {
        private readonly Dictionary<CasinoTable, BlueprintTableNode> floorMapNodes = new Dictionary<CasinoTable, BlueprintTableNode>();
        private readonly Dictionary<GameKind, Label> floorPitQueueBadges = new Dictionary<GameKind, Label>();
        private readonly Dictionary<GameKind, Button> floorGameButtons = new Dictionary<GameKind, Button>();
        private readonly Dictionary<CasinoPatron, Label> patronLocations = new Dictionary<CasinoPatron, Label>();
        private Label floorPageSubtitle;
        private Label floorWatchName;
        private Label floorWatchMeta;
        private VisualElement floorScene;
        private RoadmapWidget floorRoadmap;
        private Label floorSeatStatus;
        private Button floorJoin;
        private Button floorCancel;
        private VisualElement floorRosterHost;
        private CasinoTable lastWatchedTable;
        private int observedRevision;
        private int lastFloorPatronCount = -1;
        private VisualElement announcement;
        private Label announcementText;
        private Label tableClock;

        private void ResetFloorReferences()
        {
            floorMapNodes.Clear();
            floorPitQueueBadges.Clear();
            floorGameButtons.Clear();
            patronLocations.Clear();
            floorPageSubtitle = null;
            floorWatchName = null;
            floorWatchMeta = null;
            floorScene = null;
            floorRoadmap = null;
            floorSeatStatus = null;
            floorJoin = null;
            floorCancel = null;
            floorRosterHost = null;
            lastWatchedTable = null;
            observedRevision = -1;
            lastFloorPatronCount = -1;
        }

        private void BuildFloor(VisualElement page)
        {
            var heading = Heading("赌场现场 · 俱乐部平面导览",
                $"{controller.Floor.Tables.Count} 张桌与机器（四区俯视导览） · {controller.Floor.Patrons.Count} 名在场赌客",
                "CLUB FLOOR BLUEPRINT");
            floorPageSubtitle = heading.Q<Label>(className: "page-subtitle");
            page.Add(heading);

            var topBar = Box("floor-top-bar");
            var games = Box("floor-tabs");
            floorGameButtons.Clear();
            foreach (var group in controller.Floor.Tables.GroupBy(table => table.Game))
            {
                GameKind kind = group.Key;
                var filter = Btn(CasinoFloor.GameName(kind), () =>
                {
                    CasinoTable target = controller.Floor.Tables.Where(table => table.Game == kind)
                        .OrderByDescending(table => table.UnclaimedProfit > 0)
                        .ThenByDescending(table => table.Stakes == null || table.Stakes.Admits(controller.Balance + table.UnclaimedProfit))
                        .ThenByDescending(table => table.IsBusy).ThenByDescending(table => table.Guests.Count).First();
                    controller.ObserveTable(target);
                }, "floor-tab", "floor-game-" + kind.ToString().ToLowerInvariant());
                floorGameButtons[kind] = filter;
                games.Add(filter);
            }
            topBar.Add(games);

            var legend = Box("blueprint-legend");
            legend.Add(Txt("● 在座赌客", "legend-item legend-guest"));
            legend.Add(Txt("● 空席", "legend-item legend-empty"));
            legend.Add(Txt("◈ 开奖/进行中微光", "legend-item legend-reveal"));
            legend.Add(Txt("排N 满座排队", "legend-item legend-queue"));
            topBar.Add(legend);
            page.Add(topBar);

            var layout = Box("floor-layout");
            var blueprintMap = BuildClubBlueprintMap();
            layout.Add(blueprintMap);

            var watch = Box("floor-watch");
            var title = Box("floor-watch-top");
            floorWatchName = Txt(string.Empty, "play-title");
            floorWatchMeta = Txt(string.Empty, "floor-muted");
            title.Add(floorWatchName);
            title.Add(floorWatchMeta);
            floorSeatStatus = Txt(string.Empty, "floor-seat-status");
            title.Add(floorSeatStatus);
            var actions = Box("floor-actions");
            floorJoin = Btn("进入牌桌", controller.JoinObservedTable, "button-primary", "floor-join");
            actions.Add(floorJoin);
            floorCancel = Btn("取消预约", controller.CancelReservation, "button-secondary", "floor-cancel");
            actions.Add(floorCancel);
            title.Add(actions);
            watch.Add(title);

            floorScene = Box("floor-scene");
            watch.Add(floorScene);

            var roadmapWrap = Box("floor-roadmap-wrap");
            floorRoadmap = new RoadmapWidget();
            roadmapWrap.Add(floorRoadmap);
            watch.Add(roadmapWrap);

            layout.Add(watch);
            page.Add(layout);

            page.Add(Txt("场内赌客与性格画像", "section-title floor-guests-title"));
            floorRosterHost = Box("floor-guests");
            page.Add(floorRosterHost);

            RefreshFloorPage();
        }

        private VisualElement BuildClubBlueprintMap()
        {
            floorMapNodes.Clear();
            floorPitQueueBadges.Clear();
            IReadOnlyList<BlueprintPlacement> placements = FloorBlueprint.BuildPlacements(controller.Floor.Tables);

            var map = Box("floor-blueprint-map");
            map.name = "floor-blueprint-map";

            var upperRow = Box("blueprint-wings-row");
            upperRow.Add(BuildPitWing(ClubZone.MainConcourse, placements,
                new[] { GameKind.Baccarat, GameKind.Roulette, GameKind.Blackjack, GameKind.SicBo }));
            upperRow.Add(BuildPitWing(ClubZone.PavilionSalon, placements,
                new[] { GameKind.FanTan, GameKind.Craps, GameKind.StudPoker, GameKind.CasinoWar }));
            map.Add(upperRow);

            var walkway = Box("blueprint-promenade");
            walkway.Add(Txt("═══  澳门雅局中央黄铜长廊 · GRAND PROMENADE  ═══", "blueprint-promenade-label"));
            map.Add(walkway);

            var lowerRow = Box("blueprint-wings-row");
            lowerRow.Add(BuildSlotsArcadeWing(placements));
            lowerRow.Add(BuildHoldemVipWing(placements));
            map.Add(lowerRow);

            return map;
        }

        private VisualElement BuildPitWing(ClubZone zone, IReadOnlyList<BlueprintPlacement> placements, GameKind[] gamesOrder)
        {
            ClubZoneDescriptor desc = FloorBlueprint.Describe(zone);
            var wing = Box("blueprint-wing");
            wing.name = "floor-zone-" + zone.ToString().ToLowerInvariant();

            var header = Box("blueprint-wing-header");
            var left = Box("blueprint-wing-titles");
            left.Add(Txt(desc.Title, "blueprint-wing-title"));
            left.Add(Txt(desc.English, "blueprint-wing-en"));
            header.Add(left);
            wing.Add(header);

            foreach (GameKind kind in gamesOrder)
            {
                var pitRow = Box("blueprint-pit-row");
                var pitMeta = Box("blueprint-pit-meta");
                pitMeta.Add(Txt(CasinoFloor.GameName(kind), "blueprint-pit-name"));
                var qBadge = Txt(string.Empty, "blueprint-pit-queue");
                qBadge.style.display = DisplayStyle.None;
                floorPitQueueBadges[kind] = qBadge;
                pitMeta.Add(qBadge);
                pitRow.Add(pitMeta);

                var nodesRow = Box("blueprint-nodes-strip");
                foreach (BlueprintPlacement pl in placements.Where(p => p.Zone == zone && p.Table.Game == kind))
                {
                    CasinoTable target = pl.Table;
                    var node = new BlueprintTableNode(pl, () => controller.ObserveTable(target, inspectBlueprint: true));
                    floorMapNodes[target] = node;
                    nodesRow.Add(node);
                }
                pitRow.Add(nodesRow);
                wing.Add(pitRow);
            }

            return wing;
        }

        private VisualElement BuildSlotsArcadeWing(IReadOnlyList<BlueprintPlacement> placements)
        {
            ClubZoneDescriptor desc = FloorBlueprint.Describe(ClubZone.GoldenReelArcade);
            var wing = Box("blueprint-wing blueprint-wing-slots");
            wing.name = "floor-zone-goldenreelarcade";

            var header = Box("blueprint-wing-header");
            var left = Box("blueprint-wing-titles");
            left.Add(Txt(desc.Title, "blueprint-wing-title"));
            left.Add(Txt("20 台经典三轴老虎机", "blueprint-wing-en"));
            header.Add(left);

            var qBadge = Txt(string.Empty, "blueprint-pit-queue");
            qBadge.style.display = DisplayStyle.None;
            floorPitQueueBadges[GameKind.Slots] = qBadge;
            header.Add(qBadge);
            wing.Add(header);

            var slotPlacements = placements.Where(p => p.Zone == ClubZone.GoldenReelArcade).ToArray();
            for (int row = 0; row < 2; row++)
            {
                var bankRow = Box("blueprint-slot-bank");
                for (int col = 0; col < 10; col++)
                {
                    int idx = row * 10 + col;
                    if (idx >= slotPlacements.Length)
                        break;
                    BlueprintPlacement pl = slotPlacements[idx];
                    CasinoTable target = pl.Table;
                    var node = new BlueprintTableNode(pl, () => controller.ObserveTable(target, inspectBlueprint: true));
                    floorMapNodes[target] = node;
                    bankRow.Add(node);
                }
                wing.Add(bankRow);
            }

            return wing;
        }

        private VisualElement BuildHoldemVipWing(IReadOnlyList<BlueprintPlacement> placements)
        {
            ClubZoneDescriptor desc = FloorBlueprint.Describe(ClubZone.HoldemRooms);
            var wing = Box("blueprint-wing blueprint-wing-poker");
            wing.name = "floor-zone-holdemrooms";

            var header = Box("blueprint-wing-header");
            var left = Box("blueprint-wing-titles");
            left.Add(Txt(desc.Title, "blueprint-wing-title"));
            left.Add(Txt("五档无限注包厢（10 桌）", "blueprint-wing-en"));
            header.Add(left);

            var qBadge = Txt(string.Empty, "blueprint-pit-queue");
            qBadge.style.display = DisplayStyle.None;
            floorPitQueueBadges[GameKind.Holdem] = qBadge;
            header.Add(qBadge);
            wing.Add(header);

            var suitesGrid = Box("blueprint-poker-suites");
            for (int tier = 0; tier < PokerStakes.Levels.Length; tier++)
            {
                PokerStakes stakes = PokerStakes.Levels[tier];
                var alcove = Box("blueprint-poker-alcove");
                alcove.Add(Txt(stakes.Name, "blueprint-alcove-title"));
                alcove.Add(Txt($"{stakes.SmallBlind}/{stakes.BigBlind}", "blueprint-alcove-blinds"));
                var pair = Box("blueprint-alcove-tables");
                foreach (BlueprintPlacement pl in placements.Where(p => p.Zone == ClubZone.HoldemRooms && p.Table.Stakes == stakes))
                {
                    CasinoTable target = pl.Table;
                    var node = new BlueprintTableNode(pl, () => controller.ObserveTable(target, inspectBlueprint: true));
                    floorMapNodes[target] = node;
                    pair.Add(node);
                }
                alcove.Add(pair);
                suitesGrid.Add(alcove);
            }
            wing.Add(suitesGrid);
            return wing;
        }

        private void RefreshFloorPage()
        {
            if (floorScene == null)
                return;

            CasinoTable selected = controller.ObservedTable;
            if (floorPageSubtitle != null)
                floorPageSubtitle.text = $"{controller.Floor.Tables.Count} 张桌与机器（四区俯视导览） · {controller.Floor.Patrons.Count} 名在场赌客";

            foreach (var kv in floorGameButtons)
                kv.Value.EnableInClassList("choice-selected", kv.Key == selected.Game);

            if (lastWatchedTable != selected)
            {
                lastWatchedTable = selected;
                observedRevision = -1;
                floorWatchName.text = selected.Name;
                ClubZone zone = FloorBlueprint.ZoneFor(selected.Game);
                string zoneTitle = FloorBlueprint.Describe(zone).Title;
                floorWatchMeta.text = selected.Stakes != null
                    ? $"{zoneTitle} · 入场余额 {selected.Stakes.Range} QM 币 · 以全部余额游玩"
                    : $"{zoneTitle} · 最低 {selected.Minimum:N0} QM 币 · {selected.Capacity} 席";
            }

            if (lastFloorPatronCount != controller.Floor.Patrons.Count && floorRosterHost != null)
            {
                lastFloorPatronCount = controller.Floor.Patrons.Count;
                floorRosterHost.Clear();
                patronLocations.Clear();
                if (controller.Floor.Patrons.Count == 0)
                    floorRosterHost.Add(Txt("当前场内无常驻赌客", "floor-muted"));
                foreach (CasinoPatron guest in controller.Floor.Patrons)
                {
                    CasinoPatron targetGuest = guest;
                    var card = Btn(string.Empty, () =>
                    {
                        if (targetGuest.Table != null)
                            controller.ObserveTable(targetGuest.Table);
                    }, "floor-guest");
                    card.tooltip = targetGuest.PersonaSummary;
                    card.Add(Avatar(guest.Number.ToString("00")));
                    var copy = Box("floor-guest-copy");
                    var nameRow = Box("patron-name-row");
                    nameRow.pickingMode = PickingMode.Ignore;
                    nameRow.Add(Txt(guest.Name, "floor-guest-name"));
                    nameRow.Add(Txt(guest.PersonaLabel, "patron-persona-tag"));
                    copy.Add(nameRow);
                    var location = Txt(string.Empty, "floor-muted");
                    copy.Add(location);
                    card.Add(copy);
                    floorRosterHost.Add(card);
                    patronLocations[guest] = location;
                }
            }

            UpdateFloor();
        }

        private void UpdateFloor()
        {
            if (lastPage != CasinoPage.Floor || floorScene == null)
                return;

            CasinoFloor floor = controller.Floor;
            CasinoTable selected = controller.ObservedTable;

            foreach (var qEntry in floorPitQueueBadges)
            {
                int qLen = floor.QueueLength(qEntry.Key);
                qEntry.Value.style.display = qLen > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (qLen > 0)
                    qEntry.Value.text = $"排队 {qLen}";
            }

            foreach (var kv in floorMapNodes)
            {
                CasinoTable t = kv.Key;
                int qLen = floor.QueueLength(t.Game);
                bool showNodeQueue = qLen > 0 && t.Number == 1;
                kv.Value.SyncState(
                    t.Guests.Count,
                    t.IsBusy,
                    t.BettingOpen,
                    t == selected,
                    controller.RequestedTable == t || controller.SeatedTable == t,
                    t.UnclaimedProfit > 0,
                    qLen,
                    showNodeQueue);
            }

            foreach (var item in patronLocations)
                item.Value.text = PatronPlace(item.Key);

            bool booked = controller.RequestedTable == selected;
            floorJoin.SetEnabled(!booked && controller.CanQueueSeat);
            floorCancel.style.display = controller.RequestedTable != null ? DisplayStyle.Flex : DisplayStyle.None;
            floorSeatStatus.text = booked ? "本局结束后自动进入" :
                selected.UnclaimedProfit > 0 ? $"待领赢款 {CoinAmount(selected.UnclaimedProfit)}" :
                !controller.CanQueueSeat ? (selected.Stakes != null
                    ? $"请等上一手结算，或确认余额在 {selected.Stakes.Range} QM 之间"
                    : "请等上一手结算") :
                selected.Status + $" · 在座 {selected.Guests.Count}/{selected.Capacity} 席 · 可旁观或入座";

            floorRoadmap?.Refresh(selected);

            if (observedRevision == selected.Revision)
                return;
            observedRevision = selected.Revision;
            floorScene.Clear();
            BuildTableScene(floorScene, selected);
        }

        private void UpdateLive()
        {
            if (root.style.display.value == DisplayStyle.None)
                return;
            RefreshHeader();
            if (lastPage == CasinoPage.Floor)
                RefreshFloorPage();
            UpdateTableClock();
            if (IsTablePage(lastPage) && controller.SeatedTable != null)
            {
                RefreshFeltOverlays(lastPage);
                tableRoadmap?.Refresh(controller.SeatedTable);
            }
            if (lastPage == CasinoPage.Focus)
                UpdateFocus();
            if (lastPage == CasinoPage.Achievements)
                RefreshAchievements();
        }

        private void UpdateTableClock()
        {
            if (tableClock == null || controller.SeatedTable == null)
                return;
            CasinoTable table = controller.SeatedTable;
            double now = controller.FloorTime;
            string Seconds(double deadline) => $"{Math.Max(0, Math.Ceiling(deadline - now)):N0} 秒";
            if (table.IsCommunal)
            {
                tableClock.text = table.BettingOpen ? "下注截止还剩 " + Seconds(table.BettingClosesAt) :
                    table.IsBusy ? "已停止下注 · 等待本局结果" : "下一局下注即将开放";
            }
            else if (table.Poker != null)
            {
                tableClock.text = table.Poker.InProgress ?
                    table.Poker.Round.Turn == 0 ? "你的行动时间还剩 " + Seconds(table.Poker.PlayerDeadline) : "牌局进行中" :
                    controller.AwaitingNextPokerHand ? "本局已结算 · 请选择是否开始下一手" :
                    $"正在组桌 · {table.Guests.Count + 1}/5 人";
            }
            else
            {
                tableClock.text = controller.HasPendingRound ? "下一次掷骰还有 " + Seconds(controller.SoloActionAt) : string.Empty;
            }
        }

        private void BuildUnclaimed(VisualElement body)
        {
            CasinoTable[] winnings = controller.Floor.Tables.Where(table => table.UnclaimedProfit > 0).ToArray();
            if (winnings.Length == 0)
                return;
            var panel = Box("focus-summary");
            panel.Add(Txt($"待领赢款 · {CoinAmount(winnings.Sum(table => table.UnclaimedProfit))}", "play-title"));
            foreach (CasinoTable table in winnings)
                panel.Add(Btn($"{table.Name}  ·  {CoinAmount(table.UnclaimedProfit)}  ›",
                    () => controller.ObserveTable(table), "floor-tab"));
            body.Add(panel);
        }

        private static VisualElement Avatar(string text)
        {
            var avatar = Box("patron-avatar");
            avatar.Add(Txt(text, "patron-number"));
            return avatar;
        }

        private void BuildTableScene(VisualElement scene, CasinoTable table)
        {
            var seats = Box("floor-seats");
            HoldemRound poker = table.Poker?.Round;
            if (poker != null && (table.IsBusy || table.Guests.Count > 0))
            {
                for (int index = 0; index < poker.Seats.Count; index++)
                {
                    HoldemRound.Seat seat = poker.Seats[index];
                    CasinoPatron guest = table.Guests.FirstOrDefault(candidate => candidate.Name == seat.Name);
                    var tile = Box("floor-seat");
                    tile.EnableInClassList("choice-selected", poker.Turn == index);
                    tile.Add(Avatar(guest?.Number.ToString("00") ?? (seat.Name == "你" ? "你" : "–")));
                    tile.Add(Txt(seat.Name, "floor-guest-name"));
                    if (guest != null)
                        tile.Add(Txt(guest.PersonaLabel, "patron-persona-tag"));
                    tile.Add(Txt(HoldemSeatStatus(poker, index), "floor-muted"));
                    tile.Add(Txt(PokerAmount(seat.Chips), "floor-muted"));
                    if (!seat.Folded)
                    {
                        var cards = Box("poker-cards floor-hand");
                        foreach (Card hole in seat.Hole)
                            cards.Add(poker.Showdown ? FaceCard(hole) : BackCard());
                        tile.Add(cards);
                    }
                    seats.Add(tile);
                }
            }
            else
            {
                foreach (CasinoPatron guest in table.Guests)
                {
                    var tile = Box("floor-seat");
                    tile.Add(Avatar(guest.Number.ToString("00")));
                    tile.Add(Txt(guest.Name, "floor-guest-name"));
                    tile.Add(Txt(guest.PersonaLabel, "patron-persona-tag"));
                    tile.Add(Txt(table.Stakes == null ? "在座" : PokerAmount(guest.PokerChips), "floor-muted"));
                    seats.Add(tile);
                }
            }
            if (seats.childCount > 0)
                scene.Add(seats);

            if (poker != null)
            {
                scene.Add(Txt($"{HoldemTable.StreetName(poker.Street)} · 底池 {PokerAmount(poker.Pot)}", "floor-focus-text"));
                scene.Add(WatchCards(poker.Board, 5));
            }
            else
            {
                switch (table.PublicRound)
                {
                    case BaccaratRound baccarat:
                        var hands = Box("hands");
                        hands.Add(BuildHand("闲", baccarat.PlayerCards, baccarat.PlayerScore, 0, baccarat.Winner == BaccaratBet.Player));
                        hands.Add(BuildHand("庄", baccarat.BankerCards, baccarat.BankerScore, 0, baccarat.Winner == BaccaratBet.Banker));
                        scene.Add(hands);
                        break;
                    case BlackjackRound blackjack:
                        scene.Add(Txt(blackjack.IsFinished ? "庄家摊牌" : "庄家明牌", "floor-focus-text"));
                        scene.Add(WatchCards(blackjack.DealerCards, 2));
                        break;
                    case SicBoRound dice:
                        var group = Box("dice-row");
                        foreach (int face in dice.Dice)
                            group.Add(BuildDie(face));
                        scene.Add(group);
                        break;
                    case RouletteRound wheel:
                        scene.Add(Txt($"落点 {wheel.Number} · {(wheel.Number == 0 ? "绿" : wheel.IsRed ? "红" : "黑")}", "floor-focus-text"));
                        break;
                    case SlotRound slot:
                        ShowSlots(scene, slot, null);
                        break;
                    case AdditionalRound extra:
                        if (extra.PlayerCards.Count > 0)
                            scene.Add(WatchCards(extra.PlayerCards, extra.PlayerCards.Count));
                        else
                            scene.Add(Txt(extra.Heading, "floor-focus-text"));
                        break;
                    default:
                        scene.Add(Txt(table.Guests.Count == 0 ? "暂时空桌" : "等待掷骰、发牌或开机", "floor-focus-text"));
                        break;
                }
            }

            if (table.History.Count == 0)
                return;
            var log = Box("floor-feed");
            log.Add(Txt("桌上动态", "strategy-title"));
            foreach (string line in table.History.Reverse())
                log.Add(Txt(line, "floor-log-line"));
            scene.Add(log);
        }

        private static VisualElement WatchCards(IReadOnlyList<Card> visible, int places)
        {
            var cards = Box("poker-cards floor-board");
            for (int index = 0; index < places; index++)
            {
                if (index < visible.Count)
                    cards.Add(FaceCard(visible[index]));
                else
                {
                    var empty = new VectorPlayingCard();
                    empty.SetEmptySlot();
                    cards.Add(empty);
                }
            }
            return cards;
        }

        private VisualElement BuildAnnouncementBar()
        {
            // Keep the bar permanently mounted below the header so win notices never shift page layout.
            announcement = Box("win-ticker");
            announcement.name = "win-ticker";
            announcement.pickingMode = PickingMode.Ignore;
            announcementText = Txt(string.Empty, "win-ticker-text");
            announcementText.name = "win-ticker-text";
            announcementText.pickingMode = PickingMode.Ignore;
            announcement.Add(announcementText);
            ShowAnnouncement();
            return announcement;
        }

        private void ShowAnnouncement()
        {
            if (announcementText == null)
                return;
            WinNotice notice = controller.Floor.Notice;
            announcementText.text = notice == null
                ? string.Empty
                : $"{notice.Winner}  ·  {notice.Table}  ·  净赢 {CoinAmount(notice.Profit)}";
            announcement?.EnableInClassList("win-ticker-active", notice != null);
        }

        private string PatronPlace(CasinoPatron patron)
        {
            int place = controller.Floor.QueuePosition(patron);
            if (place > 0)
                return $"排队 · {CasinoFloor.GameName(patron.QueuedFor.Value)} 第 {place} 位";
            return patron.Table?.Name ?? "休息区";
        }
    }
}
