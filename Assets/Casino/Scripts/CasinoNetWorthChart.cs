using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    internal sealed class CasinoNetWorthChart : VisualElement
    {
        private static readonly Color32 Champagne = new Color32(245, 215, 138, 255);
        private static readonly Color32 Grid = new Color32(166, 184, 173, 40);
        private static readonly Color32 Baseline = new Color32(216, 178, 92, 135);
        private static readonly Color32 FillTop = new Color32(216, 178, 92, 76);
        private static readonly Color32 FillBottom = new Color32(216, 178, 92, 0);
        private const float FirstGrid = .15f;
        private const float LastGrid = .85f;

        private readonly VisualElement grid = new VisualElement();
        private readonly VisualElement area = new VisualElement();
        private readonly VisualElement line = new VisualElement();
        private readonly Label empty = new Label("完成一局后显示走势 · 虚线为初始资金");
        private readonly Label[] values = { new Label(), new Label(), new Label() };
        private readonly Label roundCount = new Label();
        private RoundRecord latestRound;
        private int previousCount = -1;
        private float startingY;
        private float[] points = Array.Empty<float>();

        internal CasinoNetWorthChart(CasinoController controller)
        {
            name = "solo-net-worth-chart";
            AddToClassList("net-worth-chart");
            var title = new Label("单机 QM 币净值走势");
            title.AddToClassList("play-title");
            title.tooltip = "从 10,000 QM 基准按结算顺序累计单机每局净额，礼金与兑换不计入。";
            Add(title);

            var plot = new VisualElement();
            plot.AddToClassList("net-worth-plot");
            Add(plot);
            foreach (VisualElement layer in new[] { grid, area, line })
            {
                layer.AddToClassList("net-worth-layer");
                layer.pickingMode = PickingMode.Ignore;
                plot.Add(layer);
            }
            grid.generateVisualContent += DrawGrid;
            area.generateVisualContent += DrawArea;
            line.generateVisualContent += DrawLine;

            empty.AddToClassList("net-worth-empty");
            plot.Add(empty);
            for (int i = 0; i < values.Length; i++)
            {
                Label value = values[i];
                value.AddToClassList("net-worth-y");
                value.style.top = Length.Percent(GridY(i) * 100);
                plot.Add(value);
            }

            var rounds = new VisualElement();
            rounds.AddToClassList("net-worth-x");
            rounds.Add(new Label("0 局"));
            rounds.Add(roundCount);
            Add(rounds);
            roundCount.AddToClassList("shell-truncate");
            void Refresh() => SetRecords(controller.Records);
            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                controller.Changed += Refresh;
                Refresh();
            });
            RegisterCallback<DetachFromPanelEvent>(_ => controller.Changed -= Refresh);
            Refresh();
        }

        internal void SetRecords(IReadOnlyList<RoundRecord> records)
        {
            int count = records.Count;
            RoundRecord latest = count > 0 ? records[0] : null;
            if (previousCount == count && ReferenceEquals(latestRound, latest))
                return;
            previousCount = count;
            latestRound = latest;

            decimal starting = Session.StartingChips;
            decimal min = starting;
            decimal max = starting;
            decimal balance = starting;
            var balances = new decimal[count + 1];
            balances[0] = balance;
            for (int i = 1; i <= count; i++)
            {
                balance += records[count - i].Profit;
                balances[i] = balance;
                min = Math.Min(min, balance);
                max = Math.Max(max, balance);
            }
            decimal padding = Math.Max(10m, (max - min) * .08m);
            max += padding;
            min -= padding;
            float Project(decimal value) => Mathf.Lerp(FirstGrid, LastGrid, (float)((max - value) / (max - min)));
            startingY = Project(starting);
            points = Array.ConvertAll(balances, Project);
            SetTick(0, max);
            SetTick(1, (max + min) / 2);
            SetTick(2, min);
            void SetTick(int index, decimal value)
            {
                values[index].text = Tick(value, max - min);
                values[index].tooltip = $"{value:#,0.##} QM";
            }
            roundCount.text = $"{count:N0} 局";
            roundCount.style.display = count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            empty.style.display = count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            grid.MarkDirtyRepaint();
            area.MarkDirtyRepaint();
            line.MarkDirtyRepaint();
        }

        private static string Tick(decimal value, decimal span)
        {
            if (Math.Abs(value) >= 1_000_000m)
                return $"{value / 1_000_000m:0.##}M";
            if (Math.Abs(value) < 1_000m)
                return $"{value:0.#}";
            return (value / 1_000m).ToString(span < 500m ? "0.##" : "0.#") + "k";
        }

        private static float GridY(int index) => Mathf.Lerp(FirstGrid, LastGrid, index * .5f);

        private void DrawGrid(MeshGenerationContext context)
        {
            Rect bounds = grid.contentRect;
            var pen = context.painter2D;
            pen.lineWidth = 1;
            pen.strokeColor = Grid;
            for (int i = 0; i < values.Length; i++)
                Stroke(pen, bounds, 0, 1, GridY(i));

            pen.strokeColor = Baseline;
            float dashedWidth = Mathf.Max(1, bounds.width);
            for (float x = 0; x < bounds.width; x += 12)
                Stroke(pen, bounds, x / dashedWidth, Mathf.Min(x + 6, bounds.width) / dashedWidth, startingY);
        }

        private static void Stroke(Painter2D pen, Rect bounds, float from, float to, float y)
        {
            pen.BeginPath();
            pen.MoveTo(Project(bounds, from, y));
            pen.LineTo(Project(bounds, to, y));
            pen.Stroke();
        }

        private void DrawArea(MeshGenerationContext context)
        {
            // Mesh colors interpolate from the curve to the plot floor. Batch to stay within UI Toolkit's index limit.
            Rect bounds = area.contentRect;
            int segments = points.Length - 1;
            for (int start = 0; start < segments; start += 8000)
            {
                int count = Math.Min(8000, segments - start);
                MeshWriteData mesh = context.Allocate((count + 1) * 2, count * 6);
                for (int i = 0; i <= count; i++)
                {
                    int index = start + i;
                    float x = index / (float)segments;
                    mesh.SetNextVertex(VertexAt(Project(bounds, x, points[index]), FillTop));
                    mesh.SetNextVertex(VertexAt(Project(bounds, x, 1), FillBottom));
                }
                for (int i = 0; i < count * 2; i += 2)
                {
                    mesh.SetNextIndex((ushort)i);
                    mesh.SetNextIndex((ushort)(i + 2));
                    mesh.SetNextIndex((ushort)(i + 1));
                    mesh.SetNextIndex((ushort)(i + 2));
                    mesh.SetNextIndex((ushort)(i + 3));
                    mesh.SetNextIndex((ushort)(i + 1));
                }
            }
        }

        private void DrawLine(MeshGenerationContext context)
        {
            if (points.Length < 2)
                return;
            Rect bounds = line.contentRect;
            var pen = context.painter2D;
            pen.strokeColor = Champagne;
            pen.lineWidth = 2;
            pen.lineJoin = LineJoin.Round;
            pen.BeginPath();
            pen.MoveTo(Project(bounds, 0, points[0]));
            for (int i = 1; i < points.Length; i++)
                pen.LineTo(Project(bounds, i / (float)(points.Length - 1), points[i]));
            pen.Stroke();
        }

        private static Vector2 Project(Rect bounds, float x, float y) => new Vector2(bounds.x + x * bounds.width, bounds.y + y * bounds.height);

        private static Vertex VertexAt(Vector2 point, Color32 color) => new Vertex
        {
            position = new Vector3(point.x, point.y, Vertex.nearZ), tint = color
        };
    }
}
