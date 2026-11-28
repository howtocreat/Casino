using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine.UIElements;

namespace Casino
{
    /// <summary>
    /// Reusable Macau Roadmap & Trend UI widget used both inside seated table pages
    /// and in the Casino Floor spectator panel. Updates incrementally in place.
    /// </summary>
    public sealed class RoadmapWidget : VisualElement
    {
        private const int BeadRows = TableRoadmap.DefaultRows;
        private const int BeadCols = 8;
        private const int BigRoadCols = 14;

        private readonly Label titleLabel;
        private readonly Label statsLabel;
        private readonly VisualElement roadsRow;
        private readonly VisualElement beadGrid;
        private readonly VisualElement bigRoadGrid;
        private readonly VisualElement trendSection;
        private readonly VisualElement trendStrip;
        private readonly Label hotColdLabel;

        private readonly (VisualElement Cell, Label Text, VisualElement BankerDot, VisualElement PlayerDot)[,] beadCells =
            new (VisualElement, Label, VisualElement, VisualElement)[BeadCols, BeadRows];
        private readonly (VisualElement Ring, Label Text, VisualElement TieSlash, VisualElement BankerDot, VisualElement PlayerDot)[,] bigCells =
            new (VisualElement, Label, VisualElement, VisualElement, VisualElement)[BigRoadCols, BeadRows];
        private readonly List<Label> stripBadges = new List<Label>(TableRoadmap.TrendStripLength);

        private GameKind? boundGame;
        private int lastRecordedCount = -1;
        private CasinoTable boundTable;

        public RoadmapWidget()
        {
            name = "table-roadmap";
            AddToClassList("roadmap-panel");

            var header = new VisualElement();
            header.AddToClassList("roadmap-header");
            titleLabel = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
            titleLabel.AddToClassList("roadmap-title");
            statsLabel = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
            statsLabel.name = "roadmap-stats";
            statsLabel.AddToClassList("roadmap-stats");
            header.Add(titleLabel);
            header.Add(statsLabel);
            Add(header);

            roadsRow = new VisualElement();
            roadsRow.AddToClassList("roadmap-roads");

            var beadWrap = new VisualElement();
            beadWrap.AddToClassList("roadmap-subbox");
            var beadCaption = new Label("珠盘路") { pickingMode = PickingMode.Ignore };
            beadCaption.AddToClassList("roadmap-caption");
            beadWrap.Add(beadCaption);
            beadGrid = new VisualElement { name = "roadmap-bead-plate" };
            beadGrid.AddToClassList("roadmap-grid");
            BuildBeadGrid();
            beadWrap.Add(beadGrid);

            var bigWrap = new VisualElement();
            bigWrap.AddToClassList("roadmap-subbox");
            bigWrap.AddToClassList("roadmap-subbox-grow");
            var bigCaption = new Label("大路") { pickingMode = PickingMode.Ignore };
            bigCaption.AddToClassList("roadmap-caption");
            bigWrap.Add(bigCaption);
            bigRoadGrid = new VisualElement { name = "roadmap-big-road" };
            bigRoadGrid.AddToClassList("roadmap-grid");
            BuildBigRoadGrid();
            var bigScroll = new ScrollView(ScrollViewMode.Horizontal);
            bigScroll.AddToClassList("roadmap-horizontal");
            bigScroll.Add(bigRoadGrid);
            bigWrap.Add(bigScroll);

            roadsRow.Add(beadWrap);
            roadsRow.Add(bigWrap);
            Add(roadsRow);

            trendSection = new VisualElement();
            trendSection.AddToClassList("roadmap-trends");
            trendStrip = new VisualElement { name = "roadmap-trend-strip" };
            trendStrip.AddToClassList("roadmap-strip");
            for (int i = 0; i < TableRoadmap.TrendStripLength; i++)
            {
                var badge = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
                badge.AddToClassList("roadmap-badge");
                trendStrip.Add(badge);
                stripBadges.Add(badge);
            }
            hotColdLabel = new Label { name = "roadmap-hot-cold", pickingMode = PickingMode.Ignore, enableRichText = false };
            hotColdLabel.AddToClassList("roadmap-hotcold");
            trendSection.Add(trendStrip);
            trendSection.Add(hotColdLabel);
            Add(trendSection);
        }

