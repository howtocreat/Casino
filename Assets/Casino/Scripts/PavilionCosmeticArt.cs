using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    internal static class PavilionCosmeticArt
    {
        private static readonly Color Gold = new Color32(222, 176, 87, 255);
        private static readonly Color Champagne = new Color32(255, 224, 155, 255);
        private const float Turn = 2f * Mathf.PI;

        internal static bool PaintBack(Painter2D pen, Rect rect, string id)
        {
            Color field = id switch
            {
                "back-artdeco-sun" => new Color32(23, 34, 54, 255),
                "back-jade-lotus" => new Color32(12, 75, 60, 255),
                "back-obsidian-guilloche" => new Color32(16, 17, 23, 255),
                "back-imperial-dragon" => new Color32(96, 14, 34, 255),
                _ => Color.clear
            };
            if (field.a == 0)
                return false;

            float unit = Mathf.Min(rect.width, rect.height);
            Vector2 P(float x, float y) => Point(rect, x, y);
            Rounded(pen, rect, .018f, .014f, field);
            switch (id)
            {
                case "back-artdeco-sun":
                    for (int ray = 0; ray < 32; ray++)
                    {
                        float a = ray * Turn / 32f;
                        Vector2 d = Direction(a);
                        float reach = .42f / (Mathf.Abs(d.x) + Mathf.Abs(d.y));
                        PartyInk.Shape(pen, Color.clear, Gold, unit * (ray % 4 == 0 ? .019f : .009f),
                            P(.5f + d.x * .13f, .5f + d.y * .13f), P(.5f + d.x * reach, .5f + d.y * reach));
                    }
                    Diamond(pen, rect.center, rect.width * .44f, rect.height * .44f, Color.clear, Champagne, unit * .02f);
                    PartyInk.Oval(pen, rect.center, unit * .105f, unit * .105f, Champagne, Gold, unit * .017f);
                    break;
                case "back-jade-lotus":
                    Rounded(pen, rect, .08f, .06f, Color.clear, Gold, .015f);
                    for (int petal = 0; petal < 8; petal++)
                    {
                        float a = (petal + .5f) * Turn / 8f;
                        Vector2 along = Direction(a);
                        Vector2 across = new Vector2(-along.y, along.x);
                        Vector2 Tip(float length, float spread) => rect.center + unit * (along * length + across * spread);
                        pen.BeginPath();
                        pen.MoveTo(rect.center);
                        pen.BezierCurveTo(Tip(.13f, .10f), Tip(.28f, .10f), Tip(.37f, 0));
                        pen.BezierCurveTo(Tip(.28f, -.10f), Tip(.13f, -.10f), rect.center);
                        pen.ClosePath();
                        pen.fillColor = new Color32(38, 143, 110, 170);
                        pen.Fill();
                        pen.strokeColor = new Color32(139, 232, 177, 240);
                        pen.lineWidth = unit * .014f;
                        pen.Stroke();
                    }
                    Diamond(pen, rect.center, unit * .082f, unit * .095f, Champagne);
                    break;
                case "back-obsidian-guilloche":
                    Rounded(pen, rect, .07f, .05f, Color.clear, Gold, .012f);
                    for (int layer = 0; layer < 2; layer++)
                    {
                        for (int strand = 0; strand < 5; strand++)
                        {
                            float x = .18f + strand * .16f;
                            pen.BeginPath();
                            for (int sample = 0; sample <= 32; sample++)
                            {
                                float t = sample / 32f;
                                float weave = Mathf.Sin(t * Turn * 2f + layer * Mathf.PI) * .075f;
                                Vector2 point = P(x + weave, Mathf.Lerp(.15f, .85f, t));
                                if (sample == 0)
                                    pen.MoveTo(point);
                                else
                                    pen.LineTo(point);
                            }
                            pen.strokeColor = layer == 0 ? Gold : new Color32(144, 118, 139, 230);
                            pen.lineWidth = unit * .012f;
                            pen.Stroke();
                        }
                    }
                    foreach (Vector2 corner in Corners(rect, .14f))
                        Diamond(pen, corner, unit * .042f, unit * .047f, Champagne);
                    Diamond(pen, rect.center, unit * .16f, unit * .23f, field, Gold, unit * .018f);
                    Diamond(pen, rect.center, unit * .075f, unit * .12f, Champagne);
                    break;
                case "back-imperial-dragon":
                    Rounded(pen, rect, .055f, .045f, Color.clear, Champagne, .021f);
                    Rounded(pen, rect, .105f, .077f, Color.clear, Gold, .012f);
                    for (int row = 0; row < 8; row++)
                    {
                        for (int column = 0; column < 5; column++)
                        {
                            float x = .22f + column * .13f + (row % 2) * .055f;
                            float y = .17f + row * .085f;
                            PartyInk.Shape(pen, Color.clear, new Color32(208, 115, 76, 200), unit * .011f,
                                P(x - .065f, y), P(x, y + .057f), P(x + .065f, y));
                        }
                    }
                    Diamond(pen, rect.center, unit * .31f, unit * .38f, field, Gold, unit * .018f);
                    PartyInk.Shape(pen, Champagne, Gold, unit * .014f, P(.31f, .42f), P(.27f, .34f),
                        P(.45f, .42f), P(.53f, .33f), P(.55f, .44f), P(.71f, .49f), P(.6f, .58f),
                        P(.5f, .54f), P(.42f, .65f), P(.33f, .53f));
                    Diamond(pen, P(.54f, .468f), unit * .025f, unit * .025f, field);
                    break;
            }
            return true;
        }

        internal static bool PaintTable(Painter2D pen, Rect rect, string id, bool oval, float phase)
        {
            Color felt = id switch
            {
                "table-emerald-macau" => new Color32(10, 69, 55, 255),
                "table-velvet-burgundy" => new Color32(85, 25, 46, 255),
                "table-obsidian-gold" => new Color32(25, 25, 31, 255),
                _ => Color.clear
            };
            if (felt.a == 0)
                return false;

            float unit = Mathf.Min(rect.width, rect.height);
            float line = Mathf.Clamp(unit * .009f, .7f, 2.4f);
            Vector2 center = rect.center;
            Color brass = Color.Lerp(Gold, felt, .43f);
            for (int layer = 0; layer < 3; layer++)
            {
                float inset = .03f + .025f * layer;
                Color fill = layer == 0 ? Color.Lerp(felt, Color.black, .65f) : layer == 1 ? Color.Lerp(felt, Color.black, .24f) : felt;
                Color edge = layer == 1 ? Champagne : brass;
                if (oval)
                    PartyInk.Oval(pen, center, rect.width * (.5f - inset), rect.height * (.5f - inset), fill, edge, line);
                else
                    Rounded(pen, rect, inset, inset, fill, edge, line / unit);
            }

            if (id == "table-emerald-macau")
            {
                PartyInk.Oval(pen, center, rect.width * .34f, rect.height * .32f,
                    Color.Lerp(felt, new Color32(23, 106, 75, 255), .6f), Gold, line);
                PartyInk.Oval(pen, center, rect.width * .32f, rect.height * .29f, Color.clear, brass, line * .65f);
            }
            else if (id == "table-velvet-burgundy")
            {
                for (int band = 0; band < 3; band++)
                {
                    float radius = .34f - band * .035f;
                    Polygon(pen, center, new Vector2(rect.width * radius, rect.height * radius), 8, Turn / 16f,
                        Color.Lerp(felt, new Color32(126, 41, 65, 255), (band + 1) * .16f), brass, line * .8f);
                }
            }
            else
            {
                for (int orbit = -1; orbit <= 1; orbit++)
                {
                    pen.BeginPath();
                    const int segments = 48;
                    for (int step = 0; step <= segments; step++)
                    {
                        float a = Turn * step / segments;
                        Vector2 point = Point(rect, .5f + .34f * Mathf.Cos(a),
                            .5f + .22f * Mathf.Sin(a) + orbit * .12f * Mathf.Cos(a));
                        if (step == 0)
                            pen.MoveTo(point);
                        else
                            pen.LineTo(point);
                    }
                    pen.ClosePath();
                    pen.strokeColor = orbit == 0 ? Gold : brass;
                    pen.lineWidth = line * .8f;
                    pen.Stroke();
                }
                Vector2 orbitStar = Direction(phase * Turn);
                Diamond(pen, Point(rect, .5f + .34f * orbitStar.x, .5f + .22f * orbitStar.y),
                    unit * .023f, unit * .033f, Champagne);
            }
            return true;
        }

        internal static bool IsPavilionChip(string id) => id is
            "chip-ivory-brass" or "chip-jade-enamel" or "chip-obsidian-crown";

        internal static void PaintChip(Painter2D pen, Rect rect, string id, bool plaque, Color denomination, bool labeled)
        {
            var (outer, center, metal) = id switch
            {
                "chip-ivory-brass" => (new Color32(174, 119, 56, 255), new Color32(252, 235, 199, 255), new Color32(255, 201, 108, 255)),
                "chip-jade-enamel" => (new Color32(15, 78, 59, 255), new Color32(24, 110, 76, 255), new Color32(250, 215, 133, 255)),
                _ => (new Color32(28, 28, 31, 255), new Color32(16, 17, 21, 255), new Color32(248, 205, 106, 255))
            };
            float unit = Mathf.Min(rect.width, rect.height);
            float line = unit * .042f;
            Color body = Color.Lerp(outer, denomination, .24f);
            body.a = denomination.a;
            center.a = metal.a = (byte)Mathf.RoundToInt(denomination.a * 255f);
            if (plaque)
            {
                Rounded(pen, rect, .04f, .06f, body, metal, .033f);
                Rounded(pen, rect, .16f, .15f, center, metal, .027f);
            }
            else
            {
                PartyInk.Oval(pen, rect.center, rect.width * .46f, rect.height * .45f, body, metal, line);
                PartyInk.Oval(pen, rect.center, rect.width * .31f, rect.height * .30f, center, metal, line * .65f);
            }

            if (id == "chip-obsidian-crown")
            {
                float y = labeled ? .30f : .50f;
                Vector2 P(float x, float offset) => Point(rect, x, y + offset);
                PartyInk.Shape(pen, metal, Color.clear, 0, P(.34f, -.06f), P(.43f, -.008f), P(.5f, -.11f),
                    P(.57f, -.008f), P(.66f, -.06f), P(.61f, .075f), P(.39f, .075f));
                return;
            }

            for (int i = 0; i < 12; i++)
            {
                Vector2 d = Direction(i * Turn / 12f);
                Vector2 mark = Point(rect, .5f + d.x * .38f, .5f + d.y * .37f);
                if (id == "chip-ivory-brass")
                    PartyInk.Shape(pen, Color.clear, metal, line * 1.45f, mark,
                        Point(rect, .5f + d.x * .45f, .5f + d.y * .43f));
                else
                    PartyInk.Oval(pen, mark, unit * .026f, unit * .023f, metal);
            }
        }

        internal static bool PaintFrame(Painter2D pen, Rect rect, string id, float phase)
        {
            float unit = Mathf.Min(rect.width, rect.height);
            Vector2 center = rect.center;
            var radius = new Vector2(unit, unit);
            switch (id)
            {
                case "frame-champagne-oct":
                    Polygon(pen, center, radius * .482f, 8, Turn / 16f, Color.clear, new Color32(245, 186, 110, 125), unit * .043f);
                    Polygon(pen, center, radius * .462f, 8, Turn / 16f, Color.clear, Champagne, unit * .017f);
                    Polygon(pen, center, radius * .421f, 8, Turn / 16f, Color.clear, Gold, unit * .013f);
                    break;
                case "frame-amethyst-prism":
                    for (int i = 0; i < 8; i++)
                    {
                        Vector2 a = Direction((i + .5f) * Turn / 8f) * unit;
                        Vector2 b = Direction((i + 1.5f) * Turn / 8f) * unit;
                        Color facet = i % 2 == 0 ? new Color32(142, 70, 196, 255) : new Color32(81, 36, 140, 255);
                        PartyInk.Shape(pen, facet, Color.clear, 0,
                            center + a * .485f, center + b * .485f, center + b * .41f, center + a * .41f);
                    }
                    Polygon(pen, center, radius * .483f, 8, Turn / 16f, Color.clear, new Color32(225, 176, 255, 255), unit * .015f);
                    foreach (Vector2 star in Corners(rect, .19f))
                        Diamond(pen, star, unit * .032f, unit * .048f, new Color32(245, 219, 255, 255));
                    break;
                case "frame-celestial-gold":
                    PartyInk.Oval(pen, center, unit * .462f, unit * .462f, Color.clear, new Color32(136, 88, 42, 235), unit * .044f);
                    PartyInk.Oval(pen, center, unit * .465f, unit * .465f, Color.clear, Gold, unit * .016f);
                    PartyInk.Oval(pen, center, unit * .418f, unit * .418f, Color.clear, Gold, unit * .014f);
                    for (int arc = 0; arc < 2; arc++)
                    {
                        float start = phase * 360f + arc * 180f;
                        pen.BeginPath();
                        pen.Arc(center, unit * .461f, start, start + 59f);
                        pen.strokeColor = Champagne;
                        pen.lineWidth = unit * .028f;
                        pen.Stroke();
                    }
                    foreach (Vector2 star in Corners(rect, .18f))
                        Diamond(pen, star, unit * .036f, unit * .054f, Champagne);
                    break;
                default:
                    return false;
            }
            return true;
        }

        internal static bool IsPavilionEffect(string id) => id is "effect-jade-sparks" or "effect-solar-flare";

        internal static void PaintEffect(Painter2D pen, string id, Vector2 from, Vector2 head, float width, float phase, float alpha)
        {
            bool solar = id == "effect-solar-flare";
            Color glow = solar ? new Color32(243, 112, 47, 245) : new Color32(43, 223, 151, 245);
            glow.a *= alpha;
            Color light = Champagne;
            light.a *= alpha;
            Vector2 travel = head - from;
            Vector2 normal = travel.sqrMagnitude > .01f ? new Vector2(-travel.y, travel.x).normalized : Vector2.up;
            Vector2 Trail(float t, float side) => Vector2.Lerp(from, head, t) +
                normal * (width * Mathf.Sin(t * Turn * 1.5f - phase * Turn) * Mathf.Sin(t * Mathf.PI) * side);

            int strands = solar ? 2 : 1;
            for (int strand = 0; strand < strands; strand++)
            {
                pen.BeginPath();
                pen.MoveTo(from);
                for (int i = 1; i <= 32; i++)
                    pen.LineTo(Trail(i / 32f, strand == 0 ? 1f : -1f));
                pen.strokeColor = new Color(glow.r, glow.g, glow.b, glow.a * .32f);
                pen.lineWidth = width * .43f;
                pen.Stroke();
                pen.strokeColor = strand == 0 ? light : glow;
                pen.lineWidth = width * .15f;
                pen.Stroke();
            }

            for (int i = 1; i <= 13; i++)
            {
                float t = i / 14f;
                Vector2 spark = Trail(t, 1) + normal * (Mathf.Sin(i * 2.4f + phase * Turn) * width * .74f);
                float size = width * (.08f + t * .1f);
                Diamond(pen, spark, size, size * 1.55f, i % 3 == 0 ? light : glow);
            }
            PartyInk.Oval(pen, head, width * .36f, width * .36f, glow);
            Diamond(pen, head, width * .20f, width * .30f, light);
        }

        internal static bool PaintProp(Painter2D pen, Rect rect, string id)
        {
            if (!CosmeticCatalog.TryGetProp(id, out _))
                return false;

            float unit = Mathf.Min(rect.width, rect.height);
            Vector2 P(float x, float y) => Point(rect, x, y);
            float line = unit * .023f;
            PartyInk.Oval(pen, rect.center, unit * .39f, unit * .39f, new Color32(22, 53, 48, 255), Gold, line);
            switch (id)
            {
                case "prop-folding-fan":
                    PartyInk.Shape(pen, new Color32(150, 43, 58, 255), Gold, line,
                        P(.5f, .73f), P(.22f, .42f), P(.34f, .29f), P(.5f, .24f), P(.66f, .29f), P(.78f, .42f));
                    foreach (float x in new[] { .34f, .5f, .66f })
                        PartyInk.Shape(pen, Color.clear, Champagne, line * .65f, P(.5f, .73f), P(x, .29f));
                    break;
                case "prop-champagne-toast":
                    PartyInk.Shape(pen, Champagne, Gold, line,
                        P(.36f, .28f), P(.58f, .33f), P(.51f, .53f), P(.42f, .56f), P(.35f, .48f));
                    PartyInk.Shape(pen, Color.clear, Champagne, line, P(.43f, .56f), P(.39f, .7f), P(.32f, .73f), P(.48f, .73f));
                    Diamond(pen, P(.65f, .28f), unit * .035f, unit * .065f, Champagne);
                    break;
                case "prop-jade-thumbsup":
                    PartyInk.Shape(pen, new Color32(34, 168, 111, 255), Champagne, line, P(.29f, .47f),
                        P(.41f, .47f), P(.49f, .27f), P(.57f, .31f), P(.56f, .46f), P(.71f, .46f),
                        P(.68f, .68f), P(.61f, .73f), P(.29f, .69f));
                    PartyInk.Shape(pen, Color.clear, Champagne, line, P(.39f, .49f), P(.39f, .69f));
                    break;
                case "prop-golden-ingot":
                    PartyInk.Shape(pen, Gold, Champagne, line,
                        P(.23f, .42f), P(.41f, .46f), P(.59f, .46f), P(.77f, .42f), P(.69f, .65f), P(.31f, .65f));
                    PartyInk.Oval(pen, P(.5f, .48f), unit * .16f, unit * .15f, Champagne, Gold, line);
                    Diamond(pen, P(.5f, .46f), unit * .038f, unit * .05f, Gold);
                    break;
            }
            return true;
        }

        private static Vector2 Point(Rect rect, float x, float y) =>
            new Vector2(rect.xMin + rect.width * x, rect.yMin + rect.height * y);

        private static Vector2 Direction(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

        private static Vector2[] Corners(Rect rect, float inset) => new[]
        {
            Point(rect, inset, inset), Point(rect, 1 - inset, inset),
            Point(rect, inset, 1 - inset), Point(rect, 1 - inset, 1 - inset)
        };

        private static void Diamond(Painter2D pen, Vector2 center, float x, float y, Color fill, Color edge = default, float line = 0) =>
            Polygon(pen, center, new Vector2(x, y), 4, 0f, fill, edge, line);

        private static void Polygon(Painter2D pen, Vector2 center, Vector2 radius, int sides, float start,
            Color fill, Color edge, float line)
        {
            pen.BeginPath();
            pen.MoveTo(center + Vector2.Scale(radius, Direction(start)));
            for (int i = 1; i < sides; i++)
                pen.LineTo(center + Vector2.Scale(radius, Direction(start + i * Turn / sides)));
            pen.ClosePath();
            if (fill.a > 0)
            {
                pen.fillColor = fill;
                pen.Fill();
            }
            if (line > 0)
            {
                pen.strokeColor = edge;
                pen.lineWidth = line;
                pen.Stroke();
            }
        }

        private static void Rounded(Painter2D pen, Rect rect, float insetX, float insetY,
            Color fill, Color edge = default, float lineRatio = 0f)
        {
            float unit = Mathf.Min(rect.width, rect.height);
            Vector2 origin = Point(rect, insetX, insetY);
            VectorPlayingCard.DrawRoundedRect(pen, origin.x, origin.y,
                rect.width * (1 - 2 * insetX), rect.height * (1 - 2 * insetY), unit * .07f);
            if (fill.a > 0)
            {
                pen.fillColor = fill;
                pen.Fill();
            }
            if (lineRatio > 0f)
            {
                pen.strokeColor = edge;
                pen.lineWidth = unit * lineRatio;
                pen.Stroke();
            }
        }
    }
}
