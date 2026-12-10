using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    internal sealed class PartyPropGraphic : VisualElement
    {
        private static readonly Color Black = new Color32(10, 13, 18, 255);
        private static readonly Color Panel = new Color32(26, 32, 45, 255);
        private static readonly Color Steel = new Color32(154, 164, 180, 255);
        private static readonly Color Ink = new Color32(242, 239, 233, 255);
        private static readonly Color Gold = new Color32(216, 178, 92, 255);
        private static readonly Color Champagne = new Color32(245, 215, 138, 255);
        private static readonly Color Jade = new Color32(47, 191, 131, 255);
        private static readonly Color Red = new Color32(217, 75, 75, 255);
        private static readonly Color Blue = new Color32(74, 163, 255, 255);
        private static readonly Color Purple = new Color32(155, 107, 255, 255);
        private static readonly Color Orange = new Color32(245, 166, 35, 255);
        private static readonly Color Coffee = new Color32(144, 91, 57, 255);

        internal PartyPropGraphic(PartyProp value, bool locked = false)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList(locked ? "party-prop-lock" : "party-prop-icon");
            generateVisualContent += context =>
            {
                float size = Mathf.Min(contentRect.width, contentRect.height);
                if (size <= 0)
                    return;
                if (locked)
                    PaintLock(context.painter2D, contentRect.center, size);
                else
                    Paint(context.painter2D, value, contentRect.center, size);
            };
        }

        private static void PaintLock(Painter2D pen, Vector2 center, float size)
        {
            float scale = size / 24;
            Vector2 P(float x, float y) => center + new Vector2(x - 12, y - 12) * scale;
            PartyInk.Oval(pen, center, 12 * scale, 12 * scale, Black);
            PartyInk.Oval(pen, P(12, 9), 4.5f * scale, 5 * scale, Color.clear, Gold, 2 * scale);
            PartyInk.Shape(pen, Gold, Champagne, scale, P(5, 10), P(19, 10), P(19, 20), P(5, 20));
            PartyInk.Oval(pen, P(12, 15), 1.5f * scale, 2 * scale, Black);
        }

        // Coordinates are expressed on a 24-unit artboard for both the picker and the live flight.
        internal static void Paint(Painter2D pen, PartyProp prop, Vector2 center, float size)
        {
            float s = size / 24;
            Vector2 P(float x, float y) => center + new Vector2(x - 12, y - 12) * s;
            void Oval(float x, float y, float w, float h, Color fill, Color edge = default, float stroke = 0) =>
                PartyInk.Oval(pen, P(x, y), w * s, h * s, fill, edge, stroke * s);
            void Line(Color color, float width, params Vector2[] path) => PartyInk.Shape(pen, Color.clear, color, width * s, path);
            void Shape(Color color, Color edge, params Vector2[] path) => PartyInk.Shape(pen, color, edge, .65f * s, path);
            void Curve(Color color, float width, Vector2 start, Vector2 a, Vector2 b, Vector2 end)
            {
                pen.strokeColor = color;
                pen.lineWidth = width * s;
                pen.BeginPath();
                pen.MoveTo(start);
                pen.BezierCurveTo(a, b, end);
                pen.Stroke();
            }
            void Star(float x, float y, float radius, Color color)
            {
                Shape(color, color, P(x, y - radius), P(x + radius * .25f, y - radius * .25f), P(x + radius, y),
                    P(x + radius * .25f, y + radius * .25f), P(x, y + radius), P(x - radius * .25f, y + radius * .25f),
                    P(x - radius, y), P(x - radius * .25f, y - radius * .25f));
            }
            void Glass(float x, float y, float k)
            {
                Shape(Gold, Champagne, P(x - 4 * k, y), P(x + 4 * k, y), P(x + 2 * k, y + 4 * k), P(x - 2 * k, y + 4 * k));
                Line(Ink, .65f, P(x, y + 4 * k), P(x, y + 8 * k));
                Line(Champagne, .7f, P(x - 2 * k, y + 8 * k), P(x + 2 * k, y + 8 * k));
                Oval(x - k, y + k, .55f * k, .55f * k, Ink);
            }
            void Burst(float x, float y, float radius, Color color)
            {
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * Mathf.PI / 4;
                    Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    Line(color, .8f, P(x, y) + direction * (radius * s * .27f), P(x, y) + direction * (radius * s));
                }
                Oval(x, y, .65f, .65f, Ink);
            }

            // Recessed background, object silhouette, and material highlights.
            Oval(12, 12, 11.3f, 11.3f, Panel);
            Oval(12, 20, 7.8f, 1.6f, Black);
            switch (prop)
            {
                case PartyProp.Flowers:
                    Line(Jade, 1.35f, P(10, 21), P(13, 8));
                    Shape(Jade, Jade, P(11, 17), P(5, 16), P(4, 12), P(9, 13));
                    Shape(Jade, Jade, P(12, 18), P(19, 14), P(18, 18), P(13, 20));
                    Oval(13, 8, 5.7f, 4.8f, Red);
                    Curve(Orange, .65f, P(8, 7), P(11, 3), P(19, 5), P(14, 9));
                    Curve(Black, .85f, P(17, 8), P(16, 12), P(8, 9), P(13, 7));
                    break;
                case PartyProp.Coffee:
                    Oval(17, 14, 3.8f, 2.9f, Color.clear, Coffee, 1.7f);
                    Shape(Coffee, Gold, P(4, 10), P(17, 10), P(15, 18), P(7, 18));
                    Oval(10.5f, 10, 6.5f, 1.7f, Black, Champagne, .7f);
                    Line(Champagne, .75f, P(5, 20), P(17, 20));
                    Curve(Ink, .85f, P(9, 7), P(5, 4), P(12, 4), P(8, 2));
                    Curve(Ink, .8f, P(14, 7), P(10, 5), P(16, 4), P(13, 2));
                    break;
                case PartyProp.Egg:
                    Oval(12, 11.8f, 6.4f, 8.5f, Ink, Gold, .8f);
                    Shape(Gold, Black, P(6, 11), P(10, 10), P(12, 13), P(15, 10), P(19, 11), P(17, 16), P(9, 17));
                    Oval(12, 14.5f, 3.4f, 2.4f, Orange, Champagne, .6f);
                    Oval(12.9f, 14, .9f, .55f, Champagne);
                    break;
                case PartyProp.IceWater:
                    Oval(8, 6, 4, 3, Color.clear, Steel, .85f);
                    Shape(Steel, Ink, P(4, 7), P(14, 4), P(16, 12), P(8, 15));
                    Oval(14.9f, 8, 1.8f, 4, Panel, Ink, .6f);
                    Shape(Blue, Ink, P(15, 9), P(22, 10), P(18, 13), P(23, 18), P(17, 16), P(15, 20), P(14, 13));
                    Oval(8, 18, 1.2f, 1.65f, Blue);
                    break;
                case PartyProp.Fan:
                case PartyProp.FoldingFan:
                    Shape(Red, Champagne, P(12, 19), P(3, 12), P(5, 8), P(8, 5), P(12, 4), P(16, 5), P(19, 8), P(21, 12));
                    for (int i = 0; i < 5; i++)
                        Line(Gold, .65f, P(12, 19), P(4 + 4 * i, 5 + Mathf.Abs(2 - i) * 3));
                    Oval(12, 19, 1.35f, 1.35f, Gold);
                    break;
                case PartyProp.Champagne:
                case PartyProp.ChampagneToast:
                    Glass(11, 7, 1.5f);
                    Oval(12, 4, .85f, .85f, Champagne);
                    Oval(16, 3, .65f, .65f, Ink);
                    Star(19, 7, 2.1f, Gold);
                    break;
                case PartyProp.JadeThumb:
                    Shape(Jade, Ink, P(7, 11), P(10, 9), P(13, 3), P(15, 4), P(15, 9), P(20, 9),
                        P(21, 11), P(19, 18), P(16, 20), P(7, 18));
                    Shape(Jade, Gold, P(3, 11), P(7, 11), P(7, 19), P(3, 19));
                    Line(Ink, .65f, P(8, 16), P(13, 18), P(18, 16));
                    Star(19, 5, 2, Champagne);
                    break;
                case PartyProp.GoldenIngot:
                    Shape(Orange, Gold, P(3, 10), P(7, 13), P(17, 13), P(21, 10), P(21, 15), P(18, 18), P(6, 18), P(3, 15));
                    Oval(12, 12.8f, 5.3f, 3.8f, Gold, Champagne, .85f);
                    Line(Champagne, .8f, P(8, 13), P(11, 11), P(14, 11));
                    Star(18, 6, 2.6f, Champagne);
                    break;
                case PartyProp.ChampagneTower:
                    Glass(12, 4, 1);
                    Glass(8, 11, 1);
                    Glass(16, 11, 1);
                    Line(Purple, 1.2f, P(4, 20), P(20, 20));
                    Star(5, 6, 1.9f, Champagne);
                    Star(19, 6, 1.9f, Champagne);
                    break;
                case PartyProp.Fireworks:
                    Curve(Purple, 1, P(8, 21), P(6, 16), P(8, 14), P(12, 9));
                    Burst(11, 9, 7, Champagne);
                    Burst(18, 15, 3.7f, Purple);
                    break;
                case PartyProp.DragonSalute:
                    Shape(Red, Gold, P(4, 20), P(6, 15), P(15, 6), P(19, 10), P(10, 20));
                    Curve(Champagne, 1.3f, P(7, 18), P(15, 19), P(7, 11), P(16, 12));
                    Line(Champagne, .8f, P(14, 7), P(17, 3), P(18, 6), P(21, 4), P(19, 9));
                    Oval(16.8f, 8.5f, .7f, .55f, Ink);
                    Star(21, 12, 2.4f, Orange);
                    break;
                case PartyProp.MacauFireworks:
                    Shape(Steel, Blue, P(3, 21), P(3, 17), P(6, 17), P(6, 21), P(10, 21), P(11, 14), P(13, 14),
                        P(14, 21), P(18, 21), P(18, 16), P(21, 16), P(21, 21));
                    Line(Champagne, .7f, P(12, 14), P(12, 10));
                    Burst(7, 8, 4.5f, Purple);
                    Burst(16, 7, 6, Champagne);
                    break;
            }
        }

        internal static Color ImpactColor(PartyProp prop) => prop switch
        {
            PartyProp.IceWater => Blue,
            PartyProp.Flowers or PartyProp.Egg or PartyProp.FoldingFan => Red,
            PartyProp.JadeThumb => Jade,
            PartyProp.Fireworks or PartyProp.MacauFireworks => Purple,
            _ => Champagne
        };
    }
}