        private void BuildBeadGrid()
        {
            for (int c = 0; c < BeadCols; c++)
            {
                var col = new VisualElement();
                col.AddToClassList("roadmap-col");
                for (int r = 0; r < BeadRows; r++)
                {
                    var cell = new VisualElement();
                    cell.AddToClassList("roadmap-cell");
                    var marker = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
                    marker.AddToClassList("bead-marker");
                    var bDot = new VisualElement { pickingMode = PickingMode.Ignore };
                    bDot.AddToClassList("pair-dot");
                    bDot.AddToClassList("pair-dot-banker");
                    var pDot = new VisualElement { pickingMode = PickingMode.Ignore };
                    pDot.AddToClassList("pair-dot");
                    pDot.AddToClassList("pair-dot-player");
                    cell.Add(marker);
                    cell.Add(bDot);
                    cell.Add(pDot);
                    col.Add(cell);
                    beadCells[c, r] = (cell, marker, bDot, pDot);
                }
                beadGrid.Add(col);
            }
        }

        private void BuildBigRoadGrid()
        {
            for (int c = 0; c < BigRoadCols; c++)
            {
                var col = new VisualElement();
                col.AddToClassList("roadmap-col");
                for (int r = 0; r < BeadRows; r++)
                {
                    var cell = new VisualElement();
                    cell.AddToClassList("roadmap-cell");
                    var ring = new VisualElement { pickingMode = PickingMode.Ignore };
                    ring.AddToClassList("bigroad-ring");
                    var text = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
                    text.AddToClassList("bigroad-text");
                    var slash = new VisualElement { pickingMode = PickingMode.Ignore };
                    slash.AddToClassList("bigroad-tie-slash");
                    var bankerDot = new VisualElement { pickingMode = PickingMode.Ignore };
                    bankerDot.AddToClassList("pair-dot");
                    bankerDot.AddToClassList("pair-dot-banker");
                    var playerDot = new VisualElement { pickingMode = PickingMode.Ignore };
                    playerDot.AddToClassList("pair-dot");
                    playerDot.AddToClassList("pair-dot-player");
                    ring.Add(text);
                    ring.Add(slash);
                    ring.Add(bankerDot);
                    ring.Add(playerDot);
                    cell.Add(ring);
                    col.Add(cell);
                    bigCells[c, r] = (ring, text, slash, bankerDot, playerDot);
                }
                bigRoadGrid.Add(col);
            }
        }

