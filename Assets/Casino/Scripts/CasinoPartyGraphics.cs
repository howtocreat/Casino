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
        private readonly string overrideThemeId;
        private bool attached;
        private IVisualElementScheduledItem shimmerTick;

        private string EffectiveThemeId => string.IsNullOrEmpty(overrideThemeId)
            ? CasinoTableThemeStyle.ActiveThemeId
            : CasinoTableThemeStyle.NormalizeThemeId(overrideThemeId);

        internal PartyFelt(string overrideThemeId = null)
        {
            this.overrideThemeId = string.IsNullOrEmpty(overrideThemeId) ? null : CasinoTableThemeStyle.NormalizeThemeId(overrideThemeId);
            AddToClassList("party-felt-art");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                attached = true;
                CasinoTableThemeStyle.Changed += OnThemeChanged;
                SyncShimmer();
                MarkDirtyRepaint();
            });
            RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                attached = false;
                CasinoTableThemeStyle.Changed -= OnThemeChanged;
                shimmerTick?.Pause();
                shimmerTick = null;
            });
        }

        private void OnThemeChanged()
        {
            SyncShimmer();
            MarkDirtyRepaint();
        }

        private void SyncShimmer()
        {
            bool shouldAnimate = attached && !Application.isBatchMode &&
                !CasinoTableThemeStyle.CompactAnimations &&
                CasinoTableThemeStyle.IsLegendaryTheme(EffectiveThemeId);
            if (shouldAnimate && shimmerTick == null)
                shimmerTick = schedule.Execute(MarkDirtyRepaint).Every(50);
            else if (!shouldAnimate && shimmerTick != null)
            {
                shimmerTick.Pause();
                shimmerTick = null;
            }
        }

        private void Paint(MeshGenerationContext context)
        {
            float phase = (Time.realtimeSinceStartup * 0.14f) % 1f;
            CasinoTableThemeStyle.PaintOvalFelt(context.painter2D, contentRect,
                EffectiveThemeId, phase, CasinoTableThemeStyle.CompactAnimations);
        }
    }

    internal sealed class PartyChipColumn : VisualElement
    {
        private static readonly Color32[] CeramicColors =
        {
            new Color32(224, 226, 213, 255), new Color32(180, 66, 68, 255), new Color32(80, 159, 206, 255),
            new Color32(162, 113, 205, 255), new Color32(61, 171, 117, 255), new Color32(219, 132, 60, 255),
            new Color32(84, 101, 118, 255), new Color32(48, 147, 146, 255), new Color32(147, 85, 130, 255)
        };

        private static readonly Color32[] CrystalColors =
        {
            new Color32(174, 232, 248, 240), new Color32(222, 102, 134, 240), new Color32(94, 178, 242, 240),
            new Color32(176, 132, 238, 240), new Color32(82, 204, 184, 240), new Color32(240, 184, 96, 240),
            new Color32(126, 156, 218, 240), new Color32(74, 186, 204, 240), new Color32(198, 118, 188, 240)
        };

        private static readonly Color32[] ObsidianColors =
        {
            new Color32(36, 40, 46, 255), new Color32(52, 28, 32, 255), new Color32(28, 38, 52, 255),
            new Color32(42, 30, 52, 255), new Color32(24, 44, 38, 255), new Color32(52, 42, 24, 255),
            new Color32(32, 34, 42, 255), new Color32(24, 42, 44, 255), new Color32(46, 30, 40, 255)
        };

        private static readonly Color32[] JadeColors =
        {
            new Color32(168, 216, 192, 255), new Color32(58, 142, 112, 255), new Color32(42, 128, 118, 255),
            new Color32(76, 152, 114, 255), new Color32(34, 118, 86, 255), new Color32(98, 162, 108, 255),
            new Color32(30, 102, 82, 255), new Color32(48, 138, 122, 255), new Color32(68, 146, 98, 255)
        };

        private readonly int index;
        private readonly long count;
        private readonly int denomination;
        private string overrideStyleId;

        internal PartyChipColumn(int index, long count, string overrideStyleId = null)
        {
            this.index = Math.Clamp(index, 0, CeramicColors.Length - 1);
            this.count = count;
            this.overrideStyleId = string.IsNullOrEmpty(overrideStyleId) ? null : CasinoChipGraphic.NormalizeChipStyle(overrideStyleId);
            denomination = ChipStackAllocator.Denominations[this.index];
            tooltip = $"{denomination:N0} 面额 · {count:N0} 枚";
            AddToClassList("party-chip-column");
            generateVisualContent += Paint;
            RegisterCallback<AttachToPanelEvent>(_ => { CasinoChipGraphic.StyleChanged += OnStyleChanged; MarkDirtyRepaint(); });
            RegisterCallback<DetachFromPanelEvent>(_ => CasinoChipGraphic.StyleChanged -= OnStyleChanged);
        }

        private void OnStyleChanged() => MarkDirtyRepaint();

        private void Paint(MeshGenerationContext context)
        {
            string style = string.IsNullOrEmpty(overrideStyleId) ? CasinoChipGraphic.ActiveChipStyle : overrideStyleId;
            int tiers = count <= 0 ? 1 : Math.Min(6, 1 + (int)Math.Log(count, 2));
            Vector2 point = new Vector2(contentRect.center.x, contentRect.yMax - 4);
            Color color = ColorFor(index, style);
            if (count == 0)
                color.a = .35f;
            for (int tier = 0; tier < tiers; tier++)
                DrawChip(context.painter2D, point - Vector2.up * (tier * 2.3f), color, denomination >= 5000, 1, style);
        }

        private static Color ColorFor(int idx, string style) => style switch
        {
            "chips-crystal" => CrystalColors[idx],
            "chips-obsidian" => ObsidianColors[idx],
            "chips-jade" => JadeColors[idx],
            _ => CeramicColors[idx]
        };

        internal static void DrawChip(Painter2D pen, Vector2 point, Color color, bool plaque, float scale, string style = null)
        {
            string active = string.IsNullOrEmpty(style) ? CasinoChipGraphic.ActiveChipStyle : style;
            if (PavilionCosmeticArt.IsPavilionChip(active))
            {
                var face = new Rect(point.x - 8f * scale, point.y - 4f * scale, 16f * scale, 7f * scale);
                PavilionCosmeticArt.PaintChip(pen, face, active, plaque, color, labeled: false);
                return;
            }
            Color shade = active == "chips-crystal"
                ? color * new Color(.72f, .80f, .86f, 1f)
                : color * new Color(.54f, .56f, .57f, 1f);
            Color edge = active switch
            {
                "chips-obsidian" => new Color(PartyInk.Gold.r, PartyInk.Gold.g, PartyInk.Gold.b, color.a),
                "chips-crystal" => new Color(0.92f, 0.98f, 1f, color.a),
                "chips-jade" => Color.Lerp(color, PartyInk.Gold, .65f),
                _ => Color.Lerp(color, PartyInk.Cream, .6f)
            };
            edge.a = color.a;
            if (plaque)
            {
                Vector2 Angle(float x, float y) => point + new Vector2(x * scale, y * scale);
                PartyInk.Shape(pen, shade, edge, .55f * scale, Angle(-9, 1), Angle(7, 1), Angle(10, -2), Angle(10, -5),
                    Angle(-6, -5), Angle(-9, -2));
                PartyInk.Shape(pen, color, edge, .65f * scale, Angle(-9, -2), Angle(7, -2), Angle(10, -5), Angle(-6, -5));
                return;
            }
            PartyInk.Oval(pen, point + Vector2.up * scale, 8 * scale, 3.1f * scale, shade, edge, .65f * scale);
            PartyInk.Oval(pen, point - Vector2.up * scale, 8 * scale, 3.1f * scale, color, edge, .75f * scale);
            PartyInk.Oval(pen, point - Vector2.up * scale, 4.6f * scale, 1.7f * scale, Color.clear, edge, .55f * scale);
            for (int notch = -1; notch <= 1; notch++)
                PartyInk.Oval(pen, point + new Vector2(notch * 4.9f, 2.3f) * scale, .9f * scale, .45f * scale, edge);
        }
    }

    internal enum PartyMotionKind { Flowers, Coffee, Champagne, Egg, IceWater, Fan, Change, Payout }

    internal sealed class PartyMotion : VisualElement
    {
        private static string equippedEffectId = "party-effect-standard";

        internal static string EquippedEffectId => equippedEffectId;

        internal static void SetEquippedEffect(string effectId) => equippedEffectId = NormalizeEffect(effectId);

        internal static string NormalizeEffect(string effectId) => CosmeticCatalog.NormalizeId(CosmeticCategory.PartyEffect, effectId);

        private readonly Vector2 from;
        private readonly Vector2 to;
        private readonly PartyMotionKind kind;
        private readonly float duration;
        private readonly string effectOverride;
        private readonly PartyProp? prop;
        private readonly float arcHeight;
        private readonly float arcDrift;
        private double start;
        private double current;
        private bool started;
        private bool finished;
        private IVisualElementScheduledItem repaintTick;

        internal bool IsFinished => finished;
        internal string SourceIdentity { get; }

        internal PartyMotion(Vector2 from, Vector2 target, PartyMotionKind kind, float duration, string effectOverride = null,
            PartyProp? prop = null, string sourceIdentity = null, float arcHeight = 68, float arcDrift = 0)
        {
            this.from = from;
            to = target;
            this.kind = kind;
            this.duration = Mathf.Max(0.25f, duration);
            this.effectOverride = string.IsNullOrEmpty(effectOverride) ? null : NormalizeEffect(effectOverride);
            this.prop = prop;
            this.arcHeight = arcHeight;
            this.arcDrift = arcDrift;
            SourceIdentity = sourceIdentity;
            AddToClassList("party-effects");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
            RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                repaintTick?.Pause();
                repaintTick = null;
            });
        }

        internal void Start(double now = -1)
        {
            start = now >= 0 ? now : Time.realtimeSinceStartupAsDouble;
            current = start;
            started = true;
            finished = false;
            MarkDirtyRepaint();
            repaintTick?.Pause();
            repaintTick = schedule.Execute(() => Advance(Time.realtimeSinceStartupAsDouble)).Every(16);
        }

        internal bool Advance(double now)
        {
            if (!started || finished)
                return finished;
            if (now > current)
                current = now;
            if (current - start >= duration)
            {
                finished = true;
                repaintTick?.Pause();
                repaintTick = null;
                RemoveFromHierarchy();
                return true;
            }
            MarkDirtyRepaint();
            return false;
        }

        private void Paint(MeshGenerationContext context)
        {
            if (CasinoTableThemeStyle.CompactAnimations)
                return;
            double elapsed = started ? Math.Max(0, Math.Max(current, Time.realtimeSinceStartupAsDouble) - start) : 0;
            float age = (float)elapsed;
            float flight = Mathf.Clamp01(age / .55f);
            float impact = Mathf.Clamp01((age - .55f) / Math.Max(0.05f, duration - .55f));
            Vector2 point = Vector2.Lerp(from, to, flight) + new Vector2(arcDrift, -arcHeight) * Mathf.Sin(flight * Mathf.PI);
            Painter2D pen = context.painter2D;
            Color gold = PartyInk.Gold;
            Color water = PartyInk.Water;
            Color cream = PartyInk.Cream;
            string activeEffect = effectOverride ?? equippedEffectId;
            bool isProp = kind <= PartyMotionKind.Fan;

            if (prop is PartyProp item)
            {
                float fade = 1 - impact;
                PaintPremiumOverlay(pen, from, to, point, flight, impact, activeEffect, isProp: true);
                if (flight < 1)
                {
                    PartyInk.Oval(pen, point + (from - to).normalized * 21, 3.4f, 3.4f, gold);
                    PartyPropGraphic.Paint(pen, item, point, 32);
                }
                else
                {
                    Color color = PartyPropGraphic.ImpactColor(item);
                    color.a *= fade;
                    Burst(pen, point, color, impact, item >= PartyProp.ChampagneTower ? 16 : 7, 42);
                }
                return;
            }

            if (isProp)
                PaintPremiumOverlay(pen, from, to, point, flight, impact, activeEffect, isProp: true);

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
                    if (kind == PartyMotionKind.Payout)
                        PaintPremiumOverlay(pen, from, to, point, flight, impact, activeEffect, isProp: false);
                    break;
            }
        }

        private static void PaintPremiumOverlay(Painter2D pen, Vector2 from, Vector2 to, Vector2 point,
            float flight, float impact, string activeEffect, bool isProp)
        {
            if (PavilionCosmeticArt.IsPavilionEffect(activeEffect))
            {
                float alpha = Mathf.Clamp01(1f - impact);
                float width = Mathf.Clamp(Vector2.Distance(from, to) * .13f, 10f, 30f);
                Vector2 trailStart = Vector2.Lerp(from, point, Mathf.Max(0f, flight - .55f));
                PavilionCosmeticArt.PaintEffect(pen, activeEffect, trailStart, point, width, flight + impact * .5f, alpha);
            }
            else if (activeEffect == "party-effect-dragon")
            {
                float alpha = Mathf.Clamp01(1f - impact * 0.82f);
                pen.strokeColor = new Color(1f, 0.84f, 0.36f, alpha * 0.92f);
                pen.lineWidth = isProp ? 4.8f : 4.2f;
                pen.BeginPath();
                pen.MoveTo(from);
                pen.BezierCurveTo(from + new Vector2(0, -76), to + new Vector2(0, -56), point);
                pen.Stroke();

                pen.strokeColor = new Color(0.88f, 0.25f, 0.22f, alpha * 0.72f);
                pen.lineWidth = 2.0f;
                pen.BeginPath();
                pen.MoveTo(from + new Vector2(0, 4));
                pen.BezierCurveTo(from + new Vector2(0, -64), to + new Vector2(0, -44), point + new Vector2(0, 3));
                pen.Stroke();

                if (flight < 1f)
                    PartyInk.Oval(pen, point, 8.5f, 6.2f, new Color(1f, 0.88f, 0.44f, 0.85f), new Color(0.88f, 0.26f, 0.2f, 0.95f), 1.4f);
                Burst(pen, point, new Color32(252, 206, 98, 255), impact, 16, 68);
                Burst(pen, point, new Color32(236, 86, 68, 235), impact, 9, 46);
            }
            else if (activeEffect == "party-effect-champagne")
            {
                float trailAlpha = Mathf.Clamp01(1f - impact * 0.75f);
                for (int i = 0; i < 8; i++)
                {
                    float t = Mathf.Clamp01(flight - i * 0.06f);
                    Vector2 trailPt = Vector2.Lerp(from, to, t) - Vector2.up * (Mathf.Sin(t * Mathf.PI) * 68 + i * 3.5f);
                    float r = 2.2f + (i % 3) * 1.1f;
                    PartyInk.Oval(pen, trailPt + new Vector2(((i % 2 == 0) ? 1 : -1) * (4 + i), 0),
                        r, r, new Color(1f, 0.90f, 0.58f, trailAlpha * 0.55f), new Color(1f, 0.97f, 0.82f, trailAlpha * 0.85f), 0.8f);
                }
                Burst(pen, point - Vector2.up * 10f, PartyInk.Gold, impact, 20, 74, upward: true);
                Burst(pen, point, PartyInk.Cream, impact, 12, 48, upward: true);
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
