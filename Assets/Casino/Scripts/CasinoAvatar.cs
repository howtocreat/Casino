using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    internal sealed class CasinoAvatar : VisualElement
    {
        internal static readonly string[] Names =
        {
            "黑桃王冠", "鎏金折扇", "翡翠瑞狮", "皇家轮盘", "双骰烈焰", "黑金怀表",
            "莲花印章", "碧海龙舟", "红心铁玫", "白玉牌楼", "八角宝玺", "海上银月"
        };
        internal static readonly string[] Frames = { "青铜翠玉", "白银雅士", "鎏金宗师", "黑金传奇" };

        private static readonly Color[] Fields =
        {
            new Color32(24, 36, 41, 255), new Color32(91, 39, 37, 255), new Color32(23, 66, 52, 255),
            new Color32(26, 45, 39, 255), new Color32(88, 40, 35, 255), new Color32(31, 37, 48, 255),
            new Color32(73, 40, 58, 255), new Color32(25, 55, 66, 255), new Color32(69, 30, 43, 255),
            new Color32(25, 67, 62, 255), new Color32(61, 43, 30, 255), new Color32(28, 44, 68, 255)
        };
        private static readonly Color Brass = new Color32(230, 186, 111, 255);
        private static readonly Color Light = new Color32(255, 232, 173, 255);
        private static readonly Color Jade = new Color32(115, 200, 162, 255);
        private static readonly Color Vermilion = new Color32(220, 109, 83, 255);
        private static readonly Color Porcelain = new Color32(239, 237, 219, 255);
        private static readonly Color[] Rim = { new Color32(158, 105, 66, 255), new Color32(141, 166, 174, 255),
            new Color32(186, 133, 49, 255), new Color32(26, 27, 32, 255) };
        private static readonly Color[] RimLight = { new Color32(222, 175, 110, 255), new Color32(216, 228, 230, 255),
            new Color32(252, 218, 136, 255), new Color32(238, 193, 102, 255) };

        private int badge;
        private int frame;

        internal CasinoAvatar(int badge, int frame)
        {
            SetArt(badge, frame);
            pickingMode = PickingMode.Ignore;
            AddToClassList("party-avatar");
            generateVisualContent += Draw;
        }

        internal void SetArt(int emblem, int tier)
        {
            badge = Math.Clamp(emblem, 0, Names.Length - 1);
            frame = Math.Clamp(tier, 0, Frames.Length - 1);
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            float size = Mathf.Min(contentRect.width, contentRect.height);
            if (size < 16)
                return;
            var ink = new MedalPainter(context.painter2D, contentRect.center, size / 100f);
            Color field = Fields[badge];
            Color trim = RimLight[frame];

            ink.Regular(0, 0, 48, 8, Rim[frame], trim);
            ink.Regular(0, 0, 42, 8, field, trim);
            ink.Circle(0, 0, 35, Color.clear, Color.Lerp(field, trim, 0.57f));
            ink.Circle(0, 0, 33, Color.clear, Color.Lerp(field, trim, 0.3f));
            for (int i = 0; i < 8; i++)
            {
                float angle = (45 * i + 22.5f) * Mathf.Deg2Rad;
                ink.Circle(44 * Mathf.Cos(angle), 44 * Mathf.Sin(angle), 1.4f, trim);
            }
            ink.Shape(Color.Lerp(field, Porcelain, 0.16f), -27, -14, -17, -27, -1, -31, -11, -26, -22, -20);
            ink.Shape(Color.Lerp(field, Color.black, 0.17f), 27, 14, 17, 27, 1, 31, 11, 26, 22, 20);

            switch (badge)
            {
                case 0:
                    ink.Shape(Brass, -18, -11, -22, -23, -10, -16, 0, -26, 10, -16, 22, -23, 18, -11);
                    ink.Shape(Light, 0, -8, 15, 4, 18, 10, 15, 17, 8, 19, 2, 15, 7, 24, -7, 24, -2, 15, -8, 19, -15, 17, -18, 10, -15, 4);
                    ink.Circle(0, -21, 2, Vermilion);
                    break;
                case 1:
                    ink.Shape(Brass, 0, 23, -27, -3, -22, -12, -11, -18, 0, -20, 11, -18, 22, -12, 27, -3);
                    for (int i = -3; i <= 3; i++)
                        ink.Stroke(i % 2 == 0 ? Light : field, 1.2f, 0, 21, i * 8, -18 + i * i * 1.5f);
                    ink.Circle(0, 21, 2.4f, Light);
                    break;
                case 2:
                    ink.Shape(Jade, -24, -9, -25, -18, -12, -22, 0, -18, 12, -22, 25, -18, 24, -9, 25, 9, 16, 20, 0, 24, -16, 20, -25, 9);
                    ink.Shape(Light, -22, -8, -10, -12, -4, -3, -16, 1, -22, -3);
                    ink.Shape(Light, 22, -8, 10, -12, 4, -3, 16, 1, 22, -3);
                    ink.Circle(-13, -5, 3.3f, field);
                    ink.Circle(13, -5, 3.3f, field);
                    ink.Shape(field, -6, 1, 6, 1, 3, 7, -3, 7);
                    ink.Stroke(field, 1.8f, -13, 11, -7, 16, 0, 11, 7, 16, 13, 11);
                    ink.Circle(0, -13, 2.3f, Vermilion);
                    break;
                case 3:
                    ink.Circle(0, 0, 25, Brass, Light);
                    for (int i = 0; i < 16; i++)
                    {
                        float a = i * Mathf.PI / 8;
                        ink.Circle(19 * Mathf.Cos(a), 19 * Mathf.Sin(a), 3.1f, i % 2 == 0 ? Vermilion : field);
                    }
                    ink.Circle(0, 0, 13, field, Light);
                    ink.Stroke(Brass, 2, -9, 0, 9, 0);
                    ink.Stroke(Brass, 2, 0, -9, 0, 9);
                    ink.Circle(0, 0, 3, Light);
                    break;
                case 4:
                    ink.Shape(Vermilion, -26, 11, -25, -1, -19, -13, -17, -3, -8, -23, -5, -13,
                        7, -25, 12, -14, 14, -5, 22, -12, 25, 3, 23, 15, 15, 23, -17, 22);
                    ink.Shape(Brass, -21, -5, -2, -11, 5, 9, -14, 16);
                    ink.Shape(Light, 1, -4, 20, 0, 16, 20, -4, 15);
                    foreach (Vector2 pip in new[] { new Vector2(-14, 0), new Vector2(-8, 7), new Vector2(5, 2),
                        new Vector2(15, 4), new Vector2(7, 8), new Vector2(1, 12), new Vector2(12, 15) })
                        ink.Circle(pip.x, pip.y, 1.6f, field);
                    break;
                case 5:
                    ink.Circle(0, -23, 5, field, Brass);
                    ink.Circle(0, 3, 22, Brass, Light);
                    ink.Circle(0, 3, 17, field, Light);
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * Mathf.PI / 6;
                        ink.Circle(13 * Mathf.Cos(a), 3 + 13 * Mathf.Sin(a), i % 3 == 0 ? 1.4f : 0.8f, Brass);
                    }
                    ink.Stroke(Light, 2, -6, -4, 0, 3, 9, -1);
                    ink.Circle(0, 3, 2, Vermilion);
                    ink.Stroke(Brass, 1.3f, 5, -23, 13, -27, 20, -23, 23, -16);
                    break;
                case 6:
                    ink.Shape(Brass, -26, 12, -18, 0, -9, 9, -11, -9, 0, -24, 11, -9, 9, 9, 18, 0, 26, 12, 18, 21, 0, 24, -18, 21);
                    ink.Shape(Light, 0, -17, 7, -4, 0, 16, -7, -4);
                    ink.Stroke(field, 1.4f, -21, 12, -11, 15, 0, 20, 11, 15, 21, 12);
                    break;
                case 7:
                    ink.Shape(Jade, -27, 10, 17, 10, 21, 3, 26, 0, 27, 9, 18, 17, -17, 17);
                    ink.Shape(Brass, -15, 5, 4, -23, 4, 5);
                    ink.Shape(Porcelain, 8, -14, 17, 5, 8, 5);
                    ink.Stroke(Jade, 1.7f, -22, 22, -15, 20, -8, 22, 0, 20, 8, 22, 16, 20, 23, 22);
                    ink.Circle(-16, -14, 4.5f, Light);
                    break;
                case 8:
                    ink.Circle(-9, -8, 12, Vermilion);
                    ink.Circle(9, -8, 12, Vermilion);
                    ink.Shape(Vermilion, -19, -5, 19, -5, 14, 6, 0, 21, -14, 6);
                    ink.Stroke(Light, 1.5f, -11, -8, -1, -14, 9, -8, 2, 0, -4, -2, -3, -7, 3, -8);
                    ink.Stroke(Brass, 1.2f, 0, 21, 5, 26, 14, 24);
                    break;
                case 9:
                    ink.Shape(Jade, -26, -7, -15, -13, 0, -24, 15, -13, 26, -7, 20, -4, -20, -4);
                    ink.Shape(Brass, -23, 4, -14, 0, 14, 0, 23, 4, 18, 7, -18, 7);
                    ink.Stroke(Porcelain, 3, -13, 7, -13, 20, 13, 20, 13, 7);
                    ink.Shape(Light, -5, -12, 0, -16, 5, -12, 0, -8);
                    break;
                case 10:
                    ink.Regular(0, 0, 24, 8, Vermilion, Light);
                    ink.Shape(Brass, 0, -18, 15, -4, 10, 13, 0, 18, -10, 13, -15, -4);
                    ink.Shape(Light, 0, -18, 6, -2, 0, 18, -6, -2);
                    ink.Stroke(field, 1.6f, -15, -4, -6, -2, 6, -2, 15, -4);
                    break;
                default:
                    ink.Circle(-5, -2, 21, Porcelain);
                    ink.Circle(4, -8, 18, field);
                    ink.Shape(Brass, 15, -17, 17, -11, 23, -9, 17, -7, 15, -1, 13, -7, 7, -9, 13, -11);
                    ink.Stroke(Jade, 1.4f, -21, 22, -13, 20, -5, 22, 3, 20, 11, 22, 19, 20);
                    break;
            }
        }

        private readonly struct MedalPainter
        {
            private readonly Painter2D painter;
            private readonly Vector2 center;
            private readonly float scale;

            internal MedalPainter(Painter2D painter, Vector2 center, float scale)
            {
                this.painter = painter;
                this.center = center;
                this.scale = scale;
            }

            private Vector2 Point(float x, float y) => center + new Vector2(x * scale, y * scale);

            internal void Circle(float x, float y, float radius, Color fill, Color edge = default)
            {
                painter.BeginPath();
                painter.Arc(Point(x, y), radius * scale, 0f, 360f);
                Paint(fill, edge);
            }

            internal void Regular(float x, float y, float radius, int sides, Color fill, Color edge)
            {
                painter.BeginPath();
                for (int i = 0; i < sides; i++)
                {
                    float angle = (i + 0.5f) * 2 * Mathf.PI / sides;
                    Vector2 point = Point(x + radius * Mathf.Cos(angle), y + radius * Mathf.Sin(angle));
                    if (i == 0) painter.MoveTo(point);
                    else painter.LineTo(point);
                }
                painter.ClosePath();
                Paint(fill, edge);
            }

            internal void Shape(Color fill, params float[] points)
            {
                Path(points);
                painter.ClosePath();
                Paint(fill, default);
            }

            internal void Stroke(Color color, float width, params float[] points)
            {
                Path(points);
                painter.strokeColor = color;
                painter.lineWidth = width * scale;
                painter.Stroke();
            }

            private void Path(float[] points)
            {
                painter.BeginPath();
                painter.MoveTo(Point(points[0], points[1]));
                for (int i = 2; i < points.Length; i += 2)
                    painter.LineTo(Point(points[i], points[i + 1]));
            }

            private void Paint(Color fill, Color edge)
            {
                if (fill.a > 0)
                {
                    painter.fillColor = fill;
                    painter.Fill();
                }
                if (edge.a > 0)
                {
                    painter.strokeColor = edge;
                    painter.lineWidth = 1.25f * scale;
                    painter.Stroke();
                }
            }
        }
    }
}