        internal void Refresh(CasinoTable table)
        {
            if (table == null || !table.Roadmap.HasRoadmap)
            {
                style.display = DisplayStyle.None;
                boundTable = null;
                return;
            }

            style.display = DisplayStyle.Flex;
            TableRoadmap roadmap = table.Roadmap;
            if (boundTable == table && boundGame == table.Game && lastRecordedCount == roadmap.TotalRecorded)
                return;

            boundTable = table;
            boundGame = table.Game;
            lastRecordedCount = roadmap.TotalRecorded;

            bool isRoadGame = table.Game is GameKind.Baccarat or GameKind.FanTan;
            roadsRow.style.display = isRoadGame ? DisplayStyle.Flex : DisplayStyle.None;
            trendSection.style.display = isRoadGame ? DisplayStyle.None : DisplayStyle.Flex;

            switch (table.Game)
            {
                case GameKind.Baccarat:
                    titleLabel.text = "澳门路单 · 珠盘路 / 大路";
                    statsLabel.text = $"共 {roadmap.TotalRecorded} 局  ·  庄 {roadmap.BankerWins}  闲 {roadmap.PlayerWins}  和 {roadmap.Ties}  ·  庄对 {roadmap.BankerPairs}  闲对 {roadmap.PlayerPairs}";
                    PopulateBeadAndBigRoad(roadmap, showFanNumberInBigRoad: false);
                    break;

                case GameKind.FanTan:
                    titleLabel.text = "番摊路单 · 珠盘路 / 大路";
                    statsLabel.text = $"共 {roadmap.TotalRecorded} 局  ·  1番 {roadmap.Fan1Count}  ·  2番 {roadmap.Fan2Count}  ·  3番 {roadmap.Fan3Count}  ·  4番 {roadmap.Fan4Count}";
                    PopulateBeadAndBigRoad(roadmap, showFanNumberInBigRoad: true);
                    break;

                case GameKind.Roulette:
                    titleLabel.text = "单零轮盘 · 近 20 局走势与冷热号";
                    statsLabel.text = $"共 {roadmap.TotalRecorded} 局  ·  红 {roadmap.RouletteRedCount}  ·  黑 {roadmap.RouletteBlackCount}  ·  零 {roadmap.RouletteZeroCount}";
                    PopulateRouletteTrends(roadmap);
                    break;

                case GameKind.SicBo:
                    titleLabel.text = "澳门骰宝 · 近 20 局走势与冷热统计";
                    statsLabel.text = $"共 {roadmap.TotalRecorded} 局  ·  大 {roadmap.SicBoBigCount}  ·  小 {roadmap.SicBoSmallCount}  ·  全骰 {roadmap.SicBoTripleCount}";
                    PopulateSicBoTrends(roadmap);
                    break;
            }
        }

        private void PopulateBeadAndBigRoad(TableRoadmap roadmap, bool showFanNumberInBigRoad)
        {
            BeadPlateCell[,] beads = roadmap.BuildBeadPlate(BeadCols, BeadRows);
            for (int c = 0; c < BeadCols; c++)
            {
                for (int r = 0; r < BeadRows; r++)
                {
                    BeadPlateCell data = beads[c, r];
                    var slot = beadCells[c, r];
                    slot.Text.style.display = data.IsEmpty ? DisplayStyle.None : DisplayStyle.Flex;
                    slot.BankerDot.style.display = !data.IsEmpty && data.BankerPair ? DisplayStyle.Flex : DisplayStyle.None;
                    slot.PlayerDot.style.display = !data.IsEmpty && data.PlayerPair ? DisplayStyle.Flex : DisplayStyle.None;
                    if (data.IsEmpty)
                        continue;

                    slot.Text.text = data.Label;
                    ApplySideClasses(slot.Text, data.Side);
                }
            }

            BigRoadCell[,] big = roadmap.BuildBigRoad(BigRoadCols, BeadRows);
            for (int c = 0; c < BigRoadCols; c++)
            {
                for (int r = 0; r < BeadRows; r++)
                {
                    BigRoadCell data = big[c, r];
                    var slot = bigCells[c, r];
                    slot.Ring.style.display = data.IsEmpty ? DisplayStyle.None : DisplayStyle.Flex;
                    if (data.IsEmpty)
                        continue;

                    ApplySideClasses(slot.Ring, data.Side);
                    slot.TieSlash.style.display = data.TieCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                    slot.BankerDot.style.display = data.BankerPair ? DisplayStyle.Flex : DisplayStyle.None;
                    slot.PlayerDot.style.display = data.PlayerPair ? DisplayStyle.Flex : DisplayStyle.None;
                    slot.Text.text = data.TieCount > 1
                        ? data.TieCount.ToString(CultureInfo.InvariantCulture)
                        : (showFanNumberInBigRoad ? data.Label : string.Empty);
                }
            }
        }

