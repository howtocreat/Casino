using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    /// <summary>
    /// Shared active cosmetic table theme state and palette lookup for both single-player stages and LAN PartyFelt.
    /// </summary>
    public static class CasinoTableThemeStyle
    {
        public readonly struct ThemePalette
        {
            public readonly string Id;
            public readonly bool IsLegendary;
            public readonly Color32 RailOuter;
            public readonly Color32 RailTrim;
            public readonly Color32 RailInner;
            public readonly Color32 RailGold;
            public readonly Color32 FeltDark;
            public readonly Color32 FeltLight;
            public readonly Color32 FeltInnerLine;
            public readonly Color32 FeltSubLine;
            public readonly Color32 AccentGlow;
            public readonly Color32 ShimmerTint;
            public readonly Color32 PatternTint;

            public ThemePalette(string id, bool isLegendary, Color32 railOuter, Color32 railTrim, Color32 railInner,
                Color32 railGold, Color32 feltDark, Color32 feltLight, Color32 feltInnerLine, Color32 feltSubLine,
                Color32 accentGlow, Color32 shimmerTint, Color32 patternTint)
            {
                Id = id;
                IsLegendary = isLegendary;
                RailOuter = railOuter;
                RailTrim = railTrim;
                RailInner = railInner;
                RailGold = railGold;
                FeltDark = feltDark;
                FeltLight = feltLight;
                FeltInnerLine = feltInnerLine;
                FeltSubLine = feltSubLine;
                AccentGlow = accentGlow;
                ShimmerTint = shimmerTint;
                PatternTint = patternTint;
            }
        }

        private static string activeThemeId = "table-green-felt";
        private static bool compactAnimations;

        public static event Action Changed;

        public static string ActiveThemeId => activeThemeId;
        public static bool CompactAnimations => compactAnimations;

        public static void SetTheme(string themeId, bool compact)
        {
            string normalized = NormalizeThemeId(themeId);
            bool changed = activeThemeId != normalized || compactAnimations != compact;
            activeThemeId = normalized;
            compactAnimations = compact;
            if (changed)
                Changed?.Invoke();
        }

        public static void SetCompactAnimations(bool compact)
        {
            if (compactAnimations == compact)
                return;
            compactAnimations = compact;
            Changed?.Invoke();
        }

        public static string NormalizeThemeId(string themeId) => CosmeticCatalog.NormalizeId(CosmeticCategory.TableTheme, themeId);

        public static bool IsLegendaryTheme(string themeId) => CosmeticCatalog.TryGet(themeId, out CosmeticItem item) &&
            item.Category == CosmeticCategory.TableTheme && item.Rarity == CosmeticRarity.Legendary;

        public static ThemePalette PaletteFor(string themeId) => NormalizeThemeId(themeId) switch
        {
            "table-jade-teahouse" => new ThemePalette(
                "table-jade-teahouse", false,
                railOuter: new Color32(62, 37, 29, 255),
                railTrim: new Color32(158, 122, 74, 255),
                railInner: new Color32(28, 44, 42, 255),
                railGold: new Color32(214, 186, 126, 255),
                feltDark: new Color32(18, 57, 56, 255),
                feltLight: new Color32(29, 86, 82, 255),
                feltInnerLine: new Color32(142, 188, 166, 155),
                feltSubLine: new Color32(106, 152, 134, 110),
                accentGlow: new Color32(246, 198, 114, 42),
                shimmerTint: new Color32(198, 240, 224, 26),
                patternTint: new Color32(168, 214, 194, 40)),

            "table-golden-banquet" => new ThemePalette(
                "table-golden-banquet", true,
                railOuter: new Color32(72, 28, 24, 255),
                railTrim: new Color32(218, 174, 92, 255),
                railInner: new Color32(46, 18, 22, 255),
                railGold: new Color32(248, 212, 126, 255),
                feltDark: new Color32(68, 20, 28, 255),
                feltLight: new Color32(102, 32, 42, 255),
                feltInnerLine: new Color32(236, 192, 108, 175),
                feltSubLine: new Color32(204, 154, 78, 120),
                accentGlow: new Color32(255, 220, 132, 54),
                shimmerTint: new Color32(255, 232, 162, 46),
                patternTint: new Color32(240, 198, 112, 46)),

            "table-glass-ocean" => new ThemePalette(
                "table-glass-ocean", true,
                railOuter: new Color32(30, 44, 74, 255),
                railTrim: new Color32(142, 188, 228, 255),
                railInner: new Color32(20, 28, 54, 255),
                railGold: new Color32(184, 222, 252, 255),
                feltDark: new Color32(19, 34, 70, 255),
                feltLight: new Color32(36, 58, 112, 255),
                feltInnerLine: new Color32(144, 196, 246, 170),
                feltSubLine: new Color32(158, 132, 224, 125),
                accentGlow: new Color32(138, 198, 255, 52),
                shimmerTint: new Color32(192, 228, 255, 48),
                patternTint: new Color32(154, 182, 248, 46)),

            "table-obsidian-vip" => new ThemePalette(
                "table-obsidian-vip", true,
                railOuter: new Color32(24, 26, 32, 255),
                railTrim: new Color32(214, 174, 92, 255),
                railInner: new Color32(15, 17, 21, 255),
                railGold: new Color32(244, 206, 122, 255),
                feltDark: new Color32(18, 20, 26, 255),
                feltLight: new Color32(31, 35, 45, 255),
                feltInnerLine: new Color32(226, 188, 108, 175),
                feltSubLine: new Color32(178, 144, 78, 115),
                accentGlow: new Color32(242, 202, 116, 44),
                shimmerTint: new Color32(252, 222, 148, 42),
                patternTint: new Color32(222, 184, 104, 42)),

            _ => new ThemePalette(
                "table-green-felt", false,
                railOuter: new Color32(55, 43, 29, 255),
                railTrim: new Color32(142, 102, 53, 255),
                railInner: new Color32(30, 35, 26, 255),
                railGold: new Color32(227, 184, 109, 255),
                feltDark: new Color32(22, 61, 43, 255),
                feltLight: new Color32(31, 81, 59, 255),
                feltInnerLine: new Color32(127, 141, 93, 150),
                feltSubLine: new Color32(105, 123, 79, 115),
                accentGlow: new Color32(224, 198, 134, 26),
                shimmerTint: new Color32(236, 220, 172, 22),
                patternTint: new Color32(165, 186, 136, 30))
        };

        internal static void PaintOvalFelt(Painter2D pen, Rect rect, string themeId, float shimmerPhase, bool compact)
        {
            Vector2 center = rect.center;
            float x = rect.width * 0.5f - Mathf.Min(15f, rect.width * 0.05f);
            float y = rect.height * 0.5f - Mathf.Min(28f, rect.height * 0.08f);
            if (x < 24f || y < 18f)
                return;
            if (PavilionCosmeticArt.PaintTable(pen, rect, themeId, oval: true, phase: compact ? .35f : shimmerPhase))
                return;

            ThemePalette pal = PaletteFor(themeId);
            float rimScale = Mathf.Clamp(Mathf.Min(x, y) / 140f, 0.35f, 1.0f);
            float pad1 = 5f * rimScale;
            float pad2 = 16f * rimScale;

            PartyInk.Oval(pen, center + new Vector2(0, 8f * rimScale), x + 4f * rimScale, y + 1f, new Color32(6, 12, 12, 175));
            PartyInk.Oval(pen, center, x, y, pal.RailOuter, pal.RailTrim, 2f * rimScale);
            PartyInk.Oval(pen, center, x - pad1, y - pad1, pal.RailInner, pal.RailGold, 1.8f * rimScale);
            PartyInk.Oval(pen, center, x - pad2, y - pad2, pal.FeltDark, pal.RailTrim, 1.8f * rimScale);

            float fx = x - pad2;
            float fy = y - pad2;
            for (int i = 1; i <= 12; i++)
            {
                float t = i / 12f;
                PartyInk.Oval(pen, center, fx * (1f - t * 0.06f), fy * (1f - t * 0.28f),
                    Color.Lerp(pal.FeltDark, pal.FeltLight, t));
            }

            // Theme-specific interior texture ornaments
            PaintThemeMotifs(pen, center, fx, fy, pal, oval: true);

            // Inner betting rings
            PartyInk.Oval(pen, center, x * 0.71f, y * 0.61f, Color.clear, pal.FeltInnerLine, 1.35f * rimScale);
            PartyInk.Oval(pen, center, x * 0.70f, y * 0.59f, Color.clear, pal.FeltSubLine, 0.7f * rimScale);

            // Restrained legendary shimmer sweep (static under CompactAnimations)
            if (pal.IsLegendary)
                PaintLegendaryShimmer(pen, center, fx * 0.86f, fy * 0.78f, pal, compact ? 0.35f : shimmerPhase);
        }

        internal static void PaintStageFelt(Painter2D pen, Rect rect, string themeId, float shimmerPhase, bool compact)
        {
            float w = rect.width;
            float h = rect.height;
            if (w < 24f || h < 20f)
                return;
            if (PavilionCosmeticArt.PaintTable(pen, rect, themeId, oval: false, phase: compact ? .32f : shimmerPhase))
                return;

            ThemePalette pal = PaletteFor(themeId);
            float radius = Mathf.Min(10f, Mathf.Min(w, h) * 0.12f);

            // Base outer rail & felt surface
            pen.fillColor = pal.FeltDark;
            VectorPlayingCard.DrawRoundedRect(pen, 0.5f, 0.5f, w - 1f, h - 1f, radius);
            pen.Fill();

            // Soft layered center illumination
            Vector2 center = new Vector2(w * 0.5f, h * 0.44f);
            float rx = w * 0.46f;
            float ry = h * 0.44f;
            for (int i = 0; i < 6; i++)
            {
                float t = (i + 1) / 6f;
                Color c = Color.Lerp(pal.FeltDark, pal.FeltLight, t * 0.88f);
                c.a = 0.55f;
                PartyInk.Oval(pen, center, rx * (1.05f - t * 0.34f), ry * (1.05f - t * 0.36f), c);
            }

            // Subtle double inset brass/theme frame
            float pad1 = Mathf.Min(6f, w * 0.03f);
            float pad2 = pad1 + Mathf.Min(4.5f, w * 0.02f);
            pen.strokeColor = pal.RailTrim;
            pen.lineWidth = 1.4f;
            VectorPlayingCard.DrawRoundedRect(pen, pad1, pad1, w - pad1 * 2f, h - pad1 * 2f, Mathf.Max(3f, radius - 2f));
            pen.Stroke();

            pen.strokeColor = pal.FeltInnerLine;
            pen.lineWidth = 0.85f;
            VectorPlayingCard.DrawRoundedRect(pen, pad2, pad2, w - pad2 * 2f, h - pad2 * 2f, Mathf.Max(2f, radius - 4f));
            pen.Stroke();

            // Theme-specific interior texture ornaments
            PaintThemeMotifs(pen, center, w * 0.43f, h * 0.42f, pal, oval: false);

            // Corner filigree brackets
            float cornerLen = Mathf.Min(18f, Mathf.Min(w, h) * 0.12f);
            pen.strokeColor = pal.RailGold;
            pen.lineWidth = 1.25f;
            DrawCornerBracket(pen, pad2 + 4f, pad2 + 4f, cornerLen, 1f, 1f);
            DrawCornerBracket(pen, w - pad2 - 4f, pad2 + 4f, cornerLen, -1f, 1f);
            DrawCornerBracket(pen, pad2 + 4f, h - pad2 - 4f, cornerLen, 1f, -1f);
            DrawCornerBracket(pen, w - pad2 - 4f, h - pad2 - 4f, cornerLen, -1f, -1f);

            // Restrained legendary shimmer sweep (static under CompactAnimations)
            if (pal.IsLegendary)
                PaintLegendaryShimmer(pen, center, w * 0.42f, h * 0.38f, pal, compact ? 0.32f : shimmerPhase);
        }

        private static void DrawCornerBracket(Painter2D pen, float x, float y, float len, float dx, float dy)
        {
            pen.BeginPath();
            pen.MoveTo(new Vector2(x, y + dy * len));
            pen.LineTo(new Vector2(x, y));
            pen.LineTo(new Vector2(x + dx * len, y));
            pen.Stroke();
        }

        private static void PaintThemeMotifs(Painter2D pen, Vector2 center, float rx, float ry, ThemePalette pal, bool oval)
        {
            pen.strokeColor = pal.PatternTint;
            pen.lineWidth = 0.85f;

            switch (pal.Id)
            {
                case "table-jade-teahouse":
                {
                    // Warm tea-lantern amber top & bottom halos + fine octagonal lattice
                    PartyInk.Oval(pen, center + new Vector2(0, -ry * 0.45f), rx * 0.42f, ry * 0.22f, pal.AccentGlow);
                    PartyInk.Oval(pen, center + new Vector2(0, ry * 0.45f), rx * 0.36f, ry * 0.18f, pal.AccentGlow);
                    float r = Mathf.Min(rx, ry) * 0.48f;
                    DrawRegularPolygon(pen, center, r, 8, pal.PatternTint, 1.0f);
                    DrawRegularPolygon(pen, center, r * 0.72f, 8, pal.PatternTint, 0.7f);
                    break;
                }
                case "table-golden-banquet":
                {
                    // Art-Deco sunburst chandelier rays + concentric gilded banquet rings
                    PartyInk.Oval(pen, center, rx * 0.48f, ry * 0.42f, pal.AccentGlow);
                    pen.strokeColor = pal.PatternTint;
                    pen.lineWidth = 0.9f;
                    int rays = 16;
                    for (int i = 0; i < rays; i++)
                    {
                        float a = i * Mathf.PI * 2f / rays;
                        Vector2 inner = center + new Vector2(Mathf.Cos(a) * rx * 0.20f, Mathf.Sin(a) * ry * 0.20f);
                        Vector2 outer = center + new Vector2(Mathf.Cos(a) * rx * 0.84f, Mathf.Sin(a) * ry * 0.82f);
                        pen.BeginPath();
                        pen.MoveTo(inner);
                        pen.LineTo(outer);
                        pen.Stroke();
                    }
                    PartyInk.Oval(pen, center, rx * 0.52f, ry * 0.46f, Color.clear, pal.PatternTint, 1.0f);
                    break;
                }
                case "table-glass-ocean":
                {
                    // Stained-glass geometric ocean waves & crystalline diamond facets
                    PartyInk.Oval(pen, center + new Vector2(-rx * 0.26f, -ry * 0.15f), rx * 0.44f, ry * 0.36f, pal.AccentGlow);
                    Color violetGlow = new Color32(130, 96, 214, 38);
                    PartyInk.Oval(pen, center + new Vector2(rx * 0.28f, ry * 0.16f), rx * 0.40f, ry * 0.32f, violetGlow);
                    pen.strokeColor = pal.PatternTint;
                    pen.lineWidth = 0.9f;
                    for (int row = -2; row <= 2; row++)
                    {
                        float y = center.y + row * ry * 0.28f;
                        float halfW = oval ? rx * Mathf.Sqrt(Mathf.Max(0.15f, 1f - row * row * 0.14f)) * 0.82f : rx * 0.86f;
                        pen.BeginPath();
                        pen.MoveTo(new Vector2(center.x - halfW, y));
                        pen.BezierCurveTo(
                            new Vector2(center.x - halfW * 0.45f, y - ry * 0.14f),
                            new Vector2(center.x + halfW * 0.45f, y + ry * 0.14f),
                            new Vector2(center.x + halfW, y));
                        pen.Stroke();
                    }
                    DrawRegularPolygon(pen, center, Mathf.Min(rx, ry) * 0.44f, 6, pal.PatternTint, 0.95f);
                    break;
                }
                case "table-obsidian-vip":
                {
                    // Matte obsidian with crisp 24K gold pinstripes & octagonal VIP medallion
                    PartyInk.Oval(pen, center, rx * 0.42f, ry * 0.36f, pal.AccentGlow);
                    pen.strokeColor = pal.PatternTint;
                    pen.lineWidth = 0.85f;
                    for (int k = -2; k <= 2; k++)
                    {
                        if (k == 0) continue;
                        float dx = k * rx * 0.28f;
                        float hSpan = oval ? ry * Mathf.Sqrt(Mathf.Max(0.15f, 1f - (dx / (rx + 1f)) * (dx / (rx + 1f)))) * 0.80f : ry * 0.84f;
                        pen.BeginPath();
                        pen.MoveTo(new Vector2(center.x + dx, center.y - hSpan));
                        pen.LineTo(new Vector2(center.x + dx, center.y + hSpan));
                        pen.Stroke();
                    }
                    float r = Mathf.Min(rx, ry) * 0.46f;
                    DrawRegularPolygon(pen, center, r, 8, pal.FeltInnerLine, 1.15f);
                    DrawRegularPolygon(pen, center, r * 0.62f, 4, pal.PatternTint, 0.9f);
                    break;
                }
                default:
                {
                    // Traditional green baize subtle diamond seam
                    float r = Mathf.Min(rx, ry) * 0.36f;
                    DrawRegularPolygon(pen, center, r, 4, pal.PatternTint, 0.85f);
                    break;
                }
            }
        }

        private static void PaintLegendaryShimmer(Painter2D pen, Vector2 center, float rx, float ry, ThemePalette pal, float phase)
        {
            // Subtle diagonal sheen band sweeping gracefully across the felt
            float sweep = Mathf.Lerp(-0.78f, 0.78f, 0.5f + 0.5f * Mathf.Sin(phase * Mathf.PI * 2f));
            float cx = center.x + sweep * rx * 0.72f;
            float bandW = Mathf.Max(14f, rx * 0.22f);
            float slant = rx * 0.28f;
            float top = center.y - ry * 0.82f;
            float bot = center.y + ry * 0.82f;

            Color sheen = pal.ShimmerTint;
            Color edgeSheen = new Color(sheen.r, sheen.g, sheen.b, sheen.a * 0.45f);

            PartyInk.Shape(pen, edgeSheen, Color.clear, 0f,
                new Vector2(cx - bandW + slant, top),
                new Vector2(cx + bandW + slant, top),
                new Vector2(cx + bandW - slant, bot),
                new Vector2(cx - bandW - slant, bot));

            float coreW = bandW * 0.38f;
            PartyInk.Shape(pen, sheen, Color.clear, 0f,
                new Vector2(cx - coreW + slant, top),
                new Vector2(cx + coreW + slant, top),
                new Vector2(cx + coreW - slant, bot),
                new Vector2(cx - coreW - slant, bot));
        }

        private static void DrawRegularPolygon(Painter2D pen, Vector2 center, float radius, int sides, Color stroke, float width)
        {
            if (radius < 4f)
                return;
            pen.BeginPath();
            for (int i = 0; i < sides; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / sides;
                Vector2 pt = center + new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius);
                if (i == 0) pen.MoveTo(pt); else pen.LineTo(pt);
            }
            pen.ClosePath();
            pen.strokeColor = stroke;
            pen.lineWidth = width;
            pen.Stroke();
        }
    }

    /// <summary>
    /// Live Painter2D vector felt renderer for single-player stages, shop thumbnails, Treasure previews, and Collection Hall.
    /// </summary>
    public sealed class CasinoTableFeltArt : VisualElement
    {
        private readonly bool ovalMode;
        private string overrideThemeId;
        private bool attached;
        private IVisualElementScheduledItem shimmerTick;

        public string EffectiveThemeId => string.IsNullOrEmpty(overrideThemeId)
            ? CasinoTableThemeStyle.ActiveThemeId
            : CasinoTableThemeStyle.NormalizeThemeId(overrideThemeId);

        public CasinoTableFeltArt(bool ovalMode = false, string overrideThemeId = null)
        {
            this.ovalMode = ovalMode;
            this.overrideThemeId = string.IsNullOrEmpty(overrideThemeId) ? null : CasinoTableThemeStyle.NormalizeThemeId(overrideThemeId);
            pickingMode = PickingMode.Ignore;
            AddToClassList(ovalMode ? "cosmetic-felt-oval" : "table-stage-felt-layer");
            generateVisualContent += OnGenerateVisualContent;
            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                attached = true;
                CasinoTableThemeStyle.Changed += OnThemeChanged;
                SyncShimmerSchedule();
                MarkDirtyRepaint();
            });
            RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                attached = false;
                CasinoTableThemeStyle.Changed -= OnThemeChanged;
                StopShimmer();
            });
        }

        public void SetOverrideTheme(string themeId)
        {
            string normalized = string.IsNullOrEmpty(themeId) ? null : CasinoTableThemeStyle.NormalizeThemeId(themeId);
            if (overrideThemeId == normalized)
                return;
            overrideThemeId = normalized;
            SyncShimmerSchedule();
            MarkDirtyRepaint();
        }

        private void OnThemeChanged()
        {
            SyncShimmerSchedule();
            MarkDirtyRepaint();
        }

        private void SyncShimmerSchedule()
        {
            bool shouldAnimate = attached &&
                !Application.isBatchMode &&
                !CasinoTableThemeStyle.CompactAnimations &&
                CasinoTableThemeStyle.IsLegendaryTheme(EffectiveThemeId);

            if (shouldAnimate && shimmerTick == null)
                shimmerTick = schedule.Execute(MarkDirtyRepaint).Every(50);
            else if (!shouldAnimate && shimmerTick != null)
                StopShimmer();
        }

        private void StopShimmer()
        {
            shimmerTick?.Pause();
            shimmerTick = null;
        }

        private void OnGenerateVisualContent(MeshGenerationContext mgc)
        {
            Rect rect = contentRect;
            if (rect.width < 12f || rect.height < 12f)
                return;

            float phase = (Time.realtimeSinceStartup * 0.14f) % 1f;
            bool compact = CasinoTableThemeStyle.CompactAnimations;
            if (ovalMode)
                CasinoTableThemeStyle.PaintOvalFelt(mgc.painter2D, rect, EffectiveThemeId, phase, compact);
            else
                CasinoTableThemeStyle.PaintStageFelt(mgc.painter2D, rect, EffectiveThemeId, phase, compact);
        }
    }

    /// <summary>
    /// Vector vinyl record graphic for Macau jazz BGM tracks in Shop & Collection Hall.
    /// </summary>
    public sealed class CasinoBgmDiscGraphic : VisualElement
    {
        private string trackId;
        private bool spinning;
        private IVisualElementScheduledItem spinTick;

        public CasinoBgmDiscGraphic(string trackId)
        {
            this.trackId = trackId ?? "bgm-lisboa";
            pickingMode = PickingMode.Ignore;
            AddToClassList("cosmetic-bgm-disc");
            generateVisualContent += Draw;
            RegisterCallback<DetachFromPanelEvent>(_ => SetSpinning(false));
        }

        public void SetTrack(string nextTrackId)
        {
            if (trackId == nextTrackId)
                return;
            trackId = nextTrackId ?? "bgm-lisboa";
            MarkDirtyRepaint();
        }

        public void SetSpinning(bool active)
        {
            bool shouldSpin = active && !Application.isBatchMode && !CasinoTableThemeStyle.CompactAnimations;
            spinning = shouldSpin;
            if (shouldSpin && spinTick == null)
                spinTick = schedule.Execute(MarkDirtyRepaint).Every(50);
            else if (!shouldSpin && spinTick != null)
            {
                spinTick.Pause();
                spinTick = null;
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext mgc)
        {
            Rect rect = contentRect;
            float size = Mathf.Min(rect.width, rect.height);
            if (size < 16f)
                return;

            Painter2D p = mgc.painter2D;
            Vector2 c = rect.center;
            float r = size * 0.46f;
            float phase = spinning ? (Time.realtimeSinceStartup * 1.4f) : 0.4f;

            (Color32 labelBg, Color32 accent, Color32 rim) = trackId switch
            {
                "bgm-cotai" => (new Color32(46, 36, 86, 255), new Color32(174, 206, 252, 255), new Color32(128, 152, 224, 255)),
                "bgm-nam-van" => (new Color32(22, 86, 74, 255), new Color32(246, 214, 134, 255), new Color32(126, 208, 178, 255)),
                _ => (new Color32(122, 42, 46, 255), new Color32(242, 204, 128, 255), new Color32(204, 162, 92, 255))
            };

            // Outer vinyl disc
            p.fillColor = new Color32(18, 20, 22, 255);
            p.strokeColor = rim;
            p.lineWidth = 1.6f;
            p.BeginPath();
            p.Arc(c, r, 0f, 360f);
            p.Fill();
            p.Stroke();

            // Vinyl grooves
            p.strokeColor = new Color32(58, 62, 68, 155);
            p.lineWidth = 0.8f;
            for (int g = 1; g <= 4; g++)
            {
                p.BeginPath();
                p.Arc(c, r * (0.48f + g * 0.11f), 0f, 360f);
                p.Stroke();
            }

            // Rotating specular sheen arcs
            float deg = (phase * 57.3f) % 360f;
            p.strokeColor = new Color32(255, 255, 255, 52);
            p.lineWidth = 2.0f;
            p.BeginPath();
            p.Arc(c, r * 0.78f, deg, deg + 42f);
            p.Stroke();
            p.BeginPath();
            p.Arc(c, r * 0.78f, deg + 180f, deg + 222f);
            p.Stroke();

            // Center record label
            p.fillColor = labelBg;
            p.strokeColor = accent;
            p.lineWidth = 1.2f;
            p.BeginPath();
            p.Arc(c, r * 0.40f, 0f, 360f);
            p.Fill();
            p.Stroke();

            // Eighth note motif on center label + spindle hole
            p.fillColor = new Color32(16, 20, 18, 255);
            p.BeginPath();
            p.Arc(c, r * 0.09f, 0f, 360f);
            p.Fill();
            p.strokeColor = accent;
            p.lineWidth = 1.0f;
            p.BeginPath();
            p.Arc(c, r * 0.25f, 0f, 360f);
            p.Stroke();
        }
    }

    /// <summary>
    /// Vector preview stage for LAN interactive party effects (Standard / Golden Dragon / Champagne Rain).
    /// </summary>
    public sealed class CasinoPartyEffectPreview : VisualElement
    {
        private string effectId;
        private float burstStart = -10f;
        private IVisualElementScheduledItem burstTick;

        public CasinoPartyEffectPreview(string effectId)
        {
            this.effectId = effectId ?? "party-effect-standard";
            pickingMode = PickingMode.Ignore;
            AddToClassList("cosmetic-effect-preview");
            generateVisualContent += Draw;
            RegisterCallback<DetachFromPanelEvent>(_ => StopBurst());
        }

        public void SetEffect(string nextEffectId)
        {
            if (effectId == nextEffectId)
                return;
            effectId = nextEffectId ?? "party-effect-standard";
            MarkDirtyRepaint();
        }

        public void TriggerDemo()
        {
            if (Application.isBatchMode || CasinoTableThemeStyle.CompactAnimations)
            {
                burstStart = -10f;
                MarkDirtyRepaint();
                return;
            }
            burstStart = Time.realtimeSinceStartup;
            StopBurst();
            burstTick = schedule.Execute(() =>
            {
                if (Time.realtimeSinceStartup - burstStart > 1.8f)
                    StopBurst();
                MarkDirtyRepaint();
            }).Every(24);
        }

        private void StopBurst()
        {
            burstTick?.Pause();
            burstTick = null;
        }

        private void Draw(MeshGenerationContext mgc)
        {
            Rect rect = contentRect;
            if (rect.width < 20f || rect.height < 20f)
                return;

            Painter2D p = mgc.painter2D;
            float w = rect.width;
            float h = rect.height;
            Vector2 c = rect.center;
            float age = Time.realtimeSinceStartup - burstStart;
            float anim = (age >= 0f && age <= 1.8f) ? (age / 1.8f) : 0.45f;

            // Background vignette
            p.fillColor = new Color32(16, 36, 30, 255);
            p.strokeColor = new Color32(168, 134, 76, 175);
            p.lineWidth = 1.1f;
            VectorPlayingCard.DrawRoundedRect(p, 1f, 1f, w - 2f, h - 2f, 6f);
            p.Fill();
            p.Stroke();

            if (PavilionCosmeticArt.PaintProp(p, rect, effectId))
                return;
            if (PavilionCosmeticArt.IsPavilionEffect(effectId))
            {
                PavilionCosmeticArt.PaintEffect(p, effectId,
                    new Vector2(rect.xMin + w * .15f, rect.yMin + h * .70f),
                    new Vector2(rect.xMin + w * .84f, rect.yMin + h * .33f), Mathf.Min(w, h) * .19f, anim, 1f);
                return;
            }

            switch (effectId)
            {
                case "party-effect-dragon":
                {
                    // Sweeping golden dragon ribbon + crimson-gold festive sparks
                    p.strokeColor = new Color32(250, 206, 98, 245);
                    p.lineWidth = Mathf.Clamp(h * 0.09f, 3f, 7f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(w * 0.12f, h * 0.72f));
                    p.BezierCurveTo(
                        new Vector2(w * 0.34f, h * (0.16f + 0.12f * Mathf.Sin(anim * 6.28f))),
                        new Vector2(w * 0.66f, h * (0.86f - 0.12f * Mathf.Sin(anim * 6.28f))),
                        new Vector2(w * 0.86f, h * 0.28f));
                    p.Stroke();

                    p.strokeColor = new Color32(218, 66, 54, 215);
                    p.lineWidth = Mathf.Clamp(h * 0.04f, 1.5f, 3.2f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(w * 0.14f, h * 0.75f));
                    p.BezierCurveTo(
                        new Vector2(w * 0.36f, h * 0.24f),
                        new Vector2(w * 0.64f, h * 0.80f),
                        new Vector2(w * 0.84f, h * 0.30f));
                    p.Stroke();

                    // Dragon head pearl
                    Vector2 head = new Vector2(w * 0.86f, h * 0.28f);
                    PartyInk.Oval(p, head, 6.5f, 5f, new Color32(255, 224, 128, 255), new Color32(226, 72, 56, 255), 1.3f);
                    for (int i = 0; i < 10; i++)
                    {
                        float t = (i + anim * 3f) % 1f;
                        float sx = Mathf.Lerp(w * 0.18f, w * 0.85f, t);
                        float sy = c.y + Mathf.Sin(t * 7f + i) * h * 0.28f;
                        PartyInk.Oval(p, new Vector2(sx, sy), 2.2f, 2.2f,
                            i % 2 == 0 ? new Color32(255, 232, 148, 225) : new Color32(236, 94, 72, 215));
                    }
                    break;
                }
                case "party-effect-champagne":
                {
                    // Cascading effervescent champagne bubbles & golden celebration starlight
                    for (int i = 0; i < 16; i++)
                    {
                        float col = (i * 0.618f) % 1f;
                        float rise = (anim + i * 0.13f) % 1f;
                        float bx = Mathf.Lerp(w * 0.14f, w * 0.86f, col);
                        float by = Mathf.Lerp(h * 0.86f, h * 0.14f, rise);
                        float rad = 2.2f + (i % 4) * 1.4f;
                        Color fill = new Color32(252, 224, 142, (byte)(120 + (i % 3) * 40));
                        Color stroke = new Color32(255, 246, 206, 225);
                        PartyInk.Oval(p, new Vector2(bx, by), rad, rad, fill, stroke, 0.9f);
                    }
                    // Clinking champagne flute silhouette
                    PartyInk.Shape(p, new Color32(240, 194, 96, 210), new Color32(255, 240, 194, 240), 1.2f,
                        new Vector2(c.x - 14f, c.y - 12f), new Vector2(c.x - 3f, c.y - 12f), new Vector2(c.x - 6f, c.y + 4f), new Vector2(c.x - 11f, c.y + 4f));
                    PartyInk.Shape(p, new Color32(240, 194, 96, 210), new Color32(255, 240, 194, 240), 1.2f,
                        new Vector2(c.x + 3f, c.y - 12f), new Vector2(c.x + 14f, c.y - 12f), new Vector2(c.x + 11f, c.y + 4f), new Vector2(c.x + 6f, c.y + 4f));
                    break;
                }
                default:
                {
                    // Standard Macau prop crest: rose & fan & golden burst
                    PartyInk.Oval(p, c, Mathf.Min(w, h) * 0.24f, Mathf.Min(w, h) * 0.24f,
                        new Color32(34, 72, 56, 255), new Color32(227, 184, 109, 220), 1.3f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f + anim * 0.6f;
                        Vector2 pt = c + new Vector2(Mathf.Cos(a) * w * 0.24f, Mathf.Sin(a) * h * 0.24f);
                        PartyInk.Oval(p, pt, 3.2f, 3.2f, new Color32(236, 196, 122, 220));
                    }
                    PartyInk.Oval(p, c, 6f, 6f, new Color32(204, 62, 74, 255), new Color32(252, 212, 148, 255), 1.1f);
                    break;
                }
            }
        }
    }
}
