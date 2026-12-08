using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    public enum FloorViewMode
    {
        Blueprint = 0,
        List = 1
    }

    /// <summary>
    /// Dual-mode club table node drawn with UI Toolkit Painter2D.
    /// In zoomed hall mode it renders an enlarged, razor-sharp info card (table number, game label,
    /// stakes/blinds, seat ratio, and color-coded status badge). In overview mode it strips dense text
    /// down to a high-contrast short code, zone color accent, status glow, and seat occupancy dots.
    /// </summary>
    internal sealed class BlueprintTableNode : Button
    {
        private readonly CasinoTable table;
        private readonly ClubZone zone;
        private readonly BlueprintTableShape shape;
        private readonly Label overviewCodeLabel;
        private readonly VisualElement zoomedBody;
        private readonly Label titleLabel;
        private readonly Label statusBadge;
        private readonly Label stakesLabel;
        private readonly Label occupancyLabel;
        private readonly Label queueBadge;

        private int occupiedSeats = -1;
        private bool isBusy;
        private bool bettingOpen;
        private bool isSelected;
        private bool isBookedOrSeated;
        private bool hasUnclaimed;
        private int queueCount = -1;
        private bool overviewMode;
        private bool dimmed;
        private bool stateInitialized;

        public CasinoTable Table => table;
        public ClubZone Zone => zone;

        public BlueprintTableNode(BlueprintPlacement placement,
            Action<CasinoTable> onSelect,
            Action<CasinoTable> onQuickSeat,
            Action<CasinoTable> onHoverEnter,
            Action<CasinoTable> onHoverLeave)
        {
            table = placement.Table;
            zone = placement.Zone;
            shape = placement.Shape;
            name = "floor-table-" + table.Id;
            AddToClassList("blueprint-node");
            AddToClassList("blueprint-zone-" + zone.ToString().ToLowerInvariant());
            if (shape == BlueprintTableShape.SlotCabinet)
                AddToClassList("blueprint-node-slot");
            else if (shape == BlueprintTableShape.PokerOval)
                AddToClassList("blueprint-node-poker");

            // Overview-only compact badge (high contrast short code, zero clutter)
            overviewCodeLabel = new Label(placement.ShortBadge)
            {
                pickingMode = PickingMode.Ignore,
                enableRichText = false
            };
            overviewCodeLabel.AddToClassList("blueprint-node-code");
            Add(overviewCodeLabel);

            // Zoomed hall mode enlarged high-legibility content
            zoomedBody = new VisualElement { pickingMode = PickingMode.Ignore };
            zoomedBody.AddToClassList("blueprint-node-zoomed-body");

            var header = new VisualElement { pickingMode = PickingMode.Ignore };
            header.AddToClassList("blueprint-node-header");

            string titleText = table.Stakes != null
                ? $"{table.Stakes.Name.Replace("场", string.Empty)}{table.Number:00} · 德州"
                : table.Game == GameKind.Slots
                    ? $"{table.Number:00} 机 · {FloorBlueprint.ShortGameLabel(table.Game)}"
                    : $"{table.Number:00} 桌 · {FloorBlueprint.ShortGameLabel(table.Game)}";
            titleLabel = new Label(titleText) { pickingMode = PickingMode.Ignore, enableRichText = false };
            titleLabel.AddToClassList("blueprint-node-title");
            header.Add(titleLabel);

            statusBadge = new Label("空席") { pickingMode = PickingMode.Ignore, enableRichText = false };
            statusBadge.AddToClassList("blueprint-node-status");
            header.Add(statusBadge);
            zoomedBody.Add(header);

            string stakesText = table.Stakes != null
                ? $"盲注 {table.Stakes.SmallBlind:N0}/{table.Stakes.BigBlind:N0} · 入场 {table.Stakes.Range}"
                : $"最低 {table.Minimum:N0} QM";
            stakesLabel = new Label(stakesText) { pickingMode = PickingMode.Ignore, enableRichText = false };
            stakesLabel.AddToClassList("blueprint-node-stakes");
            zoomedBody.Add(stakesLabel);

            var footer = new VisualElement { pickingMode = PickingMode.Ignore };
            footer.AddToClassList("blueprint-node-footer");

            occupancyLabel = new Label($"0/{table.Capacity}") { pickingMode = PickingMode.Ignore, enableRichText = false };
            occupancyLabel.AddToClassList("blueprint-node-occupancy");
            footer.Add(occupancyLabel);

            queueBadge = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
            queueBadge.AddToClassList("blueprint-node-queue");
            queueBadge.style.display = DisplayStyle.None;
            footer.Add(queueBadge);

            zoomedBody.Add(footer);
            Add(zoomedBody);

            clicked += () => onSelect?.Invoke(table);
            RegisterCallback<MouseDownEvent>(evt =>
            {
                if (evt.button == 0 && evt.clickCount >= 2)
                    onQuickSeat?.Invoke(table);
            });
            RegisterCallback<PointerEnterEvent>(_ => onHoverEnter?.Invoke(table));
            RegisterCallback<PointerLeaveEvent>(_ => onHoverLeave?.Invoke(table));

            SetOverviewMode(false);
            generateVisualContent += DrawTable;
        }

        public void SetOverviewMode(bool overview)
        {
            overviewMode = overview;
            EnableInClassList("blueprint-node-overview", overview);
            EnableInClassList("blueprint-node-zoomed", !overview);
            overviewCodeLabel.style.display = overview ? DisplayStyle.Flex : DisplayStyle.None;
            zoomedBody.style.display = overview ? DisplayStyle.None : DisplayStyle.Flex;
            MarkDirtyRepaint();
        }

        public void SetDimmed(bool value)
        {
            if (dimmed == value)
                return;
            dimmed = value;
            EnableInClassList("blueprint-node-dimmed", value);
        }

        public void SyncState(int guests, bool busy, bool openBetting, bool selected, bool bookedOrSeated,
            bool unclaimed, int pitQueue, bool showQueueOnNode)
        {
            int shownQueue = showQueueOnNode ? pitQueue : 0;
            if (stateInitialized &&
                occupiedSeats == guests && isBusy == busy && bettingOpen == openBetting &&
                isSelected == selected && isBookedOrSeated == bookedOrSeated &&
                hasUnclaimed == unclaimed && queueCount == shownQueue)
            {
                return;
            }

            stateInitialized = true;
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
            EnableInClassList("blueprint-node-unclaimed", unclaimed);

            string statusText = unclaimed ? "待领赢款"
                : openBetting ? "下注中"
                : busy ? (table.Poker != null ? "对局中" : "开牌中")
                : guests > 0 ? "候局" : "空席";
            statusBadge.text = statusText;
            statusBadge.EnableInClassList("node-status-unclaimed", unclaimed);
            statusBadge.EnableInClassList("node-status-betting", !unclaimed && openBetting);
            statusBadge.EnableInClassList("node-status-revealing", !unclaimed && !openBetting && busy);
            statusBadge.EnableInClassList("node-status-idle", !unclaimed && !openBetting && !busy);

            string seatPrefix = bookedOrSeated ? "已预约 " : "在座 ";
            occupancyLabel.text = $"{seatPrefix}{guests}/{table.Capacity}";
            occupancyLabel.EnableInClassList("node-occupancy-player", bookedOrSeated);
            occupancyLabel.EnableInClassList("node-occupancy-full", !bookedOrSeated && guests >= table.Capacity);

            if (shownQueue > 0)
            {
                queueBadge.text = $"排{shownQueue}";
                queueBadge.style.display = DisplayStyle.Flex;
            }
            else
            {
                queueBadge.style.display = DisplayStyle.None;
            }

            string stakesNote = table.Stakes != null
                ? $" · 盲注 {table.Stakes.SmallBlind:N0}/{table.Stakes.BigBlind:N0}"
                : $" · 最低 {table.Minimum:N0} QM";
            tooltip = $"{table.Name}{stakesNote}\n{statusText} · 在座 {guests}/{table.Capacity} 席" +
                      (unclaimed ? $"\n待领赢款 {table.UnclaimedProfit:#,0.##} QM" : string.Empty) +
                      (pitQueue > 0 ? $"\n当前排队 {pitQueue} 人" : string.Empty);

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

            if (overviewMode)
            {
                DrawOverviewNode(p, w, h);
                return;
            }

            DrawZoomedNode(p, r);
        }

        private void DrawZoomedNode(Painter2D p, Rect content)
        {
            // Left vertical status accent stripe for immediate scanning
            Color32 accent = hasUnclaimed
                ? new Color32(255, 208, 92, 255)
                : bettingOpen
                    ? new Color32(76, 208, 138, 255)
                    : isBusy
                        ? new Color32(236, 184, 86, 255)
                        : ZoneAccentColor(zone);
            p.fillColor = accent;
            VectorPlayingCard.DrawRoundedRect(p, 1f, 3f, 4f, layout.height - 6f, 2f);
            p.Fill();

            // Subtle miniature felt silhouette watermark on right-bottom
            float miniW = Mathf.Min(42f, content.width * 0.24f);
            float miniH = Mathf.Min(20f, content.height * 0.24f);
            float mx = content.xMax - miniW - 10f;
            float my = content.yMax - miniH - 12f;
            p.fillColor = new Color32(24, 62, 48, 85);
            p.strokeColor = new Color32(180, 146, 86, 95);
            p.lineWidth = 1f;
            VectorPlayingCard.DrawRoundedRect(p, mx, my, miniW, miniH, shape == BlueprintTableShape.SlotCabinet ? 3f : miniH * 0.45f);
            p.Fill();
            p.Stroke();

            // Crisp seat occupancy pips along bottom-right
            int cap = Math.Max(1, table.Capacity);
            float dotY = content.yMax - 6f;
            float step = Mathf.Min(9f, (content.width * 0.42f) / cap);
            float startX = content.xMax - 10f - (cap - 1) * step;
            for (int s = 0; s < cap; s++)
            {
                float dx = startX + s * step;
                bool isPlayerDot = isBookedOrSeated && s == 0;
                bool litGuest = s < occupiedSeats || isPlayerDot;
                p.fillColor = isPlayerDot
                    ? new Color32(118, 242, 178, 255)
                    : litGuest
                        ? new Color32(246, 214, 142, 255)
                        : new Color32(46, 74, 60, 220);
                p.BeginPath();
                p.Arc(new Vector2(dx, dotY), litGuest ? 3.0f : 2.3f, 0f, 360f);
                p.Fill();
            }
        }

        private void DrawOverviewNode(Painter2D p, float w, float h)
        {
            float cx = w * 0.5f;

            // Zone color block background fill
            Color32 blockBg = ZoneBlockColor(zone);
            if (hasUnclaimed)
                blockBg = new Color32(84, 64, 22, 255);
            else if (bettingOpen)
                blockBg = new Color32(22, 74, 52, 255);
            else if (isBusy)
                blockBg = new Color32(72, 54, 24, 255);

            p.fillColor = blockBg;
            VectorPlayingCard.DrawRoundedRect(p, 1.5f, 1.5f, w - 3f, h - 3f, 4f);
            p.Fill();

            // High-contrast status / selection border
            Color32 border = isSelected
                ? new Color32(252, 226, 156, 255)
                : hasUnclaimed
                    ? new Color32(255, 214, 102, 240)
                    : bettingOpen
                        ? new Color32(98, 216, 152, 210)
                        : isBusy
                            ? new Color32(238, 194, 108, 200)
                            : ZoneAccentColor(zone);
            p.strokeColor = border;
            p.lineWidth = isSelected ? 2.0f : 1.3f;
            VectorPlayingCard.DrawRoundedRect(p, 1.2f, 1.2f, w - 2.4f, h - 2.4f, 4f);
            p.Stroke();

            // Clean seat dots at bottom edge
            int cap = Math.Max(1, table.Capacity);
            float dotY = h - 5.2f;
            float spanX = Mathf.Min(w - 10f, (cap - 1) * 6.5f);
            float startX = cx - spanX * 0.5f;
            for (int s = 0; s < cap; s++)
            {
                float dx = cap == 1 ? cx : startX + s * (spanX / (cap - 1));
                bool isPlayerDot = isBookedOrSeated && s == 0;
                bool litGuest = s < occupiedSeats || isPlayerDot;
                p.fillColor = isPlayerDot
                    ? new Color32(118, 242, 178, 255)
                    : litGuest
                        ? new Color32(248, 220, 150, 255)
                        : new Color32(42, 66, 56, 185);
                p.BeginPath();
                p.Arc(new Vector2(dx, dotY), litGuest ? 2.2f : 1.7f, 0f, 360f);
                p.Fill();
            }

            // Unclaimed winnings beacon (top-left gold diamond)
            if (hasUnclaimed)
            {
                p.fillColor = new Color32(255, 222, 118, 255);
                p.BeginPath();
                p.MoveTo(new Vector2(6f, 3f));
                p.LineTo(new Vector2(9.5f, 6.5f));
                p.LineTo(new Vector2(6f, 10f));
                p.LineTo(new Vector2(2.5f, 6.5f));
                p.ClosePath();
                p.Fill();
            }
        }

        private static Color32 ZoneAccentColor(ClubZone z) => z switch
        {
            ClubZone.MainConcourse => new Color32(74, 154, 114, 210),
            ClubZone.HoldemRooms => new Color32(82, 146, 172, 220),
            ClubZone.PavilionSalon => new Color32(182, 98, 92, 215),
            ClubZone.GoldenReelArcade => new Color32(188, 148, 74, 215),
            _ => new Color32(94, 142, 116, 200)
        };

        private static Color32 ZoneBlockColor(ClubZone z) => z switch
        {
            ClubZone.MainConcourse => new Color32(18, 52, 40, 255),
            ClubZone.HoldemRooms => new Color32(18, 44, 54, 255),
            ClubZone.PavilionSalon => new Color32(52, 28, 30, 255),
            ClubZone.GoldenReelArcade => new Color32(54, 40, 22, 255),
            _ => new Color32(20, 48, 38, 255)
        };
    }

    public sealed partial class CasinoView
    {
        private sealed class FloorListRowHandle
        {
            public readonly CasinoTable Table;
            public readonly VisualElement Root;
            public readonly VisualElement AccentBar;
            public readonly Label SeatLabel;
            public readonly Label QueueBadge;
            public readonly Label StatusPill;
            public readonly Button SeatButton;

            public FloorListRowHandle(CasinoTable table, VisualElement root, VisualElement accentBar,
                Label seatLabel, Label queueBadge, Label statusPill, Button seatButton)
            {
                Table = table;
                Root = root;
                AccentBar = accentBar;
                SeatLabel = seatLabel;
                QueueBadge = queueBadge;
                StatusPill = statusPill;
                SeatButton = seatButton;
            }
        }

        // Persistent Floor UI state (survives same-session page revisit)
        private FloorViewMode floorViewMode = FloorViewMode.Blueprint;
        private bool floorOverviewMode;
        private ClubZone activeFloorZone = ClubZone.MainConcourse;
        private GameKind? floorGameFilter;
        private bool floorOnlyOpenSeats;
        private bool floorOnlyActiveTables;

        // Mounted Floor UI references
        private readonly Dictionary<CasinoTable, BlueprintTableNode> floorMapNodes = new Dictionary<CasinoTable, BlueprintTableNode>();
        private readonly Dictionary<ClubZone, VisualElement> floorZoneWings = new Dictionary<ClubZone, VisualElement>();
        private readonly Dictionary<GameKind, VisualElement> floorPitRows = new Dictionary<GameKind, VisualElement>();
        private readonly Dictionary<GameKind, Label> floorPitQueueBadges = new Dictionary<GameKind, Label>();
        private readonly Dictionary<ClubZone, Button> floorHallButtons = new Dictionary<ClubZone, Button>();
        private readonly Dictionary<GameKind, Button> floorGameButtons = new Dictionary<GameKind, Button>();
        private readonly List<FloorListRowHandle> floorListRows = new List<FloorListRowHandle>();
        private readonly Dictionary<CasinoPatron, Label> patronLocations = new Dictionary<CasinoPatron, Label>();

        private VisualElement floorBlueprintMap;
        private VisualElement floorPromenade;
        private VisualElement floorMapEmptyState;
        private VisualElement floorListView;
        private VisualElement floorListEmptyState;
        private Button floorModeMapBtn;
        private Button floorModeListBtn;
        private Button floorOverviewBtn;
        private Button floorGameAllBtn;
        private Button floorFilterOpenBtn;
        private Button floorFilterActiveBtn;
        private Button floorFilterResetBtn;
        private Label floorFilterCountLabel;

        private Label floorPageSubtitle;
        private Label floorPreviewTag;
        private Label floorWatchName;
        private Label floorWatchStatusPill;
        private Label floorWatchMeta;
        private Label floorMetricStakes;
        private Label floorMetricSeats;
        private Label floorMetricExtra;
        private Label floorTrendSummary;
        private VisualElement floorScene;
        private RoadmapWidget floorRoadmap;
        private Label floorSeatStatus;
        private Button floorJoin;
        private Button floorSpectateBtn;
        private Button floorCancel;
        private VisualElement floorRosterHost;

        private CasinoTable hoveredFloorTable;
        private CasinoTable lastSyncedObservedTable;
        private CasinoTable lastDisplayedInspectorTable;
        private int observedRevision;
        private int lastFloorPatronCount = -1;
        private VisualElement announcement;
        private Label announcementText;
        private Label tableClock;

        internal FloorViewMode ActiveFloorViewMode => floorViewMode;
        internal bool IsFloorOverviewMode => floorOverviewMode;
        internal ClubZone ActiveFloorZone => activeFloorZone;

        private void ResetFloorReferences()
        {
            floorMapNodes.Clear();
            floorZoneWings.Clear();
            floorPitRows.Clear();
            floorPitQueueBadges.Clear();
            floorHallButtons.Clear();
            floorGameButtons.Clear();
            floorListRows.Clear();
            patronLocations.Clear();

            floorBlueprintMap = null;
            floorPromenade = null;
            floorMapEmptyState = null;
            floorListView = null;
            floorListEmptyState = null;
            floorModeMapBtn = null;
            floorModeListBtn = null;
            floorOverviewBtn = null;
            floorGameAllBtn = null;
            floorFilterOpenBtn = null;
            floorFilterActiveBtn = null;
            floorFilterResetBtn = null;
            floorFilterCountLabel = null;

            floorPageSubtitle = null;
            floorPreviewTag = null;
            floorWatchName = null;
            floorWatchStatusPill = null;
            floorWatchMeta = null;
            floorMetricStakes = null;
            floorMetricSeats = null;
            floorMetricExtra = null;
            floorTrendSummary = null;
            floorScene = null;
            floorRoadmap = null;
            floorSeatStatus = null;
            floorJoin = null;
            floorSpectateBtn = null;
            floorCancel = null;
            floorRosterHost = null;

            hoveredFloorTable = null;
            lastSyncedObservedTable = null;
            lastDisplayedInspectorTable = null;
            observedRevision = -1;
            lastFloorPatronCount = -1;
        }

        internal void SetFloorViewMode(FloorViewMode mode)
        {
            floorViewMode = mode;
            hoveredFloorTable = null;
            ApplyFloorPresentationState();
            UpdateFloor();
        }

        internal void SelectFloorHall(ClubZone zone)
        {
            floorOverviewMode = false;
            activeFloorZone = zone;
            if (floorGameFilter.HasValue && FloorBlueprint.ZoneFor(floorGameFilter.Value) != zone)
                floorGameFilter = null;
            hoveredFloorTable = null;
            ApplyFloorPresentationState();
            UpdateFloor();
        }

        internal void SetFloorOverviewMode(bool overview)
        {
            floorOverviewMode = overview;
            if (overview && floorViewMode != FloorViewMode.Blueprint)
                floorViewMode = FloorViewMode.Blueprint;
            hoveredFloorTable = null;
            ApplyFloorPresentationState();
            UpdateFloor();
        }

        internal void SelectFloorGameFilter(GameKind? game)
        {
            floorGameFilter = game;
            hoveredFloorTable = null;
            if (game.HasValue)
            {
                ClubZone targetZone = FloorBlueprint.ZoneFor(game.Value);
                if (!floorOverviewMode)
                    activeFloorZone = targetZone;

                ApplyFloorPresentationState();
                CasinoTable best = controller.Floor.Tables.Where(table => table.Game == game.Value)
                    .OrderByDescending(table => table.UnclaimedProfit > 0)
                    .ThenByDescending(table => table.Stakes == null || table.Stakes.Admits(controller.Balance + table.UnclaimedProfit))
                    .ThenByDescending(table => table.IsBusy)
                    .ThenByDescending(table => table.Guests.Count)
                    .FirstOrDefault();
                if (best != null && best != controller.ObservedTable)
                {
                    controller.ObserveTable(best);
                    return;
                }
                UpdateFloor();
                return;
            }
            ApplyFloorPresentationState();
            UpdateFloor();
        }

        internal void SetFloorOnlyOpenSeats(bool enabled)
        {
            floorOnlyOpenSeats = enabled;
            hoveredFloorTable = null;
            ApplyFloorPresentationState();
            UpdateFloor();
        }

        internal void SetFloorOnlyActiveTables(bool enabled)
        {
            floorOnlyActiveTables = enabled;
            hoveredFloorTable = null;
            ApplyFloorPresentationState();
            UpdateFloor();
        }

        internal void ResetFloorFilters()
        {
            floorGameFilter = null;
            floorOnlyOpenSeats = false;
            floorOnlyActiveTables = false;
            hoveredFloorTable = null;
            ApplyFloorPresentationState();
            UpdateFloor();
        }

        internal void PreviewFloorTable(CasinoTable table)
        {
            if (hoveredFloorTable == table)
                return;
            hoveredFloorTable = table;
            UpdateFloorInspector();
        }

        private void BuildFloor(VisualElement page)
        {
            if (controller.ObservedTable != null)
            {
                activeFloorZone = FloorBlueprint.ZoneFor(controller.ObservedTable.Game);
                lastSyncedObservedTable = controller.ObservedTable;
            }

            // 1. Compact Header Row + Map/List Mode Switcher
            var headRow = Box("floor-head-row");
            var headLeft = Box("floor-head-left");
            headLeft.Add(Txt("CLUB FLOOR · 86 TABLES", "eyebrow"));
            var titleLine = Box("floor-title-line");
            titleLine.Add(Txt("赌场现场", "page-title floor-page-title"));
            floorPageSubtitle = Txt(string.Empty, "page-subtitle floor-page-subtitle");
            titleLine.Add(floorPageSubtitle);
            headLeft.Add(titleLine);
            headRow.Add(headLeft);

            var modeToggle = Box("floor-view-toggle");
            floorModeMapBtn = Btn("平面图", () => SetFloorViewMode(FloorViewMode.Blueprint),
                "floor-mode-btn", "floor-mode-map");
            floorModeListBtn = Btn("列表视图", () => SetFloorViewMode(FloorViewMode.List),
                "floor-mode-btn", "floor-mode-list");
            modeToggle.Add(floorModeMapBtn);
            modeToggle.Add(floorModeListBtn);
            headRow.Add(modeToggle);
            page.Add(headRow);

            // 2. Four-Hall Switcher + Overview Switch + Status Legend
            var hallBar = Box("floor-hall-bar");
            var hallTabs = Box("floor-hall-tabs");
            floorHallButtons.Clear();
            foreach (ClubZone zone in FloorBlueprint.DisplayZoneOrder)
            {
                ClubZone capturedZone = zone;
                ClubZoneDescriptor desc = FloorBlueprint.Describe(zone);
                var hallBtn = Btn($"{desc.Title} ({desc.ExpectedTables})",
                    () => SelectFloorHall(capturedZone),
                    "floor-hall-tab", "floor-hall-" + zone.ToString().ToLowerInvariant());
                floorHallButtons[zone] = hallBtn;
                hallTabs.Add(hallBtn);
            }

            floorOverviewBtn = Btn($"全场总览 ({controller.Floor.Tables.Count})",
                () => SetFloorOverviewMode(!floorOverviewMode),
                "floor-hall-tab floor-overview-tab", "floor-hall-overview");
            hallTabs.Add(floorOverviewBtn);
            hallBar.Add(hallTabs);

            var legend = Box("blueprint-legend");
            legend.Add(Txt("■ 下注中", "legend-item legend-betting"));
            legend.Add(Txt("■ 开牌中", "legend-item legend-reveal"));
            legend.Add(Txt("◆ 待领赢款", "legend-item legend-unclaimed"));
            legend.Add(Txt("● 在座/空席", "legend-item legend-guest"));
            hallBar.Add(legend);
            page.Add(hallBar);

            // 3. Filter Toolbar (Game Filter + Quick Toggles + Match Counter + Reset)
            var filterBar = Box("floor-filter-bar");
            var games = Box("floor-tabs floor-game-filters");
            floorGameButtons.Clear();
            floorGameAllBtn = Btn("全部玩法", () => SelectFloorGameFilter(null), "floor-tab", "floor-game-all");
            games.Add(floorGameAllBtn);
            foreach (var group in controller.Floor.Tables.GroupBy(table => table.Game))
            {
                GameKind kind = group.Key;
                var filter = Btn(CasinoFloor.GameName(kind), () => SelectFloorGameFilter(kind),
                    "floor-tab", "floor-game-" + kind.ToString().ToLowerInvariant());
                floorGameButtons[kind] = filter;
                games.Add(filter);
            }
            filterBar.Add(games);

            var quickFilters = Box("floor-quick-filters");
            floorFilterOpenBtn = Btn("仅看有空位", () => SetFloorOnlyOpenSeats(!floorOnlyOpenSeats),
                "floor-filter-chip", "floor-filter-open");
            floorFilterActiveBtn = Btn("仅看活跃桌", () => SetFloorOnlyActiveTables(!floorOnlyActiveTables),
                "floor-filter-chip", "floor-filter-active");
            floorFilterCountLabel = Txt(string.Empty, "floor-filter-count");
            floorFilterCountLabel.name = "floor-filter-count";
            floorFilterResetBtn = Btn("重置筛选", ResetFloorFilters, "floor-filter-reset", "floor-filter-reset");
            quickFilters.Add(floorFilterOpenBtn);
            quickFilters.Add(floorFilterActiveBtn);
            quickFilters.Add(floorFilterCountLabel);
            quickFilters.Add(floorFilterResetBtn);
            filterBar.Add(quickFilters);
            page.Add(filterBar);

            // 4. Main Split Layout: Left Workspace (Zoomed/Overview Map OR List View) + Right Large Inspector Panel
            var layout = Box("floor-layout");

            var workspace = Box("floor-workspace");
            floorBlueprintMap = BuildClubBlueprintMap();
            workspace.Add(floorBlueprintMap);
            floorListView = BuildFloorListView();
            workspace.Add(floorListView);
            layout.Add(workspace);

            layout.Add(BuildFloorInspectorPanel());
            page.Add(layout);

            // 5. Resident Patrons Directory below main layout
            page.Add(Txt("场内赌客与性格画像（点击定位桌台）", "section-title floor-guests-title"));
            floorRosterHost = Box("floor-guests");
            page.Add(floorRosterHost);

            ApplyFloorPresentationState();
            RefreshFloorPage();
        }

        private VisualElement BuildFloorInspectorPanel()
        {
            var watch = Box("floor-watch");
            watch.name = "floor-inspector-panel";

            var top = Box("floor-watch-top");
            var topBadges = Box("floor-watch-badge-row");
            floorPreviewTag = Txt("当前锁定桌情", "floor-preview-tag");
            floorPreviewTag.name = "floor-preview-tag";
            topBadges.Add(floorPreviewTag);
            floorWatchStatusPill = Txt("空席", "floor-watch-status-pill");
            floorWatchStatusPill.name = "floor-watch-status";
            topBadges.Add(floorWatchStatusPill);
            top.Add(topBadges);

            floorWatchName = Txt(string.Empty, "floor-watch-title");
            floorWatchName.name = "floor-watch-name";
            top.Add(floorWatchName);

            floorWatchMeta = Txt(string.Empty, "floor-watch-meta");
            top.Add(floorWatchMeta);

            var metrics = Box("floor-watch-metrics");
            floorMetricStakes = AddWatchMetricCard(metrics, "限红 / 盲注");
            floorMetricSeats = AddWatchMetricCard(metrics, "在座 / 排队");
            floorMetricExtra = AddWatchMetricCard(metrics, "累计 / 赢款");
            top.Add(metrics);

            floorSeatStatus = Txt(string.Empty, "floor-seat-status");
            top.Add(floorSeatStatus);

            var actions = Box("floor-actions floor-watch-actions");
            floorJoin = Btn("立即入座  ›", controller.JoinObservedTable, "button-primary floor-join-primary", "floor-join");
            actions.Add(floorJoin);
            floorSpectateBtn = Btn("正在旁观", () =>
            {
                hoveredFloorTable = null;
                UpdateFloorInspector();
            }, "button-secondary floor-spectate-btn", "floor-spectate");
            actions.Add(floorSpectateBtn);
            floorCancel = Btn("取消预约", controller.CancelReservation, "button-secondary", "floor-cancel");
            actions.Add(floorCancel);
            top.Add(actions);
            watch.Add(top);

            var trendWrap = Box("floor-trend-wrap");
            trendWrap.Add(Txt("走势简况", "floor-watch-section-label"));
            floorTrendSummary = Txt(string.Empty, "floor-trend-summary");
            floorTrendSummary.name = "floor-trend-summary";
            trendWrap.Add(floorTrendSummary);
            var roadmapWrap = Box("floor-roadmap-wrap");
            floorRoadmap = new RoadmapWidget();
            roadmapWrap.Add(floorRoadmap);
            trendWrap.Add(roadmapWrap);
            watch.Add(trendWrap);

            floorScene = Box("floor-scene");
            watch.Add(floorScene);

            return watch;
        }

        private static Label AddWatchMetricCard(VisualElement host, string caption)
        {
            var card = Box("floor-metric-card");
            card.Add(Txt(caption, "floor-metric-caption"));
            var value = Txt("--", "floor-metric-value");
            card.Add(value);
            host.Add(card);
            return value;
        }

        private VisualElement BuildClubBlueprintMap()
        {
            floorMapNodes.Clear();
            floorZoneWings.Clear();
            floorPitRows.Clear();
            floorPitQueueBadges.Clear();
            IReadOnlyList<BlueprintPlacement> placements = FloorBlueprint.BuildPlacements(controller.Floor.Tables);

            var map = Box("floor-blueprint-map");
            map.name = "floor-blueprint-map";

            var upperRow = Box("blueprint-wings-row");
            upperRow.Add(BuildPitWing(ClubZone.MainConcourse, placements, FloorBlueprint.GamesInZone(ClubZone.MainConcourse)));
            upperRow.Add(BuildPitWing(ClubZone.PavilionSalon, placements, FloorBlueprint.GamesInZone(ClubZone.PavilionSalon)));
            map.Add(upperRow);

            floorPromenade = Box("blueprint-promenade");
            floorPromenade.Add(Txt("═══  澳门雅局中央黄铜长廊 · GRAND PROMENADE  ═══", "blueprint-promenade-label"));
            map.Add(floorPromenade);

            var lowerRow = Box("blueprint-wings-row");
            lowerRow.Add(BuildSlotsArcadeWing(placements));
            lowerRow.Add(BuildHoldemVipWing(placements));
            map.Add(lowerRow);

            floorMapEmptyState = Box("floor-empty-state");
            floorMapEmptyState.name = "floor-map-empty";
            floorMapEmptyState.Add(Txt("当前分厅暂无符合筛选条件的桌台", "floor-empty-title"));
            floorMapEmptyState.Add(Txt("可切换至「全场总览」查看全部 86 桌，或重置筛选条件。", "floor-empty-desc"));
            var emptyActions = Box("floor-actions");
            emptyActions.Add(Btn("切换全场总览", () => SetFloorOverviewMode(true), "button-secondary"));
            emptyActions.Add(Btn("重置筛选", ResetFloorFilters, "button-primary"));
            floorMapEmptyState.Add(emptyActions);
            floorMapEmptyState.style.display = DisplayStyle.None;
            map.Add(floorMapEmptyState);

            return map;
        }

        private VisualElement BuildPitWing(ClubZone zone, IReadOnlyList<BlueprintPlacement> placements, GameKind[] gamesOrder)
        {
            ClubZoneDescriptor desc = FloorBlueprint.Describe(zone);
            var wing = Box("blueprint-wing blueprint-wing-" + zone.ToString().ToLowerInvariant());
            wing.name = "floor-zone-" + zone.ToString().ToLowerInvariant();
            floorZoneWings[zone] = wing;

            wing.Add(BuildWingHeader(zone, desc.Title, desc.Subtitle, null));

            foreach (GameKind kind in gamesOrder)
            {
                var pitRow = Box("blueprint-pit-row");
                floorPitRows[kind] = pitRow;

                var pitMeta = Box("blueprint-pit-meta");
                var leftMeta = Box("blueprint-pit-left");
                leftMeta.Add(Txt(CasinoFloor.GameName(kind), "blueprint-pit-name"));
                int minWager = WagerLimits.Minimum(CasinoFloor.PageFor(kind));
                leftMeta.Add(Txt($"最低 {minWager:N0} QM", "blueprint-pit-min"));
                pitMeta.Add(leftMeta);

                var qBadge = Txt(string.Empty, "blueprint-pit-queue");
                qBadge.style.display = DisplayStyle.None;
                floorPitQueueBadges[kind] = qBadge;
                pitMeta.Add(qBadge);
                pitRow.Add(pitMeta);

                var nodesRow = Box("blueprint-nodes-strip");
                foreach (BlueprintPlacement pl in placements.Where(p => p.Zone == zone && p.Table.Game == kind))
                {
                    var node = CreateTableNode(pl);
                    floorMapNodes[pl.Table] = node;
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
            var wing = Box("blueprint-wing blueprint-wing-slots blueprint-wing-goldenreelarcade");
            wing.name = "floor-zone-goldenreelarcade";
            floorZoneWings[ClubZone.GoldenReelArcade] = wing;

            var qBadge = Txt(string.Empty, "blueprint-pit-queue");
            qBadge.style.display = DisplayStyle.None;
            floorPitQueueBadges[GameKind.Slots] = qBadge;
            wing.Add(BuildWingHeader(ClubZone.GoldenReelArcade, desc.Title, desc.Subtitle, qBadge));

            var slotsPit = Box("blueprint-slots-container");
            floorPitRows[GameKind.Slots] = slotsPit;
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
                    var node = CreateTableNode(pl);
                    floorMapNodes[pl.Table] = node;
                    bankRow.Add(node);
                }
                slotsPit.Add(bankRow);
            }
            wing.Add(slotsPit);

            return wing;
        }

        private VisualElement BuildHoldemVipWing(IReadOnlyList<BlueprintPlacement> placements)
        {
            ClubZoneDescriptor desc = FloorBlueprint.Describe(ClubZone.HoldemRooms);
            var wing = Box("blueprint-wing blueprint-wing-poker blueprint-wing-holdemrooms");
            wing.name = "floor-zone-holdemrooms";
            floorZoneWings[ClubZone.HoldemRooms] = wing;

            var qBadge = Txt(string.Empty, "blueprint-pit-queue");
            qBadge.style.display = DisplayStyle.None;
            floorPitQueueBadges[GameKind.Holdem] = qBadge;
            wing.Add(BuildWingHeader(ClubZone.HoldemRooms, desc.Title, desc.Subtitle, qBadge));

            var suitesGrid = Box("blueprint-poker-suites");
            floorPitRows[GameKind.Holdem] = suitesGrid;
            for (int tier = 0; tier < PokerStakes.Levels.Length; tier++)
            {
                PokerStakes stakes = PokerStakes.Levels[tier];
                var alcove = Box("blueprint-poker-alcove");
                var alcoveHead = Box("blueprint-alcove-head");
                alcoveHead.Add(Txt(stakes.Name, "blueprint-alcove-title"));
                alcoveHead.Add(Txt($"盲注 {stakes.SmallBlind:N0}/{stakes.BigBlind:N0} · 入场 {stakes.Range} QM", "blueprint-alcove-blinds"));
                alcove.Add(alcoveHead);

                var pair = Box("blueprint-alcove-tables");
                foreach (BlueprintPlacement pl in placements.Where(p => p.Zone == ClubZone.HoldemRooms && p.Table.Stakes == stakes))
                {
                    var node = CreateTableNode(pl);
                    floorMapNodes[pl.Table] = node;
                    pair.Add(node);
                }
                alcove.Add(pair);
                suitesGrid.Add(alcove);
            }
            wing.Add(suitesGrid);
            return wing;
        }

        private VisualElement BuildWingHeader(ClubZone zone, string title, string subtitle, Label queueBadge)
        {
            var header = Box("blueprint-wing-header");
            ClubZone targetZone = zone;
            var titleBtn = Btn(string.Empty, () => SelectFloorHall(targetZone), "blueprint-wing-title-btn");
            titleBtn.tooltip = $"点击放大查看「{title}」";
            var titles = Box("blueprint-wing-titles");
            titles.pickingMode = PickingMode.Ignore;
            titles.Add(Txt(title, "blueprint-wing-title"));
            titles.Add(Txt(subtitle, "blueprint-wing-en"));
            titleBtn.Add(titles);
            header.Add(titleBtn);

            if (queueBadge != null)
                header.Add(queueBadge);
            return header;
        }

        private BlueprintTableNode CreateTableNode(BlueprintPlacement placement)
        {
            return new BlueprintTableNode(
                placement,
                onSelect: target =>
                {
                    hoveredFloorTable = null;
                    controller.ObserveTable(target, inspectBlueprint: true);
                },
                onQuickSeat: target =>
                {
                    hoveredFloorTable = null;
                    controller.QuickSeatTable(target);
                },
                onHoverEnter: target => PreviewFloorTable(target),
                onHoverLeave: target =>
                {
                    if (hoveredFloorTable == target)
                        PreviewFloorTable(null);
                });
        }

        private VisualElement BuildFloorListView()
        {
            var container = Box("floor-list-view");
            container.name = "floor-list-view";

            var listScroll = new ScrollView(ScrollViewMode.Vertical);
            listScroll.AddToClassList("floor-list-scroll");
            listScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            listScroll.verticalScrollerVisibility = ScrollerVisibility.Auto;

            floorListRows.Clear();
            IReadOnlyList<BlueprintPlacement> placements = FloorBlueprint.BuildPlacements(controller.Floor.Tables);
            foreach (BlueprintPlacement pl in placements)
            {
                CasinoTable target = pl.Table;
                var row = Box("floor-list-row");
                row.name = "floor-list-row-" + target.Id;

                var accentBar = Box("floor-list-accent");
                row.Add(accentBar);

                var infoCol = Box("floor-list-info");
                infoCol.Add(Txt(target.Name, "floor-list-name"));
                string zoneName = FloorBlueprint.Describe(pl.Zone).Title;
                infoCol.Add(Txt($"{CasinoFloor.GameName(target.Game)} · {zoneName}", "floor-list-sub"));
                row.Add(infoCol);

                var stakesCol = Box("floor-list-stakes-col");
                string stakesMain = target.Stakes != null
                    ? $"盲注 {target.Stakes.SmallBlind:N0}/{target.Stakes.BigBlind:N0}"
                    : $"最低 {target.Minimum:N0} QM";
                string stakesSub = target.Stakes != null
                    ? $"入场 {target.Stakes.Range} QM"
                    : $"上限 {target.Capacity} 席";
                stakesCol.Add(Txt(stakesMain, "floor-list-stakes"));
                stakesCol.Add(Txt(stakesSub, "floor-list-sub"));
                row.Add(stakesCol);

                var occCol = Box("floor-list-occ-col");
                var seatLabel = Txt($"0/{target.Capacity} 席", "floor-list-seats");
                var qBadge = Txt(string.Empty, "floor-list-queue");
                qBadge.style.display = DisplayStyle.None;
                occCol.Add(seatLabel);
                occCol.Add(qBadge);
                row.Add(occCol);

                var statusPill = Txt("空席", "floor-list-status");
                row.Add(statusPill);

                var actionCol = Box("floor-list-actions");
                var watchBtn = Btn("旁观", () =>
                {
                    hoveredFloorTable = null;
                    controller.ObserveTable(target, inspectBlueprint: true);
                }, "button-secondary floor-list-btn", "floor-list-watch-" + target.Id);
                var seatBtn = Btn("一键入座", () =>
                {
                    hoveredFloorTable = null;
                    controller.QuickSeatTable(target);
                }, "button-primary floor-list-btn", "floor-list-seat-" + target.Id);
                actionCol.Add(watchBtn);
                actionCol.Add(seatBtn);
                row.Add(actionCol);

                row.RegisterCallback<PointerEnterEvent>(_ => PreviewFloorTable(target));
                row.RegisterCallback<PointerLeaveEvent>(_ =>
                {
                    if (hoveredFloorTable == target)
                        PreviewFloorTable(null);
                });
                row.RegisterCallback<MouseDownEvent>(evt =>
                {
                    if (evt.button == 0 && !(evt.target is Button))
                    {
                        hoveredFloorTable = null;
                        controller.ObserveTable(target, inspectBlueprint: true);
                    }
                });

                listScroll.Add(row);
                floorListRows.Add(new FloorListRowHandle(target, row, accentBar, seatLabel, qBadge, statusPill, seatBtn));
            }

            floorListEmptyState = Box("floor-empty-state");
            floorListEmptyState.name = "floor-list-empty";
            floorListEmptyState.Add(Txt("没有符合当前筛选条件的桌台", "floor-empty-title"));
            floorListEmptyState.Add(Txt("请调整分厅范围、玩法或状态筛选开关。", "floor-empty-desc"));
            floorListEmptyState.Add(Btn("重置全部筛选", ResetFloorFilters, "button-primary"));
            floorListEmptyState.style.display = DisplayStyle.None;
            listScroll.Add(floorListEmptyState);

            container.Add(listScroll);
            return container;
        }

        private bool MatchesFloorFilters(CasinoTable table, bool applyZoneScope)
        {
            if (applyZoneScope && !floorOverviewMode && FloorBlueprint.ZoneFor(table.Game) != activeFloorZone)
                return false;
            if (floorGameFilter.HasValue && table.Game != floorGameFilter.Value)
                return false;
            if (floorOnlyOpenSeats && table.Guests.Count >= table.Capacity)
                return false;
            if (floorOnlyActiveTables && !table.IsBusy && table.Guests.Count == 0 && table.UnclaimedProfit <= 0)
                return false;
            return true;
        }

        private void ApplyFloorPresentationState()
        {
            if (floorBlueprintMap == null || floorListView == null)
                return;

            bool isMap = floorViewMode == FloorViewMode.Blueprint;
            floorBlueprintMap.style.display = isMap ? DisplayStyle.Flex : DisplayStyle.None;
            floorListView.style.display = isMap ? DisplayStyle.None : DisplayStyle.Flex;

            floorModeMapBtn?.EnableInClassList("choice-selected", isMap);
            floorModeListBtn?.EnableInClassList("choice-selected", !isMap);

            foreach (var kv in floorHallButtons)
                kv.Value.EnableInClassList("choice-selected", !floorOverviewMode && kv.Key == activeFloorZone);
            floorOverviewBtn?.EnableInClassList("choice-selected", floorOverviewMode);

            floorGameAllBtn?.EnableInClassList("choice-selected", !floorGameFilter.HasValue);
            foreach (var kv in floorGameButtons)
                kv.Value.EnableInClassList("choice-selected", floorGameFilter.HasValue && kv.Key == floorGameFilter.Value);

            floorFilterOpenBtn?.EnableInClassList("choice-selected", floorOnlyOpenSeats);
            floorFilterActiveBtn?.EnableInClassList("choice-selected", floorOnlyActiveTables);

            bool anyFilter = floorGameFilter.HasValue || floorOnlyOpenSeats || floorOnlyActiveTables;
            if (floorFilterResetBtn != null)
                floorFilterResetBtn.style.display = anyFilter ? DisplayStyle.Flex : DisplayStyle.None;

            floorBlueprintMap.EnableInClassList("floor-map-overview", floorOverviewMode);
            floorBlueprintMap.EnableInClassList("floor-map-zoomed", !floorOverviewMode);

            if (floorPromenade != null)
                floorPromenade.style.display = floorOverviewMode ? DisplayStyle.Flex : DisplayStyle.None;

            foreach (var kv in floorZoneWings)
            {
                bool showWing = floorOverviewMode || kv.Key == activeFloorZone;
                kv.Value.style.display = showWing ? DisplayStyle.Flex : DisplayStyle.None;
            }

            foreach (BlueprintTableNode node in floorMapNodes.Values)
                node.SetOverviewMode(floorOverviewMode);

            // Hide sibling wing rows container if both wings inside it are hidden (prevents empty gap in zoomed mode)
            if (floorBlueprintMap.childCount >= 3)
            {
                bool showUpper = floorOverviewMode ||
                                 activeFloorZone == ClubZone.MainConcourse ||
                                 activeFloorZone == ClubZone.PavilionSalon;
                bool showLower = floorOverviewMode ||
                                 activeFloorZone == ClubZone.GoldenReelArcade ||
                                 activeFloorZone == ClubZone.HoldemRooms;
                floorBlueprintMap[0].style.display = showUpper ? DisplayStyle.Flex : DisplayStyle.None;
                floorBlueprintMap[2].style.display = showLower ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void RefreshFloorPage()
        {
            if (floorScene == null)
                return;

            CasinoTable selected = controller.ObservedTable;
            if (selected != null && selected != lastSyncedObservedTable)
            {
                lastSyncedObservedTable = selected;
                ClubZone observedZone = FloorBlueprint.ZoneFor(selected.Game);
                if (!floorOverviewMode && activeFloorZone != observedZone)
                {
                    activeFloorZone = observedZone;
                    if (floorGameFilter.HasValue && FloorBlueprint.ZoneFor(floorGameFilter.Value) != observedZone)
                        floorGameFilter = null;
                    ApplyFloorPresentationState();
                }
            }

            if (floorPageSubtitle != null)
            {
                string modeLabel = floorViewMode == FloorViewMode.List
                    ? "高可读列表视图"
                    : floorOverviewMode
                        ? "全场 4 区总览"
                        : $"{FloorBlueprint.Describe(activeFloorZone).Title} · 放大视图";
                floorPageSubtitle.text = $"{controller.Floor.Tables.Count} 张桌与机器 · {modeLabel} · {controller.Floor.Patrons.Count} 名在场赌客";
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
                        {
                            hoveredFloorTable = null;
                            controller.ObserveTable(targetGuest.Table);
                        }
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

            // Update map nodes & filter visibility
            int visibleInScope = 0;
            bool anyFilter = floorGameFilter.HasValue || floorOnlyOpenSeats || floorOnlyActiveTables;
            var visibleCountByGame = new Dictionary<GameKind, int>();

            foreach (var kv in floorMapNodes)
            {
                CasinoTable t = kv.Key;
                BlueprintTableNode node = kv.Value;
                int qLen = floor.QueueLength(t.Game);
                bool showNodeQueue = qLen > 0 && t.Number == 1;
                node.SyncState(
                    t.Guests.Count,
                    t.IsBusy,
                    t.BettingOpen,
                    t == selected,
                    controller.RequestedTable == t || controller.SeatedTable == t,
                    t.UnclaimedProfit > 0,
                    qLen,
                    showNodeQueue);

                bool matches = MatchesFloorFilters(t, applyZoneScope: !floorOverviewMode);
                if (matches)
                {
                    visibleInScope++;
                    visibleCountByGame[t.Game] = visibleCountByGame.TryGetValue(t.Game, out int c) ? c + 1 : 1;
                }

                if (floorOverviewMode)
                {
                    node.style.display = DisplayStyle.Flex;
                    node.SetDimmed(anyFilter && !matches);
                }
                else
                {
                    node.SetDimmed(false);
                    bool inActiveZone = FloorBlueprint.ZoneFor(t.Game) == activeFloorZone;
                    node.style.display = (!inActiveZone || matches) ? DisplayStyle.Flex : DisplayStyle.None;
                }
            }

            // Hide empty game pit rows when zoomed and filtered
            foreach (var kv in floorPitRows)
            {
                if (floorOverviewMode)
                {
                    kv.Value.style.display = DisplayStyle.Flex;
                    continue;
                }
                bool inActiveZone = FloorBlueprint.ZoneFor(kv.Key) == activeFloorZone;
                bool hasVisible = visibleCountByGame.TryGetValue(kv.Key, out int count) && count > 0;
                kv.Value.style.display = (!inActiveZone || hasVisible) ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (floorMapEmptyState != null)
                floorMapEmptyState.style.display = (!floorOverviewMode && visibleInScope == 0) ? DisplayStyle.Flex : DisplayStyle.None;

            // Update list rows
            int visibleListCount = 0;
            for (int i = 0; i < floorListRows.Count; i++)
            {
                FloorListRowHandle handle = floorListRows[i];
                CasinoTable t = handle.Table;
                bool matches = MatchesFloorFilters(t, applyZoneScope: !floorOverviewMode);
                handle.Root.style.display = matches ? DisplayStyle.Flex : DisplayStyle.None;
                if (!matches)
                    continue;

                visibleListCount++;
                bool unclaimed = t.UnclaimedProfit > 0;
                bool betting = t.BettingOpen;
                bool busy = t.IsBusy;
                int qLen = floor.QueueLength(t.Game);

                handle.Root.EnableInClassList("choice-selected", t == selected);
                handle.AccentBar.EnableInClassList("list-accent-unclaimed", unclaimed);
                handle.AccentBar.EnableInClassList("list-accent-betting", !unclaimed && betting);
                handle.AccentBar.EnableInClassList("list-accent-revealing", !unclaimed && !betting && busy);

                handle.SeatLabel.text = $"{t.Guests.Count}/{t.Capacity} 席";
                if (qLen > 0)
                {
                    handle.QueueBadge.text = $"排队 {qLen}";
                    handle.QueueBadge.style.display = DisplayStyle.Flex;
                }
                else
                {
                    handle.QueueBadge.style.display = DisplayStyle.None;
                }

                string statusLabel = unclaimed ? $"待领 +{Amount(t.UnclaimedProfit)}"
                    : betting ? "下注中"
                    : busy ? (t.Poker != null ? "对局中" : "开牌中")
                    : t.Guests.Count > 0 ? "准备下一局" : "空席";
                handle.StatusPill.text = statusLabel;
                handle.StatusPill.EnableInClassList("node-status-unclaimed", unclaimed);
                handle.StatusPill.EnableInClassList("node-status-betting", !unclaimed && betting);
                handle.StatusPill.EnableInClassList("node-status-revealing", !unclaimed && !betting && busy);
                handle.StatusPill.EnableInClassList("node-status-idle", !unclaimed && !betting && !busy);

                bool admits = t.Stakes == null || t.Stakes.Admits(controller.Balance + t.UnclaimedProfit);
                handle.SeatButton.SetEnabled(admits);
                handle.SeatButton.text = unclaimed ? "领款入座"
                    : !admits ? "余额不符"
                    : t.CanSeatPlayer ? "一键入座" : "预约入座";
            }

            if (floorListEmptyState != null)
                floorListEmptyState.style.display = visibleListCount == 0 ? DisplayStyle.Flex : DisplayStyle.None;

            if (floorFilterCountLabel != null)
            {
                int shown = floorViewMode == FloorViewMode.List ? visibleListCount : visibleInScope;
                floorFilterCountLabel.text = $"显示 {shown} / {floor.Tables.Count} 桌";
            }

            foreach (var item in patronLocations)
                item.Value.text = PatronPlace(item.Key);

            UpdateFloorInspector();
        }

        private void UpdateFloorInspector()
        {
            if (floorScene == null)
                return;

            CasinoTable locked = controller.ObservedTable;
            CasinoTable displayed = hoveredFloorTable ?? locked;
            if (displayed == null)
                return;

            bool isHoverPreview = hoveredFloorTable != null && hoveredFloorTable != locked;
            bool unclaimed = displayed.UnclaimedProfit > 0;
            bool betting = displayed.BettingOpen;
            bool busy = displayed.IsBusy;
            int qLen = controller.Floor.QueueLength(displayed.Game);

            if (floorPreviewTag != null)
            {
                floorPreviewTag.text = isHoverPreview
                    ? "悬停预览 · 点击桌台锁定"
                    : controller.RequestedTable == displayed
                        ? "已预约本桌 · 即将入座"
                        : "当前锁定桌情";
                floorPreviewTag.EnableInClassList("floor-preview-tag-hover", isHoverPreview);
            }

            if (floorWatchStatusPill != null)
            {
                floorWatchStatusPill.text = unclaimed ? "待领赢款"
                    : betting ? "下注中"
                    : busy ? (displayed.Poker != null ? "对局中" : "开牌中")
                    : displayed.Guests.Count > 0 ? "准备下一局" : "空席";
                floorWatchStatusPill.EnableInClassList("node-status-unclaimed", unclaimed);
                floorWatchStatusPill.EnableInClassList("node-status-betting", !unclaimed && betting);
                floorWatchStatusPill.EnableInClassList("node-status-revealing", !unclaimed && !betting && busy);
                floorWatchStatusPill.EnableInClassList("node-status-idle", !unclaimed && !betting && !busy);
            }

            if (floorWatchName != null)
                floorWatchName.text = displayed.Name;

            if (floorWatchMeta != null)
            {
                ClubZone zone = FloorBlueprint.ZoneFor(displayed.Game);
                string zoneTitle = FloorBlueprint.Describe(zone).Title;
                floorWatchMeta.text = displayed.Stakes != null
                    ? $"{zoneTitle} · {CasinoFloor.GameName(displayed.Game)} · 全余额游玩（入场 {displayed.Stakes.Range} QM）"
                    : $"{zoneTitle} · {CasinoFloor.GameName(displayed.Game)} · 最低注 {displayed.Minimum:N0} QM";
            }

            if (floorMetricStakes != null)
            {
                floorMetricStakes.text = displayed.Stakes != null
                    ? $"{displayed.Stakes.SmallBlind:N0}/{displayed.Stakes.BigBlind:N0}"
                    : $"{displayed.Minimum:N0} QM";
            }

            if (floorMetricSeats != null)
            {
                floorMetricSeats.text = qLen > 0
                    ? $"{displayed.Guests.Count}/{displayed.Capacity} · 排{qLen}"
                    : $"{displayed.Guests.Count}/{displayed.Capacity} 席";
            }

            if (floorMetricExtra != null)
            {
                floorMetricExtra.text = unclaimed
                    ? $"+{Amount(displayed.UnclaimedProfit)} QM"
                    : $"已开 {displayed.Rounds} 局";
                floorMetricExtra.EnableInClassList("floor-metric-gold", unclaimed);
            }

            if (floorTrendSummary != null)
                floorTrendSummary.text = BuildTrendSummaryText(displayed);

            // Actions operate on the locked table (or clearly prompt if hovering another table)
            CasinoTable actionTarget = locked ?? displayed;
            bool booked = controller.RequestedTable == actionTarget;
            bool canJoin = !booked && controller.CanQueueSeat;
            if (floorJoin != null)
            {
                floorJoin.SetEnabled(canJoin);
                floorJoin.text = booked
                    ? "已预约 · 即将入座"
                    : actionTarget.UnclaimedProfit > 0
                        ? "领取赢款并入座  ›"
                        : !controller.CanQueueSeat
                            ? "暂不可入座"
                            : actionTarget.CanSeatPlayer
                                ? "立即入座  ›"
                                : "预约下一局入座";
            }

            if (floorSpectateBtn != null)
            {
                floorSpectateBtn.text = isHoverPreview ? "返回锁定桌" : "正在旁观";
                floorSpectateBtn.SetEnabled(isHoverPreview);
            }

            if (floorCancel != null)
                floorCancel.style.display = controller.RequestedTable != null ? DisplayStyle.Flex : DisplayStyle.None;

            if (floorSeatStatus != null)
            {
                floorSeatStatus.text = isHoverPreview
                    ? $"正在预览「{displayed.Name}」· 点击左侧桌台即可锁定并操作"
                    : booked
                        ? "已为您预留席位，本局结束后自动进入牌桌"
                        : actionTarget.UnclaimedProfit > 0
                            ? $"本桌有待领赢款 {CoinAmount(actionTarget.UnclaimedProfit)}，立即入座自动领取"
                            : !controller.CanQueueSeat
                                ? (actionTarget.Stakes != null
                                    ? $"需余额在 {actionTarget.Stakes.Range} QM 之间，或等待上一手结算"
                                    : "请等待上一手结算")
                                : $"{actionTarget.Status} · 在座 {actionTarget.Guests.Count}/{actionTarget.Capacity} 席 · 可直接入座或继续旁观";
            }

            floorRoadmap?.Refresh(displayed);

            if (lastDisplayedInspectorTable == displayed && observedRevision == displayed.Revision)
                return;
            lastDisplayedInspectorTable = displayed;
            observedRevision = displayed.Revision;
            floorScene.Clear();
            BuildTableScene(floorScene, displayed);
        }

        private static string BuildTrendSummaryText(CasinoTable table)
        {
            TableRoadmap road = table.Roadmap;
            if (road != null && road.TotalRecorded > 0)
            {
                switch (table.Game)
                {
                    case GameKind.Baccarat:
                        return $"累计 {road.TotalRecorded} 局 · 庄 {road.BankerWins} / 闲 {road.PlayerWins} / 和 {road.Ties}" +
                               (road.BankerPairs + road.PlayerPairs > 0
                                   ? $" · 对子 {road.BankerPairs}/{road.PlayerPairs}"
                                   : string.Empty);
                    case GameKind.Roulette:
                    {
                        var recent = road.GetRecentRoulette(6)
                            .Select(r => $"{r.Number}({(r.IsZero ? "绿" : r.IsRed ? "红" : "黑")})");
                        return $"累计 {road.TotalRecorded} 局（红 {road.RouletteRedCount} / 黑 {road.RouletteBlackCount} / 零 {road.RouletteZeroCount}）· 最近：{string.Join(" · ", recent)}";
                    }
                    case GameKind.SicBo:
                    {
                        var recent = road.GetRecentSicBo(6).Select(s => $"{s.Badge}{s.Total}");
                        return $"累计 {road.TotalRecorded} 局（大 {road.SicBoBigCount} / 小 {road.SicBoSmallCount} / 围 {road.SicBoTripleCount}）· 最近：{string.Join(" · ", recent)}";
                    }
                    case GameKind.FanTan:
                        return $"累计 {road.TotalRecorded} 局 · 1番 {road.Fan1Count} / 2番 {road.Fan2Count} / 3番 {road.Fan3Count} / 4番 {road.Fan4Count}";
                }
            }

            if (table.History.Count > 0)
                return $"累计 {table.Rounds} 局 · 最新：{table.History[table.History.Count - 1]}";
            return table.Guests.Count > 0
                ? $"累计 {table.Rounds} 局 · 桌内 {table.Guests.Count} 位赌客正在准备中"
                : "暂无历史牌路 · 随时入座开启新靴";
        }

        private void UpdateLive()
        {
            if (root.style.display.value == DisplayStyle.None)
                return;
            RefreshHeader();
            if (lastPage == CasinoPage.Lobby)
                RefreshLobbyLiveStats();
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
            scene.Add(Txt($"在座 AI 赌客（{table.Guests.Count}/{table.Capacity} 席）", "floor-watch-section-label"));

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
                    if (guest != null)
                        tile.tooltip = guest.PersonaSummary;
                    tile.Add(Avatar(guest?.Number.ToString("00") ?? (seat.Name == "你" ? "你" : "–")));
                    tile.Add(Txt(seat.Name, "floor-guest-name"));
                    if (guest != null)
                        tile.Add(Txt(guest.PersonaLabel, "patron-persona-tag"));
                    tile.Add(Txt(HoldemSeatStatus(poker, index), "floor-seat-detail"));
                    tile.Add(Txt($"筹码 {PokerAmount(seat.Chips)}", "floor-seat-bankroll"));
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
            else if (table.Guests.Count > 0)
            {
                foreach (CasinoPatron guest in table.Guests)
                {
                    var tile = Box("floor-seat");
                    tile.tooltip = guest.PersonaSummary;
                    tile.Add(Avatar(guest.Number.ToString("00")));
                    tile.Add(Txt(guest.Name, "floor-guest-name"));
                    tile.Add(Txt(guest.PersonaLabel, "patron-persona-tag"));
                    string bankrollText = table.Stakes != null
                        ? $"筹码 {PokerAmount(guest.PokerChips)}"
                        : $"资金 {Amount(guest.Funds)} QM";
                    tile.Add(Txt(bankrollText, "floor-seat-bankroll"));
                    seats.Add(tile);
                }
            }
            else
            {
                var emptySeat = Box("floor-seat-empty");
                emptySeat.Add(Txt("当前暂无在座赌客 · 点击「立即入座」即可开局", "floor-seat-empty-text"));
                seats.Add(emptySeat);
            }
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
            foreach (string line in table.History.Reverse().Take(6))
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
            announcement = Box("win-ticker");
            announcement.name = "win-ticker";
            announcementText = Txt(string.Empty, "win-ticker-text");
            announcementText.name = "win-ticker-text";
            announcement.Add(announcementText);
            return announcement;
        }

        private void ShowAnnouncement()
        {
            if (announcementText == null)
                return;
            WinNotice notice = controller.Floor.Notice;
            announcementText.text = notice == null ? string.Empty
                : $"喜报 · {notice.Winner} 在 {notice.Table} 赢得 {CoinAmount(notice.Profit)}";
        }

        private static string PatronPlace(CasinoPatron guest) =>
            guest.Table != null ? $"{guest.Table.Name} · {Amount(guest.Funds)} QM" :
            guest.QueuedFor is GameKind waiting ? $"排队等待 {CasinoFloor.GameName(waiting)} · {Amount(guest.Funds)} QM" :
            $"在大厅走动 · {Amount(guest.Funds)} QM";
    }
}