        private void PopulateRouletteTrends(TableRoadmap roadmap)
        {
            IReadOnlyList<RouletteHistoryItem> recent = roadmap.GetRecentRoulette(TableRoadmap.TrendStripLength);
            for (int i = 0; i < stripBadges.Count; i++)
            {
                Label badge = stripBadges[i];
                if (i >= recent.Count)
                {
                    badge.text = "·";
                    badge.EnableInClassList("badge-red", false);
                    badge.EnableInClassList("badge-black", false);
                    badge.EnableInClassList("badge-green", false);
                    badge.EnableInClassList("badge-latest", false);
                    badge.EnableInClassList("badge-empty", true);
                    continue;
                }

                RouletteHistoryItem item = recent[i];
                badge.text = item.Number.ToString(CultureInfo.InvariantCulture);
                badge.EnableInClassList("badge-empty", false);
                badge.EnableInClassList("badge-green", item.IsZero);
                badge.EnableInClassList("badge-red", item.IsRed);
                badge.EnableInClassList("badge-black", !item.IsZero && !item.IsRed);
                badge.EnableInClassList("badge-latest", i == recent.Count - 1);
            }

            if (roadmap.TotalRecorded == 0)
            {
                hotColdLabel.text = "暂无开奖记录，开盘结算后自动统计冷热号码。";
                return;
            }

            string hot = string.Join("  ", roadmap.GetRouletteHotNumbers(4).Select(s => $"{s.Label}({s.Count})"));
            string cold = string.Join("  ", roadmap.GetRouletteColdNumbers(4).Select(s => $"{s.Label}({s.Count})"));
            hotColdLabel.text = $"热号：{hot}    ·    冷号：{cold}";
        }

        private void PopulateSicBoTrends(TableRoadmap roadmap)
        {
            IReadOnlyList<SicBoHistoryItem> recent = roadmap.GetRecentSicBo(TableRoadmap.TrendStripLength);
            for (int i = 0; i < stripBadges.Count; i++)
            {
                Label badge = stripBadges[i];
                if (i >= recent.Count)
                {
                    badge.text = "·";
                    badge.EnableInClassList("badge-red", false);
                    badge.EnableInClassList("badge-black", false);
                    badge.EnableInClassList("badge-green", false);
                    badge.EnableInClassList("badge-latest", false);
                    badge.EnableInClassList("badge-empty", true);
                    continue;
                }

                SicBoHistoryItem item = recent[i];
                badge.text = $"{item.Total}{item.Badge}";
                badge.EnableInClassList("badge-empty", false);
                badge.EnableInClassList("badge-green", item.IsTriple);
                badge.EnableInClassList("badge-red", item.IsBig);
                badge.EnableInClassList("badge-black", item.IsSmall);
                badge.EnableInClassList("badge-latest", i == recent.Count - 1);
            }

            if (roadmap.TotalRecorded == 0)
            {
                hotColdLabel.text = "暂无掷骰记录，开盅结算后自动统计冷热骰面与常开点数。";
                return;
            }

            string hotFaces = string.Join("  ", roadmap.GetSicBoHotFaces(3).Select(s => $"{s.Label}({s.Count})"));
            string coldFaces = string.Join("  ", roadmap.GetSicBoColdFaces(3).Select(s => $"{s.Label}({s.Count})"));
            string hotTotals = string.Join("  ", roadmap.GetSicBoHotTotals(3).Select(s => $"{s.Label}({s.Count})"));
            hotColdLabel.text = $"热骰：{hotFaces}  ·  冷骰：{coldFaces}  ·  常开和值：{hotTotals}";
        }

        private static void ApplySideClasses(VisualElement el, RoadmapSide side)
        {
            el.EnableInClassList("road-banker", side is RoadmapSide.Banker or RoadmapSide.Fan3);
            el.EnableInClassList("road-player", side is RoadmapSide.Player or RoadmapSide.Fan4);
            el.EnableInClassList("road-tie", side is RoadmapSide.Tie or RoadmapSide.Fan2);
            el.EnableInClassList("road-gold", side == RoadmapSide.Fan1);
        }
    }
}
