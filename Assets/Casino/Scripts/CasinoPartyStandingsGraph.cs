using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    internal sealed class PartyStandingsGraph : VisualElement
    {
        private static readonly Color32[] Palette =
        {
            new Color32(245, 215, 138, 255), new Color32(74, 163, 255, 255),
            new Color32(47, 191, 131, 255), new Color32(255, 107, 107, 255),
            new Color32(183, 124, 255, 255), new Color32(255, 159, 67, 255),
            new Color32(72, 219, 251, 255), new Color32(243, 104, 224, 255)
        };
        private static readonly Color Gold = new Color32(245, 215, 138, 255);
        private static readonly Color Grid = new Color32(93, 102, 117, 100);
        private static readonly Color Baseline = new Color32(154, 164, 180, 220);

        private readonly VisualElement plot = new VisualElement();
        private readonly Label detail;
        private readonly IReadOnlyList<ChipHistoryPoint> points;
        private readonly int[] players;
        private readonly Label[] amounts;
        private readonly int[] elimination = new int[HoldemPartyServer.MaxPlayers];
        private readonly float[] eliminationOffset = new float[HoldemPartyServer.MaxPlayers];
        private readonly int winner;
        private readonly int peak;
        private readonly long initial;
        private readonly long maximum;
        private int selected;
        private int visibleHand = -1;

        internal PartyStandingsGraph(PartySnapshot state, int selectedHand, Action<int> onSelect)
        {
            points = state.ChipHistory;
            players = Enumerable.Range(0, HoldemPartyServer.MaxPlayers).Where(seat => points[0].Stacks[seat].HasValue).ToArray();
            var champion = state.Standings.FirstOrDefault(row => row.Rank == 1);
            winner = champion?.Seat ?? players[0];
            initial = state.Settings.StartingChips;
            maximum = initial;
            long winnerMax = -1;
            Array.Fill(elimination, -1);
            for (int hand = 0; hand < points.Count; hand++)
            {
                foreach (int seat in players)
                {
                    if (points[hand].Stacks[seat] is not long chips)
                        continue;
                    maximum = Math.Max(chips, maximum);
                    if (seat == winner && chips > winnerMax)
                    {
                        winnerMax = chips;
                        peak = hand;
                    }
                    if (chips == 0 && elimination[seat] < 0)
                        elimination[seat] = hand;
                }
            }
            foreach (var tied in players.Where(seat => elimination[seat] >= 0).GroupBy(seat => elimination[seat]))
            {
                int index = 0;
                float center = (tied.Count() - 1) * 0.5f;
                foreach (int seat in tied)
                    eliminationOffset[seat] = (index++ - center) * 8;
            }
            selected = selectedHand < 0 ? points.Count - 1 : Math.Clamp(selectedHand, 0, points.Count - 1);

            AddToClassList("party-history");
            var heading = new VisualElement();
            heading.AddToClassList("party-row");
            heading.AddToClassList("party-history-heading");
            heading.Add(Text("玩家筹码走势", "party-history-title"));
            heading.Add(Text($"虚线 · 初始 {initial:N0}   ◆ 冠军峰值   × 出局", "party-history-note"));
            Add(heading);
            plot.AddToClassList("party-history-plot");
            Add(plot);
            plot.generateVisualContent += Draw;
            plot.Add(Text($"{maximum:N0}", "party-history-y party-history-max"));
            plot.Add(Text("0", "party-history-y party-history-zero"));
            plot.Add(Text("第 0 手", "party-history-x party-history-start"));
            if (points.Count > 1)
                plot.Add(Text($"第 {points[^1].HandIndex:N0} 手", "party-history-x party-history-end"));
            plot.RegisterCallback<PointerMoveEvent>(evt => ShowHand(HandAt(evt.localPosition.x)));
            plot.RegisterCallback<PointerLeaveEvent>(_ => ShowHand(selected));
            plot.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0)
                    return;
                selected = HandAt(evt.localPosition.x);
                ShowHand(selected);
                onSelect(selected);
            });

            detail = Text(string.Empty, "party-history-detail");
            Add(detail);
            var legend = new VisualElement();
            legend.AddToClassList("party-row");
            legend.AddToClassList("party-history-legend");
            amounts = new Label[players.Length];
            for (int index = 0; index < players.Length; index++)
            {
                int seat = players[index];
                var item = new VisualElement();
                item.AddToClassList("party-row");
                item.AddToClassList("party-history-key");
                var swatch = new VisualElement { pickingMode = PickingMode.Ignore };
                swatch.AddToClassList("party-history-swatch");
                swatch.style.backgroundColor = new StyleColor(Palette[seat]);
                item.Add(swatch);
                string name = state.Seats[seat].Profile?.Nickname ?? $"座位 {seat + 1}";
                var label = Text(name, "party-history-name");
                label.tooltip = name;
                item.Add(label);
                amounts[index] = Text(string.Empty, "party-history-value");
                item.Add(amounts[index]);
                legend.Add(item);
            }
            Add(legend);
            ShowHand(selected);
        }

        private static Label Text(string value, string classes)
        {
            var label = new Label(value) { enableRichText = false, pickingMode = PickingMode.Ignore };
            foreach (string style in classes.Split(' '))
                label.AddToClassList(style);
            label.AddToClassList("party-ellipsis");
            return label;
        }

        private Rect Area => new Rect(88, 12, Mathf.Max(1, plot.contentRect.width - 112), Mathf.Max(1, plot.contentRect.height - 44));

        private int HandAt(float x)
        {
            Rect area = Area;
            return Mathf.RoundToInt(Mathf.Clamp01((x - area.xMin) / area.width) * (points.Count - 1));
        }

        private void ShowHand(int index)
        {
            if (index == visibleHand)
                return;
            visibleHand = index;
            detail.text = $"第 {points[index].HandIndex:N0} 手 · 筹码";
            for (int i = 0; i < players.Length; i++)
                amounts[i].text = points[index].Stacks[players[i]]?.ToString("N0") ?? "—";
            plot.MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            if (plot.contentRect.width < 128)
                return;
            Rect area = Area;
            Painter2D pen = context.painter2D;
            float X(int hand) => area.xMin + hand / (float)Math.Max(1, points.Count - 1) * area.width;
            float Y(long chips) => area.yMax - (float)(chips / (double)maximum) * area.height;
            Vector2 Point(int hand, long chips) => new Vector2(X(hand), Y(chips));
            for (int level = 0; level <= 4; level++)
            {
                float y = Mathf.Lerp(area.yMin, area.yMax, level / 4f);
                Stroke(pen, new Vector2(area.xMin, y), new Vector2(area.xMax, y), Grid, 1);
            }
            float yInitial = Y(initial);
            for (float x = area.xMin; x < area.xMax; x += 12)
                Stroke(pen, new Vector2(x, yInitial), new Vector2(Mathf.Min(x + 7, area.xMax), yInitial), Baseline, 1);

            foreach (int seat in players)
            {
                pen.strokeColor = Palette[seat];
                pen.lineWidth = 2;
                pen.BeginPath();
                bool connected = false;
                for (int hand = 0; hand < points.Count; hand++)
                {
                    if (points[hand].Stacks[seat] is not long chips)
                    {
                        connected = false;
                        continue;
                    }
                    if (connected)
                        pen.LineTo(Point(hand, chips));
                    else
                        pen.MoveTo(Point(hand, chips));
                    connected = true;
                }
                pen.Stroke();
            }

            float xActive = X(visibleHand);
            Stroke(pen, new Vector2(xActive, area.yMin), new Vector2(xActive, area.yMax), Baseline, 1);
            foreach (int seat in players)
            {
                if (points[visibleHand].Stacks[seat] is long amount)
                    PartyInk.Oval(pen, Point(visibleHand, amount), 3, 3, Palette[seat]);
                if (elimination[seat] < 0)
                    continue;
                Vector2 p = Point(elimination[seat], 0) + Vector2.right * eliminationOffset[seat];
                Stroke(pen, p + new Vector2(-4, -4), p + new Vector2(4, 4), Palette[seat], 2);
                Stroke(pen, p + new Vector2(-4, 4), p + new Vector2(4, -4), Palette[seat], 2);
            }
            if (points[peak].Stacks[winner] is long peakChips)
            {
                Vector2 p = Point(peak, peakChips);
                PartyInk.Shape(pen, Gold, new Color32(10, 13, 18, 255), 1.5f,
                    p + new Vector2(0, -7), p + new Vector2(7, 0), p + new Vector2(0, 7), p + new Vector2(-7, 0));
            }
        }

        private static void Stroke(Painter2D pen, Vector2 start, Vector2 end, Color color, float width)
        {
            pen.strokeColor = color;
            pen.lineWidth = width;
            pen.BeginPath();
            pen.MoveTo(start);
            pen.LineTo(end);
            pen.Stroke();
        }
    }
}
