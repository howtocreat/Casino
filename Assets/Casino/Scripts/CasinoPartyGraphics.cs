using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    internal static class PartyInk
    {
        internal static Color Gold => new Color32(227, 184, 109, 255);
        internal static Color Water => new Color32(121, 218, 241, 255);
        internal static Color Cream => new Color32(250, 230, 186, 255);

        internal static void Oval(Painter2D pen, Vector2 center, float x, float y, Color fill, Color stroke = default, float line = 0)
        {
            const float control = .55228475f;
            float h = x * control;
            float v = y * control;
            pen.BeginPath();
            pen.MoveTo(center + new Vector2(x, 0));
            pen.BezierCurveTo(center + new Vector2(x, v), center + new Vector2(h, y), center + new Vector2(0, y));
            pen.BezierCurveTo(center + new Vector2(-h, y), center + new Vector2(-x, v), center + new Vector2(-x, 0));
            pen.BezierCurveTo(center + new Vector2(-x, -v), center + new Vector2(-h, -y), center + new Vector2(0, -y));
            pen.BezierCurveTo(center + new Vector2(h, -y), center + new Vector2(x, -v), center + new Vector2(x, 0));
            pen.ClosePath();
            Finish(pen, fill, stroke, line);
        }

        internal static void Shape(Painter2D pen, Color fill, Color stroke, float line, params Vector2[] points)
        {
            pen.BeginPath();
            pen.MoveTo(points[0]);
            for (int index = 1; index < points.Length; index++)
                pen.LineTo(points[index]);
            if (fill.a > 0)
                pen.ClosePath();
            Finish(pen, fill, stroke, line);
        }

        private static void Finish(Painter2D pen, Color fill, Color stroke, float line)
        {
            if (fill.a > 0)
            {
                pen.fillColor = fill;
                pen.Fill();
            }
            if (line > 0)
            {
                pen.lineWidth = line;
                pen.strokeColor = stroke;
                pen.Stroke();
            }
        }
    }

    internal sealed class PartyFelt : VisualElement
    {
        internal PartyFelt()
        {
            AddToClassList("party-felt-art");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
        }

        private void Paint(MeshGenerationContext context)
        {
            Vector2 center = contentRect.center;
            float x = center.x - 15;
            float y = center.y - 28;
            if (x < 65 || y < 65)
                return;
            Painter2D pen = context.painter2D;
            PartyInk.Oval(pen, center + new Vector2(0, 10), x + 6, y + 1, new Color32(6, 16, 13, 180));
            PartyInk.Oval(pen, center, x, y, new Color32(55, 43, 29, 255), new Color32(142, 102, 53, 255), 2);
            PartyInk.Oval(pen, center, x - 5, y - 5, new Color32(30, 35, 26, 255), PartyInk.Gold, 2);
            PartyInk.Oval(pen, center, x - 16, y - 16, new Color32(22, 61, 43, 255), new Color32(165, 123, 66, 255), 2);
            for (int i = 1; i <= 16; i++)
            {
                float t = i / 16f;
                PartyInk.Oval(pen, center, (x - 16) * (1 - t * .058f), (y - 16) * (1 - t * .26f),
                    Color.Lerp(new Color32(22, 61, 43, 255), new Color32(31, 81, 59, 255), t));
            }
            PartyInk.Oval(pen, center, x * .71f, y * .61f, Color.clear, new Color32(127, 141, 93, 150), 1.35f);
            PartyInk.Oval(pen, center, x * .70f, y * .59f, Color.clear, new Color32(105, 123, 79, 115), .65f);
        }
    }

    internal sealed class PartyChipColumn : VisualElement
    {
        private static readonly Color32[] Colors =
        {
            new Color32(224, 226, 213, 255), new Color32(180, 66, 68, 255), new Color32(80, 159, 206, 255),
            new Color32(162, 113, 205, 255), new Color32(61, 171, 117, 255), new Color32(219, 132, 60, 255),
            new Color32(84, 101, 118, 255), new Color32(48, 147, 146, 255), new Color32(147, 85, 130, 255)
        };

        internal PartyChipColumn(int index, long count)
        {
            int denomination = ChipStackAllocator.Denominations[index];
            tooltip = $"{denomination:N0} 面额 · {count:N0} 枚";
            AddToClassList("party-chip-column");
            generateVisualContent += context =>
            {
                int tiers = count <= 0 ? 1 : Math.Min(6, 1 + (int)Math.Log(count, 2));
                Vector2 point = new Vector2(contentRect.center.x, contentRect.yMax - 4);
                Color color = Colors[index];
                if (count == 0)
                    color.a = .35f;
                for (int tier = 0; tier < tiers; tier++)
                    DrawChip(context.painter2D, point - Vector2.up * (tier * 2.3f), color, denomination >= 5000, 1);
            };
        }

        internal static void DrawChip(Painter2D pen, Vector2 point, Color color, bool plaque, float scale)
        {
            Color shade = color * new Color(.54f, .56f, .57f, 1);
            Color edge = Color.Lerp(color, PartyInk.Cream, .6f);
            edge.a = color.a;
            if (plaque)
            {
                Vector2 Angle(float x, float y) => point + new Vector2(x * scale, y * scale);
                PartyInk.Shape(pen, shade, edge, .55f * scale, Angle(-9, 1), Angle(7, 1), Angle(10, -2), Angle(10, -5),
                    Angle(-6, -5), Angle(-9, -2));
                PartyInk.Shape(pen, color, edge, .6f * scale, Angle(-9, -2), Angle(7, -2), Angle(10, -5), Angle(-6, -5));
                return;
            }
            PartyInk.Oval(pen, point + Vector2.up * scale, 8 * scale, 3.1f * scale, shade, edge, .65f * scale);
            PartyInk.Oval(pen, point - Vector2.up * scale, 8 * scale, 3.1f * scale, color, edge, .7f * scale);
            PartyInk.Oval(pen, point - Vector2.up * scale, 4.6f * scale, 1.7f * scale, Color.clear, edge, .55f * scale);
            for (int index = -1; index <= 1; index++)
                PartyInk.Oval(pen, point + new Vector2(index * 4.9f, 2.3f) * scale, .9f * scale, .45f * scale, edge);
        }
    }

    internal enum PartyMotionKind { Flowers, Coffee, Champagne, Egg, IceWater, Fan, Change, Payout }

    internal sealed class PartyMotion : VisualElement
    {
        private readonly Vector2 from;
        private readonly Vector2 to;
        private readonly PartyMotionKind kind;
        private readonly float duration;
        private float start;

        internal PartyMotion(Vector2 from, Vector2 target, PartyMotionKind kind, float duration)
        {
            this.from = from;
            to = target;
            this.kind = kind;
            this.duration = duration;
            AddToClassList("party-effects");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
        }

        internal void Start()
        {
            start = Time.realtimeSinceStartup;
            schedule.Execute(() =>
            {
                if (Time.realtimeSinceStartup - start >= duration)
                    RemoveFromHierarchy();
                else
                    MarkDirtyRepaint();
            }).Every(16);
        }

        private void Paint(MeshGenerationContext context)
        {
            float age = Time.realtimeSinceStartup - start;
            float flight = Mathf.Clamp01(age / .55f);
            float impact = Mathf.Clamp01((age - .55f) / (duration - .55f));
            Vector2 point = Vector2.Lerp(from, to, flight) - Vector2.up * (Mathf.Sin(flight * Mathf.PI) * 68);
            Painter2D pen = context.painter2D;
            Color gold = PartyInk.Gold;
            Color water = PartyInk.Water;
            Color cream = PartyInk.Cream;

            switch (kind)
            {
                case PartyMotionKind.Flowers:
                    DrawFlowers(pen, point, flight, impact);
                    break;
                case PartyMotionKind.Coffee:
                    point = Vector2.Lerp(from, to, 1 - Mathf.Pow(1 - flight, 3));
                    PartyInk.Oval(pen, point + new Vector2(13, -2), 6, 6, Color.clear, gold, 2);
                    PartyInk.Oval(pen, point, 14, 9, gold);
                    PartyInk.Oval(pen, point + new Vector2(0, -6), 14, 4, new Color32(85, 47, 29, 255), cream, 1);
                    Burst(pen, point - Vector2.up * 13, cream, impact, 5, 24, upward: true);
                    break;
                case PartyMotionKind.Champagne:
                    DrawGlass(pen, point + new Vector2(-17 + flight * 8, 0), 1);
                    DrawGlass(pen, point + new Vector2(17 - flight * 8, 0), -1);
                    Burst(pen, point - Vector2.up * 12, gold, impact, 10, 38, upward: true);
                    break;
                case PartyMotionKind.Egg:
                    DrawEgg(pen, point, flight, impact);
                    break;
                case PartyMotionKind.IceWater:
                    DrawBucket(pen, point, flight, impact);
                    break;
                case PartyMotionKind.Fan:
                    var ribs = new Vector2[8];
                    ribs[0] = point;
                    for (int i = 1; i < ribs.Length; i++)
                    {
                        float arc = Mathf.Lerp(-2.65f, -.49f, (i - 1) / 6f) + impact * 2.1f;
                        ribs[i] = point + new Vector2(Mathf.Cos(arc), Mathf.Sin(arc)) * 27;
                    }
                    PartyInk.Shape(pen, new Color32(133, 42, 54, 255), gold, 1.3f, ribs);
                    for (int i = 1; i < ribs.Length; i++)
                        PartyInk.Shape(pen, Color.clear, gold, .65f, point, ribs[i]);
                    Burst(pen, point, cream, impact, 7, 35);
                    break;
                case PartyMotionKind.Change:
                case PartyMotionKind.Payout:
                    for (int i = 0; i < 6; i++)
                    {
                        Vector2 offset = new Vector2((i - 2.5f) * 13, Mathf.Abs(i - 2.5f) * 4 - 9);
                        Vector2 chip = point + offset * (kind == PartyMotionKind.Change ? Mathf.Clamp01(age / .55f) : 1 - .8f * impact);
                        PartyChipColumn.DrawChip(pen, chip, i % 2 == 0 ? gold : water, i == 0, 1.2f);
                    }
                    break;
            }
        }

        private static void DrawFlowers(Painter2D pen, Vector2 point, float flight, float impact)
        {
            PartyInk.Shape(pen, new Color32(233, 207, 147, 255), PartyInk.Gold, 1.3f,
                point + new Vector2(-17, -5), point + new Vector2(17, -5), point + new Vector2(2, 20));
            for (int i = -1; i <= 1; i++)
            {
                Vector2 petal = point + new Vector2(i * (8 + flight * 4), -11 + Mathf.Abs(i) * 3);
                PartyInk.Oval(pen, petal, 7.2f, 6.7f, new Color32(190, 38, 69, 255), new Color32(249, 127, 135, 255), 1.3f);
                PartyInk.Oval(pen, petal, 3.4f, 3.1f, new Color32(251, 109, 138, 255));
            }
            Burst(pen, point, PartyInk.Gold, impact, 14, 58);
        }

        private static void DrawGlass(Painter2D pen, Vector2 point, float direction)
        {
            Vector2 Tip(float x, float y) => point + new Vector2(x * direction, y);
            PartyInk.Shape(pen, new Color32(213, 153, 57, 225), PartyInk.Cream, 1.35f,
                Tip(-7, -14), Tip(5, -14), Tip(7, -3), Tip(3, 2), Tip(-2, 1));
            PartyInk.Shape(pen, Color.clear, PartyInk.Cream, 1.5f, Tip(3, 2), Tip(7, 13), Tip(2, 15), Tip(12, 11));
        }

        private static void DrawEgg(Painter2D pen, Vector2 point, float flight, float impact)
        {
            if (flight < 1)
            {
                PartyInk.Oval(pen, point, 9, 12, PartyInk.Cream, PartyInk.Gold, 1);
                return;
            }
            Color eggWhite = new Color(1, .98f, .86f, Mathf.Clamp01((1 - impact) * 5));
            for (int i = -2; i <= 2; i++)
            {
                Vector2 smear = point + new Vector2(i * 7, Mathf.Abs(i) * -4 + impact * (16 + i * 3));
                PartyInk.Oval(pen, smear, 10, 12 + impact * 7, eggWhite);
            }
            Color yolk = new Color(1, .68f, .13f, eggWhite.a);
            PartyInk.Oval(pen, point + new Vector2(0, 24 * impact), 12, 9 + impact * 6, yolk);
            Burst(pen, point, eggWhite, impact, 8, 32);
        }

        private static void DrawBucket(Painter2D pen, Vector2 point, float flight, float impact)
        {
            float rotation = 2.1f * (flight + impact);
            Vector2 Tip(float x, float y) => point + new Vector2(
                x * Mathf.Cos(rotation) - y * Mathf.Sin(rotation), x * Mathf.Sin(rotation) + y * Mathf.Cos(rotation));
            PartyInk.Shape(pen, new Color32(119, 73, 45, 255), PartyInk.Gold, 2,
                Tip(-14, -10), Tip(14, -10), Tip(10, 9), Tip(-10, 9));
            PartyInk.Shape(pen, Color.clear, PartyInk.Cream, 1.25f, Tip(-12, 0), Tip(12, 0));
            Color water = PartyInk.Water;
            water.a = (1 - impact) * .9f;
            for (int i = 0; i < 3; i++)
                PartyInk.Oval(pen, point + Vector2.up * (14 + 22 * impact), 4 + impact * (28 + i * 13), 2 + impact * (7 + i * 4),
                    Color.clear, water, 1.6f);
            Burst(pen, point + Vector2.up * 7, water, impact, 15, 48);
        }

        private static void Burst(Painter2D pen, Vector2 center, Color tint, float progress, int count, float range, bool upward = false)
        {
            if (progress <= 0 || progress >= 1)
                return;
            tint.a *= 1 - progress;
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2.39996f;
                float distance = Mathf.Sqrt(progress) * range * (.35f + .65f * (i + 1) / count);
                Vector2 offset = new Vector2(Mathf.Cos(angle) * distance, Mathf.Sin(angle) * distance);
                if (upward)
                    offset.y = -Mathf.Abs(offset.y) - progress * 21;
                float size = 2.3f + i % 3;
                PartyInk.Oval(pen, center + offset, size * .74f, size, tint);
            }
        }
    }
}
