using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    /// <summary>
    /// Vector-drawn Macau Hall of Honors octagonal medal using UI Toolkit MeshGenerationContext (Painter2D).
    /// Renders bevelled bronze-jade, sterling-scholar, 24K gilded-master, and obsidian-gold legend medallions
    /// with 32 bespoke geometric emblems, appearing as dark-gold bas-relief until unlocked.
    /// </summary>
    public sealed class AchievementMedalGraphic : VisualElement
    {
        private AchievementTier tier;
        private AchievementEmblem emblem;
        private bool unlocked;

        public AchievementMedalGraphic(AchievementTier tier, AchievementEmblem emblem, bool unlocked, bool mini = false)
        {
            this.tier = tier;
            this.emblem = emblem;
            this.unlocked = unlocked;
            pickingMode = PickingMode.Ignore;
            AddToClassList(mini ? "honor-medal-mini" : "honor-medal");
            generateVisualContent += OnGenerateVisualContent;
        }

        public void SetState(AchievementTier nextTier, AchievementEmblem nextEmblem, bool isUnlocked)
        {
            if (tier == nextTier && emblem == nextEmblem && unlocked == isUnlocked)
                return;
            tier = nextTier;
            emblem = nextEmblem;
            unlocked = isUnlocked;
            MarkDirtyRepaint();
        }

        private static (Color32 OuterRim, Color32 InnerRim, Color32 CoreFill, Color32 EmblemStroke, Color32 Sheen) Palette(
            AchievementTier tier, bool unlocked)
        {
            if (!unlocked)
            {
                // Recessed dark-gold / oxidized bronze bas-relief
                return (
                    new Color32(46, 44, 34, 255),
                    new Color32(94, 78, 52, 185),
                    new Color32(23, 33, 28, 255),
                    new Color32(124, 104, 70, 175),
                    new Color32(0, 0, 0, 0)
                );
            }

            return tier switch
            {
                AchievementTier.BronzeJade => (
                    new Color32(168, 114, 64, 255),
                    new Color32(226, 184, 118, 255),
                    new Color32(28, 92, 68, 255),
                    new Color32(246, 224, 174, 255),
                    new Color32(255, 244, 214, 48)
                ),
                AchievementTier.SilverScholar => (
                    new Color32(158, 174, 178, 255),
                    new Color32(232, 240, 242, 255),
                    new Color32(30, 68, 72, 255),
                    new Color32(244, 250, 252, 255),
                    new Color32(255, 255, 255, 55)
                ),
                AchievementTier.GildedMaster => (
                    new Color32(208, 160, 66, 255),
                    new Color32(250, 222, 146, 255),
                    new Color32(18, 76, 52, 255),
                    new Color32(255, 238, 178, 255),
                    new Color32(255, 246, 198, 68)
                ),
                _ => ( // ObsidianLegend (黑金传奇)
                    new Color32(24, 22, 26, 255),
                    new Color32(244, 198, 102, 255),
                    new Color32(48, 20, 26, 255),
                    new Color32(255, 226, 146, 255),
                    new Color32(255, 220, 140, 62)
                )
            };
        }

        private void OnGenerateVisualContent(MeshGenerationContext mgc)
        {
            Rect rect = contentRect;
            if (rect.width < 16f || rect.height < 16f)
                return;

            Painter2D p = mgc.painter2D;
            float w = rect.width;
            float h = rect.height;
            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float rOuter = Mathf.Min(w, h) * 0.47f;
            float rBevel = rOuter * 0.86f;
            float rCore = rOuter * 0.70f;

            var (outerRim, innerRim, coreFill, emblemColor, sheen) = Palette(tier, unlocked);

            // 1. Octagonal outer brass / obsidian frame
            p.fillColor = outerRim;
            p.strokeColor = innerRim;
            p.lineWidth = unlocked ? 1.6f : 1.0f;
            DrawOctagon(p, cx, cy, rOuter);
            p.Fill();
            p.Stroke();

            // 2. Inner octagonal bezel & corner studs
            p.fillColor = coreFill;
            p.strokeColor = innerRim;
            p.lineWidth = unlocked ? 1.2f : 0.8f;
            DrawOctagon(p, cx, cy, rBevel);
            p.Fill();
            p.Stroke();

            if (rOuter >= 20f)
            {
                p.fillColor = innerRim;
                float studR = unlocked ? 1.3f : 0.9f;
                for (int i = 0; i < 8; i++)
                {
                    float a = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                    float sr = (rOuter + rBevel) * 0.5f;
                    p.BeginPath();
                    p.Arc(new Vector2(cx + Mathf.Cos(a) * sr, cy + Mathf.Sin(a) * sr), studR, 0f, 360f);
                    p.Fill();
                }
            }

            // 3. Inner circular jade / crimson-obsidian cabochon ring
            p.strokeColor = new Color32(innerRim.r, innerRim.g, innerRim.b, (byte)(unlocked ? 160 : 80));
            p.lineWidth = 0.9f;
            p.BeginPath();
            p.Arc(new Vector2(cx, cy), rCore, 0f, 360f);
            p.Stroke();

            // 4. Specular diagonal luster when unlocked
            if (unlocked && sheen.a > 0)
            {
                p.fillColor = sheen;
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), rBevel * 0.94f, -155f, -25f);
                p.ClosePath();
                p.Fill();
            }

            // 5. Bespoke geometric emblem
            DrawEmblem(p, emblem, cx, cy, rCore * 0.68f, emblemColor, coreFill, unlocked);
        }

        private static void DrawOctagon(Painter2D p, float cx, float cy, float radius)
        {
            p.BeginPath();
            for (int i = 0; i < 8; i++)
            {
                float angle = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                var pt = new Vector2(cx + Mathf.Cos(angle) * radius, cy + Mathf.Sin(angle) * radius);
                if (i == 0)
                    p.MoveTo(pt);
                else
                    p.LineTo(pt);
            }
            p.ClosePath();
        }

        private static void DrawStarPolygon(Painter2D p, float cx, float cy, int points, float outerR, float innerR, float phaseDeg = -90f)
        {
            p.BeginPath();
            int total = points * 2;
            for (int i = 0; i < total; i++)
            {
                float r = (i % 2 == 0) ? outerR : innerR;
                float a = (phaseDeg + i * (180f / points)) * Mathf.Deg2Rad;
                var pt = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
        }

        private static void DrawEmblem(Painter2D p, AchievementEmblem emblem, float cx, float cy, float r,
            Color32 fg, Color32 bg, bool unlocked)
        {
            p.fillColor = fg;
            p.strokeColor = fg;
            p.lineWidth = unlocked ? 1.5f : 1.15f;

            switch (emblem)
            {
                case AchievementEmblem.SpadeCrest:
                    VectorPlayingCard.DrawSuit(p, Suit.Spades, cx, cy, r * 0.85f, fg);
                    break;

                case AchievementEmblem.CrownNine:
                case AchievementEmblem.SovereignCrown:
                    bool grand = emblem == AchievementEmblem.SovereignCrown;
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx - r * 0.85f, cy + r * 0.50f));
                    p.LineTo(new Vector2(cx - r * 0.92f, cy - r * 0.35f));
                    p.LineTo(new Vector2(cx - r * 0.38f, cy + r * 0.08f));
                    p.LineTo(new Vector2(cx, cy - r * (grand ? 0.82f : 0.65f)));
                    p.LineTo(new Vector2(cx + r * 0.38f, cy + r * 0.08f));
                    p.LineTo(new Vector2(cx + r * 0.92f, cy - r * 0.35f));
                    p.LineTo(new Vector2(cx + r * 0.85f, cy + r * 0.50f));
                    p.ClosePath();
                    p.Fill();
                    if (grand)
                    {
                        p.BeginPath();
                        p.Arc(new Vector2(cx, cy - r * 0.86f), r * 0.14f, 0f, 360f);
                        p.Fill();
                    }
                    break;

                case AchievementEmblem.TwinCards:
                    VectorPlayingCard.DrawRoundedRect(p, cx - r * 0.78f, cy - r * 0.62f, r * 0.88f, r * 1.18f, 2f);
                    p.Stroke();
                    p.fillColor = bg;
                    VectorPlayingCard.DrawRoundedRect(p, cx - r * 0.08f, cy - r * 0.50f, r * 0.88f, r * 1.18f, 2f);
                    p.Fill();
                    p.fillColor = fg;
                    p.Stroke();
                    VectorPlayingCard.DrawSuit(p, Suit.Diamonds, cx + r * 0.36f, cy + r * 0.08f, r * 0.30f, fg);
                    break;

                case AchievementEmblem.SplitArrows:
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx, cy + r * 0.75f));
                    p.LineTo(new Vector2(cx, cy + r * 0.10f));
                    p.LineTo(new Vector2(cx - r * 0.68f, cy - r * 0.55f));
                    p.MoveTo(new Vector2(cx, cy + r * 0.10f));
                    p.LineTo(new Vector2(cx + r * 0.68f, cy - r * 0.55f));
                    p.MoveTo(new Vector2(cx - r * 0.68f, cy - r * 0.18f));
                    p.LineTo(new Vector2(cx - r * 0.68f, cy - r * 0.55f));
                    p.LineTo(new Vector2(cx - r * 0.30f, cy - r * 0.55f));
                    p.MoveTo(new Vector2(cx + r * 0.68f, cy - r * 0.18f));
                    p.LineTo(new Vector2(cx + r * 0.68f, cy - r * 0.55f));
                    p.LineTo(new Vector2(cx + r * 0.30f, cy - r * 0.55f));
                    p.Stroke();
                    break;

                case AchievementEmblem.CrossedBlades:
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx - r * 0.72f, cy + r * 0.72f));
                    p.LineTo(new Vector2(cx + r * 0.72f, cy - r * 0.72f));
                    p.MoveTo(new Vector2(cx + r * 0.72f, cy + r * 0.72f));
                    p.LineTo(new Vector2(cx - r * 0.72f, cy - r * 0.72f));
                    p.MoveTo(new Vector2(cx - r * 0.75f, cy + r * 0.32f));
                    p.LineTo(new Vector2(cx - r * 0.32f, cy + r * 0.75f));
                    p.MoveTo(new Vector2(cx + r * 0.75f, cy + r * 0.32f));
                    p.LineTo(new Vector2(cx + r * 0.32f, cy + r * 0.75f));
                    p.Stroke();
                    break;

                case AchievementEmblem.TwinRings:
                    p.BeginPath();
                    p.Arc(new Vector2(cx - r * 0.28f, cy), r * 0.52f, 0f, 360f);
                    p.Stroke();
                    p.BeginPath();
                    p.Arc(new Vector2(cx + r * 0.28f, cy), r * 0.52f, 0f, 360f);
                    p.Stroke();
                    break;

                case AchievementEmblem.RoyalShield:
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx - r * 0.72f, cy - r * 0.68f));
                    p.LineTo(new Vector2(cx + r * 0.72f, cy - r * 0.68f));
                    p.LineTo(new Vector2(cx + r * 0.64f, cy + r * 0.08f));
                    p.LineTo(new Vector2(cx, cy + r * 0.82f));
                    p.LineTo(new Vector2(cx - r * 0.64f, cy + r * 0.08f));
                    p.ClosePath();
                    p.Stroke();
                    VectorPlayingCard.DrawSuit(p, Suit.Hearts, cx, cy - r * 0.02f, r * 0.36f, fg);
                    break;

                case AchievementEmblem.DragonStar:
                    DrawStarPolygon(p, cx, cy, 8, r * 0.92f, r * 0.40f);
                    p.Fill();
                    p.fillColor = bg;
                    p.BeginPath();
                    p.Arc(new Vector2(cx, cy), r * 0.26f, 0f, 360f);
                    p.Fill();
                    break;

                case AchievementEmblem.TripleFlame:
                    for (int i = -1; i <= 1; i++)
                    {
                        float ox = cx + i * r * 0.44f;
                        float top = cy - r * (i == 0 ? 0.82f : 0.48f);
                        p.BeginPath();
                        p.MoveTo(new Vector2(ox, top));
                        p.BezierCurveTo(new Vector2(ox + r * 0.28f, cy), new Vector2(ox + r * 0.22f, cy + r * 0.55f), new Vector2(ox, cy + r * 0.72f));
                        p.BezierCurveTo(new Vector2(ox - r * 0.22f, cy + r * 0.55f), new Vector2(ox - r * 0.28f, cy), new Vector2(ox, top));
                        p.ClosePath();
                        p.Fill();
                    }
                    break;

                case AchievementEmblem.BrassBell:
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx - r * 0.72f, cy + r * 0.42f));
                    p.BezierCurveTo(new Vector2(cx - r * 0.55f, cy - r * 0.65f), new Vector2(cx + r * 0.55f, cy - r * 0.65f), new Vector2(cx + r * 0.72f, cy + r * 0.42f));
                    p.ClosePath();
                    p.Fill();
                    p.BeginPath();
                    p.Arc(new Vector2(cx, cy + r * 0.62f), r * 0.18f, 0f, 360f);
                    p.Fill();
                    break;

                case AchievementEmblem.VipPlaque:
                    VectorPlayingCard.DrawRoundedRect(p, cx - r * 0.88f, cy - r * 0.52f, r * 1.76f, r * 1.04f, 3f);
                    p.Stroke();
                    VectorPlayingCard.DrawRoundedRect(p, cx - r * 0.62f, cy - r * 0.28f, r * 1.24f, r * 0.56f, 1.5f);
                    p.Fill();
                    break;

                case AchievementEmblem.HexStar:
                    DrawStarPolygon(p, cx, cy, 6, r * 0.88f, r * 0.45f);
                    p.Stroke();
                    p.BeginPath();
                    p.Arc(new Vector2(cx, cy), r * 0.22f, 0f, 360f);
                    p.Fill();
                    break;

                case AchievementEmblem.CoinCascade:
                    for (int i = 0; i < 3; i++)
                    {
                        float oy = cy + (1 - i) * r * 0.34f;
                        p.fillColor = bg;
                        p.BeginPath();
                        p.Arc(new Vector2(cx + (i - 1) * r * 0.18f, oy), r * 0.44f, 0f, 360f);
                        p.Fill();
                        p.Stroke();
                    }
                    break;

                case AchievementEmblem.SunburstDiamond:
                    DrawStarPolygon(p, cx, cy, 4, r * 0.94f, r * 0.36f, -90f);
                    p.Fill();
                    DrawStarPolygon(p, cx, cy, 4, r * 0.68f, r * 0.26f, -45f);
                    p.Stroke();
                    break;

                case AchievementEmblem.LaurelThrone:
                    p.BeginPath();
                    p.Arc(new Vector2(cx, cy + r * 0.05f), r * 0.78f, 30f, 150f);
                    p.Stroke();
                    p.BeginPath();
                    p.Arc(new Vector2(cx, cy + r * 0.05f), r * 0.78f, 210f, 330f);
                    p.Stroke();
                    DrawStarPolygon(p, cx, cy - r * 0.06f, 5, r * 0.52f, r * 0.22f);
                    p.Fill();
                    break;

                case AchievementEmblem.SilverDome:
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx - r * 0.82f, cy + r * 0.42f));
                    p.BezierCurveTo(new Vector2(cx - r * 0.72f, cy - r * 0.55f), new Vector2(cx + r * 0.72f, cy - r * 0.55f), new Vector2(cx + r * 0.82f, cy + r * 0.42f));
                    p.ClosePath();
                    p.Stroke();
                    p.BeginPath();
                    p.Arc(new Vector2(cx, cy - r * 0.52f), r * 0.14f, 0f, 360f);
                    p.Fill();
                    for (int b = 0; b < 4; b++)
                    {
                        p.BeginPath();
                        p.Arc(new Vector2(cx - r * 0.54f + b * r * 0.36f, cy + r * 0.68f), r * 0.11f, 0f, 360f);
                        p.Fill();
                    }
                    break;

                case AchievementEmblem.Trefoil:
                    VectorPlayingCard.DrawSuit(p, Suit.Clubs, cx, cy, r * 0.84f, fg);
                    break;

                case AchievementEmblem.DicePair:
                case AchievementEmblem.DiceTriad:
                    int count = emblem == AchievementEmblem.DiceTriad ? 3 : 2;
                    for (int d = 0; d < count; d++)
                    {
                        float dx = count == 2 ? cx + (d == 0 ? -0.42f : 0.42f) * r : cx + (d == 0 ? -0.46f : d == 1 ? 0.46f : 0f) * r;
                        float dy = count == 2 ? cy + (d == 0 ? -0.18f : 0.22f) * r : cy + (d == 2 ? -0.42f : 0.34f) * r;
                        VectorPlayingCard.DrawRoundedRect(p, dx - r * 0.36f, dy - r * 0.36f, r * 0.72f, r * 0.72f, 2f);
                        p.Stroke();
                        p.BeginPath();
                        p.Arc(new Vector2(dx, dy), r * 0.10f, 0f, 360f);
                        p.Fill();
                    }
                    break;

                case AchievementEmblem.RouletteWheel:
                    p.BeginPath();
                    p.Arc(new Vector2(cx, cy), r * 0.82f, 0f, 360f);
                    p.Stroke();
                    p.BeginPath();
                    p.Arc(new Vector2(cx, cy), r * 0.38f, 0f, 360f);
                    p.Stroke();
                    for (int s = 0; s < 4; s++)
                    {
                        float a = s * 45f * Mathf.Deg2Rad;
                        p.BeginPath();
                        p.MoveTo(new Vector2(cx - Mathf.Cos(a) * r * 0.80f, cy - Mathf.Sin(a) * r * 0.80f));
                        p.LineTo(new Vector2(cx + Mathf.Cos(a) * r * 0.80f, cy + Mathf.Sin(a) * r * 0.80f));
                        p.Stroke();
                    }
                    break;

                case AchievementEmblem.TripleSeven:
                    for (int k = -1; k <= 1; k++)
                    {
                        float ox = cx + k * r * 0.48f;
                        p.BeginPath();
                        p.MoveTo(new Vector2(ox - r * 0.22f, cy - r * 0.48f));
                        p.LineTo(new Vector2(ox + r * 0.22f, cy - r * 0.48f));
                        p.LineTo(new Vector2(ox - r * 0.08f, cy + r * 0.52f));
                        p.Stroke();
                    }
                    break;

                case AchievementEmblem.PokerChipStar:
                    p.BeginPath();
                    p.Arc(new Vector2(cx, cy), r * 0.82f, 0f, 360f);
                    p.Stroke();
                    DrawStarPolygon(p, cx, cy, 5, r * 0.58f, r * 0.25f);
                    p.Fill();
                    break;

                case AchievementEmblem.DecagonLotus:
                    DrawStarPolygon(p, cx, cy, 10, r * 0.90f, r * 0.54f);
                    p.Stroke();
                    DrawStarPolygon(p, cx, cy, 5, r * 0.48f, r * 0.22f);
                    p.Fill();
                    break;

                case AchievementEmblem.GiftSeal:
                    VectorPlayingCard.DrawRoundedRect(p, cx - r * 0.68f, cy - r * 0.52f, r * 1.36f, r * 1.18f, 2.5f);
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx, cy - r * 0.52f));
                    p.LineTo(new Vector2(cx, cy + r * 0.66f));
                    p.MoveTo(new Vector2(cx - r * 0.68f, cy + r * 0.04f));
                    p.LineTo(new Vector2(cx + r * 0.68f, cy + r * 0.04f));
                    p.Stroke();
                    break;

                case AchievementEmblem.CompassRose:
                    DrawStarPolygon(p, cx, cy, 4, r * 0.92f, r * 0.24f);
                    p.Stroke();
                    p.BeginPath();
                    p.Arc(new Vector2(cx, cy), r * 0.52f, 0f, 360f);
                    p.Stroke();
                    break;

                case AchievementEmblem.VaultKey:
                    p.BeginPath();
                    p.Arc(new Vector2(cx - r * 0.34f, cy), r * 0.38f, 0f, 360f);
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx + r * 0.04f, cy));
                    p.LineTo(new Vector2(cx + r * 0.82f, cy));
                    p.LineTo(new Vector2(cx + r * 0.82f, cy + r * 0.32f));
                    p.MoveTo(new Vector2(cx + r * 0.52f, cy));
                    p.LineTo(new Vector2(cx + r * 0.52f, cy + r * 0.26f));
                    p.Stroke();
                    break;

                case AchievementEmblem.DragonScroll:
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx - r * 0.72f, cy - r * 0.45f));
                    p.BezierCurveTo(new Vector2(cx - r * 0.15f, cy - r * 0.90f), new Vector2(cx + r * 0.15f, cy), new Vector2(cx + r * 0.72f, cy - r * 0.35f));
                    p.MoveTo(new Vector2(cx - r * 0.72f, cy + r * 0.35f));
                    p.BezierCurveTo(new Vector2(cx - r * 0.15f, cy - r * 0.10f), new Vector2(cx + r * 0.15f, cy + r * 0.80f), new Vector2(cx + r * 0.72f, cy + r * 0.45f));
                    p.Stroke();
                    break;

                case AchievementEmblem.BalanceScale:
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx, cy - r * 0.72f));
                    p.LineTo(new Vector2(cx, cy + r * 0.72f));
                    p.MoveTo(new Vector2(cx - r * 0.72f, cy - r * 0.32f));
                    p.LineTo(new Vector2(cx + r * 0.72f, cy - r * 0.32f));
                    p.MoveTo(new Vector2(cx - r * 0.42f, cy + r * 0.72f));
                    p.LineTo(new Vector2(cx + r * 0.42f, cy + r * 0.72f));
                    p.Stroke();
                    p.BeginPath();
                    p.Arc(new Vector2(cx - r * 0.58f, cy + r * 0.14f), r * 0.22f, 0f, 180f);
                    p.Stroke();
                    p.BeginPath();
                    p.Arc(new Vector2(cx + r * 0.58f, cy + r * 0.14f), r * 0.22f, 0f, 180f);
                    p.Stroke();
                    break;

                case AchievementEmblem.HourglassCrest:
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx - r * 0.58f, cy - r * 0.68f));
                    p.LineTo(new Vector2(cx + r * 0.58f, cy - r * 0.68f));
                    p.LineTo(new Vector2(cx - r * 0.58f, cy + r * 0.68f));
                    p.LineTo(new Vector2(cx + r * 0.58f, cy + r * 0.68f));
                    p.ClosePath();
                    p.Stroke();
                    break;

                case AchievementEmblem.GrandPavilion:
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx - r * 0.88f, cy - r * 0.10f));
                    p.LineTo(new Vector2(cx, cy - r * 0.78f));
                    p.LineTo(new Vector2(cx + r * 0.88f, cy - r * 0.10f));
                    p.ClosePath();
                    p.Fill();
                    for (int col = -1; col <= 1; col++)
                    {
                        p.BeginPath();
                        p.MoveTo(new Vector2(cx + col * r * 0.48f, cy - r * 0.08f));
                        p.LineTo(new Vector2(cx + col * r * 0.48f, cy + r * 0.65f));
                        p.Stroke();
                    }
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx - r * 0.78f, cy + r * 0.68f));
                    p.LineTo(new Vector2(cx + r * 0.78f, cy + r * 0.68f));
                    p.Stroke();
                    break;

                default: // ClubMonogram
                    DrawOctagon(p, cx, cy, r * 0.86f);
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx - r * 0.44f, cy + r * 0.42f));
                    p.LineTo(new Vector2(cx - r * 0.44f, cy - r * 0.42f));
                    p.LineTo(new Vector2(cx, cy + r * 0.08f));
                    p.LineTo(new Vector2(cx + r * 0.44f, cy - r * 0.42f));
                    p.LineTo(new Vector2(cx + r * 0.44f, cy + r * 0.42f));
                    p.Stroke();
                    break;
            }
        }
    }

    public sealed partial class CasinoView
    {
        private sealed class HonorCardRefs
        {
            public VisualElement Card;
            public AchievementMedalGraphic Medal;
            public VisualElement ProgressFill;
            public Label ProgressText;
            public Label TimeText;
        }

        private AchievementCategory? honorCategoryFilter;
        private AchievementTier? honorTierFilter;
        private bool? honorUnlockedFilter;
        private bool confirmResetHonors;
        private int lastHonorsRevision = -1;
        private AchievementTracker lastPartyHonorTracker;
        private int lastPartyHonorsRevision = -1;

        private Label honorsOverallTitle;
        private VisualElement honorsOverallFill;
        private readonly Dictionary<AchievementTier, Label> honorTierCounts = new Dictionary<AchievementTier, Label>();
        private readonly Dictionary<AchievementTier, Button> honorTierButtons = new Dictionary<AchievementTier, Button>();
        private readonly Dictionary<string, Button> honorFilterButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, HonorCardRefs> honorCards = new Dictionary<string, HonorCardRefs>();
        private VisualElement honorsGridHost;
        private Label honorsEmptyLabel;
        private VisualElement honorsResetHost;

        // Floating non-layout-shifting unlock toast (mounted once in persistent root shell)
        private VisualElement honorToastOverlay;
        private AchievementMedalGraphic honorToastMedal;
        private Label honorToastEyebrow;
        private Label honorToastTitle;
        private Label honorToastReward;
        private Label honorToastDesc;

        private void ResetAchievementsReferences()
        {
            lastHonorsRevision = -1;
            confirmResetHonors = false;
            honorsOverallTitle = null;
            honorsOverallFill = null;
            honorTierCounts.Clear();
            honorTierButtons.Clear();
            honorFilterButtons.Clear();
            honorCards.Clear();
            honorsGridHost = null;
            honorsEmptyLabel = null;
            honorsResetHost = null;
        }

        private VisualElement BuildHonorToastOverlay()
        {
            // Position: absolute overlay so unlocking an achievement NEVER shifts any page or header height!
            honorToastOverlay = Box("honor-toast-overlay");
            honorToastOverlay.name = "honor-unlock-toast";
            honorToastOverlay.pickingMode = PickingMode.Ignore;
            honorToastOverlay.style.display = DisplayStyle.None;

            honorToastMedal = new AchievementMedalGraphic(AchievementTier.GildedMaster, AchievementEmblem.ClubMonogram, true, mini: true);
            honorToastOverlay.Add(honorToastMedal);

            var copy = Box("honor-toast-copy");
            copy.pickingMode = PickingMode.Ignore;
            honorToastEyebrow = Txt("鎏金成就解锁", "honor-toast-eyebrow");
            var titleLine = Box("honor-toast-title-row");
            titleLine.pickingMode = PickingMode.Ignore;
            honorToastTitle = Txt(string.Empty, "honor-toast-title");
            honorToastTitle.name = "honor-toast-title";
            honorToastReward = Txt(string.Empty, "honor-toast-reward");
            honorToastReward.name = "honor-toast-reward";
            titleLine.Add(honorToastTitle);
            titleLine.Add(honorToastReward);
            honorToastDesc = Txt(string.Empty, "honor-toast-desc");
            copy.Add(honorToastEyebrow);
            copy.Add(titleLine);
            copy.Add(honorToastDesc);
            honorToastOverlay.Add(copy);

            RefreshHonorToast();
            return honorToastOverlay;
        }

        private void RefreshHonorToast()
        {
            if (honorToastOverlay == null)
                return;

            AchievementDefinition active = controller.ActiveHonorToast;
            if (active == null)
            {
                honorToastOverlay.style.display = DisplayStyle.None;
                return;
            }

            honorToastOverlay.style.display = DisplayStyle.Flex;
            honorToastMedal.SetState(active.Tier, active.Emblem, true);
            int reward = HonorJincanRewards.AmountFor(active.Tier);
            honorToastEyebrow.text = $"鎏金成就解锁 · {AchievementTracker.TierName(active.Tier)}";
            honorToastTitle.text = active.Title;
            if (honorToastReward != null)
                honorToastReward.text = $"✦ +{reward} 金灿";
            honorToastDesc.text = active.Description;
        }

        private void BuildAchievements(VisualElement page)
        {
            page.Add(Heading("成就馆", "单人荣誉在本机共用，联机雅局勋章随当前名片档案保存。", "HALL OF HONORS"));

            // 1. Master progress & 4-tier medal summary
            var hero = Box("honors-summary-panel");
            var topRow = Box("honors-summary-header");
            honorsOverallTitle = Txt(string.Empty, "play-title");
            honorsOverallTitle.name = "honors-overall-count";
            topRow.Add(honorsOverallTitle);
            topRow.Add(Txt("未解锁呈暗金浮雕 · 达成瞬间点亮光泽并记录时间", "floor-muted"));
            hero.Add(topRow);

            var barTrack = Box("honors-master-track");
            honorsOverallFill = Box("honors-master-fill");
            honorsOverallFill.name = "honors-overall-fill";
            barTrack.Add(honorsOverallFill);
            hero.Add(barTrack);

            var tiersRow = Box("honors-tiers-row");
            honorTierCounts.Clear();
            honorTierButtons.Clear();
            AchievementEmblem[] sampleEmblems =
            {
                AchievementEmblem.SpadeCrest,
                AchievementEmblem.TwinCards,
                AchievementEmblem.RoyalShield,
                AchievementEmblem.DragonStar
            };
            foreach (AchievementTier tier in Enum.GetValues(typeof(AchievementTier)))
            {
                AchievementTier selectedTier = tier;
                string tierSlug = selectedTier.ToString().ToLowerInvariant();
                var pill = Btn(string.Empty, () => ToggleHonorTierFilter(selectedTier),
                    "honors-tier-pill honor-tier-" + tierSlug, "honor-tier-" + tierSlug);
                pill.tooltip = $"点击筛选「{AchievementTracker.TierName(selectedTier)}」段位成就，再次点击取消筛选";
                pill.Add(new AchievementMedalGraphic(selectedTier, sampleEmblems[(int)selectedTier], true, mini: true));
                var textCol = Box("honors-tier-copy");
                textCol.pickingMode = PickingMode.Ignore;
                textCol.Add(Txt(AchievementTracker.TierName(selectedTier), "honors-tier-name"));
                var countLbl = Txt(string.Empty, "honors-tier-count");
                countLbl.name = "honors-tier-count-" + tierSlug;
                textCol.Add(countLbl);
                pill.Add(textCol);
                tiersRow.Add(pill);
                honorTierCounts[selectedTier] = countLbl;
                honorTierButtons[selectedTier] = pill;
            }
            hero.Add(tiersRow);
            page.Add(hero);

            // 2. Category & Unlock State Filters
            var filterWrap = Box("honors-filter-bar");
            honorFilterButtons.Clear();

            var catTabs = Box("floor-tabs");
            catTabs.Add(Txt("分类", "control-label"));
            AddHonorFilterBtn(catTabs, "cat-all", "全部荣誉", "honor-cat-all", () =>
            {
                honorCategoryFilter = null;
                lastHonorsRevision = -1;
                RefreshAchievements();
            });
            foreach (AchievementCategory cat in Enum.GetValues(typeof(AchievementCategory)))
            {
                AchievementCategory c = cat;
                AddHonorFilterBtn(catTabs, "cat-" + (int)c, AchievementTracker.CategoryName(c), "honor-cat-" + (int)c, () =>
                {
                    honorCategoryFilter = c;
                    lastHonorsRevision = -1;
                    RefreshAchievements();
                });
            }
            filterWrap.Add(catTabs);

            var stateTabs = Box("floor-tabs");
            stateTabs.Add(Txt("状态", "control-label"));
            AddHonorFilterBtn(stateTabs, "state-all", "全部状态", "honor-state-all", () =>
            {
                honorUnlockedFilter = null;
                lastHonorsRevision = -1;
                RefreshAchievements();
            });
            AddHonorFilterBtn(stateTabs, "state-unlocked", "已解锁", "honor-state-unlocked", () =>
            {
                honorUnlockedFilter = true;
                lastHonorsRevision = -1;
                RefreshAchievements();
            });
            AddHonorFilterBtn(stateTabs, "state-locked", "未解锁", "honor-state-locked", () =>
            {
                honorUnlockedFilter = false;
                lastHonorsRevision = -1;
                RefreshAchievements();
            });
            filterWrap.Add(stateTabs);
            page.Add(filterWrap);

            // Medal cards remain mounted while filters and progress update.
            honorsGridHost = Box("honors-grid");
            honorsGridHost.name = "honors-grid";
            honorCards.Clear();
            foreach (AchievementDefinition def in AchievementTracker.Catalog)
            {
                HonorCardRefs cardRef = CreateHonorCard(def);
                honorCards[def.Id] = cardRef;
                honorsGridHost.Add(cardRef.Card);
            }
            page.Add(honorsGridHost);

            honorsEmptyLabel = Txt("当前筛选条件下暂无匹配的成就。", "floor-muted honors-empty");
            honorsEmptyLabel.style.display = DisplayStyle.None;
            page.Add(honorsEmptyLabel);

            // 4. Debug Reset Section with Two-Step Confirmation
            honorsResetHost = Box("honors-reset-section");
            page.Add(honorsResetHost);
            RebuildHonorsResetControls();

            lastHonorsRevision = -1;
            RefreshAchievements();
        }

        internal void ToggleHonorTierFilter(AchievementTier tier)
        {
            honorTierFilter = honorTierFilter == tier ? (AchievementTier?)null : tier;
            lastHonorsRevision = -1;
            RefreshAchievements();
        }

        private void AddHonorFilterBtn(VisualElement parent, string key, string label, string elementName, Action onClick)
        {
            var btn = Btn(label, onClick, "floor-tab", elementName);
            honorFilterButtons[key] = btn;
            parent.Add(btn);
        }

        private HonorCardRefs CreateHonorCard(AchievementDefinition def)
        {
            var card = Box("honor-card honor-tier-" + def.Tier.ToString().ToLowerInvariant());
            card.name = "honor-card-" + def.Id;

            var medal = new AchievementMedalGraphic(def.Tier, def.Emblem, false);
            card.Add(medal);

            var body = Box("honor-card-body");
            var topLine = Box("honor-card-header");
            topLine.Add(Txt(def.Title, "honor-card-title"));
            var badges = Box("honor-card-badges");
            badges.Add(Txt($"✦ +{HonorJincanRewards.AmountFor(def.Tier)} 金灿", "honor-reward-badge"));
            badges.Add(Txt(AchievementTracker.TierName(def.Tier), "honor-tier-badge"));
            topLine.Add(badges);
            body.Add(topLine);

            body.Add(Txt(AchievementTracker.CategoryName(def.Category) + " · " + def.Description, "honor-card-desc"));

            var progTrack = Box("honor-card-track");
            var progFill = Box("honor-card-fill");
            progTrack.Add(progFill);
            body.Add(progTrack);

            var metaRow = Box("honor-card-meta");
            var progTxt = Txt(string.Empty, "honor-card-progress");
            var timeTxt = Txt(string.Empty, "honor-card-time");
            metaRow.Add(progTxt);
            metaRow.Add(timeTxt);
            body.Add(metaRow);

            card.Add(body);
            return new HonorCardRefs
            {
                Card = card,
                Medal = medal,
                ProgressFill = progFill,
                ProgressText = progTxt,
                TimeText = timeTxt
            };
        }

        private void RebuildHonorsResetControls()
        {
            if (honorsResetHost == null)
                return;
            honorsResetHost.Clear();

            if (!confirmResetHonors)
            {
                var bar = Box("honors-reset-bar");
                bar.Add(Txt("调试工具：如需从零重新体验解锁提示与进度累加，可一次性重置单机与全部联机档案的成就进度。", "floor-muted"));
                bar.Add(Btn("重置成就进度（调试用）", () =>
                {
                    confirmResetHonors = true;
                    RebuildHonorsResetControls();
                }, "button-secondary", "btn-reset-achievements"));
                honorsResetHost.Add(bar);
                return;
            }

            AchievementTracker lanTracker = partyHonors?.Invoke();
            int lanUnlocked = lanTracker == null
                ? 0
                : AchievementTracker.Catalog.Count(d => d.Category == AchievementCategory.LanParty && lanTracker.IsUnlocked(d.Id));
            var confirm = Box("records-confirm");
            confirm.name = "honors-reset-confirm-box";
            confirm.Add(Txt($"确认同时重置单机（已解锁 {controller.Achievements.UnlockedCount} 枚）与全部联机档案（当前档案 {lanUnlocked} 枚）的成就进度？", "records-confirm-title"));
            confirm.Add(Txt("确认后将立即清空单机 achievements.json 及全部联机档案（档案 1–8）的联机雅局勋章与累计进度；当前局 QM 币余额、名片与战绩不受影响。", "records-confirm-copy"));
            var actions = Box("record-tools");
            actions.Add(Btn("取消", () =>
            {
                confirmResetHonors = false;
                RebuildHonorsResetControls();
            }, "button-secondary", "cancel-reset-achievements"));
            actions.Add(Btn("确认全量重置成就", () =>
            {
                confirmResetHonors = false;
                controller.ResetAchievements();
                lastHonorsRevision = -1;
                lastPartyHonorsRevision = -1;
                RebuildHonorsResetControls();
                RefreshAchievements();
            }, "button-danger", "confirm-reset-achievements"));
            confirm.Add(actions);
            honorsResetHost.Add(confirm);
        }

        private void RefreshAchievements()
        {
            if (honorsGridHost == null)
                return;

            AchievementTracker tracker = controller.Achievements;
            AchievementTracker lanTracker = partyHonors?.Invoke() ?? tracker;
            foreach (var kv in honorFilterButtons)
            {
                bool active = kv.Key switch
                {
                    "cat-all" => !honorCategoryFilter.HasValue,
                    "cat-0" => honorCategoryFilter == AchievementCategory.CardMastery,
                    "cat-1" => honorCategoryFilter == AchievementCategory.ChipLegend,
                    "cat-2" => honorCategoryFilter == AchievementCategory.MacauConnoisseur,
                    "cat-3" => honorCategoryFilter == AchievementCategory.ClubChronicles,
                    "cat-4" => honorCategoryFilter == AchievementCategory.LanParty,
                    "state-all" => !honorUnlockedFilter.HasValue,
                    "state-unlocked" => honorUnlockedFilter == true,
                    "state-locked" => honorUnlockedFilter == false,
                    _ => false
                };
                kv.Value.EnableInClassList("choice-selected", active);
            }

            foreach (var kv in honorTierButtons)
                kv.Value.EnableInClassList("honors-tier-selected", honorTierFilter == kv.Key);

            if (lastHonorsRevision == tracker.Revision && lastPartyHonorTracker == lanTracker &&
                lastPartyHonorsRevision == lanTracker.Revision)
                return;
            lastHonorsRevision = tracker.Revision;
            lastPartyHonorTracker = lanTracker;
            lastPartyHonorsRevision = lanTracker.Revision;

            int unlockedTotal = AchievementTracker.Catalog.Count(IsUnlocked);
            int allTotal = tracker.TotalCount;
            float masterRatio = allTotal > 0 ? (float)unlockedTotal / allTotal : 0f;
            if (honorsOverallTitle != null)
                honorsOverallTitle.text = $"总荣誉进度 · {unlockedTotal} / {allTotal} 枚勋章（{Mathf.RoundToInt(masterRatio * 100f)}%）";
            if (honorsOverallFill != null)
                honorsOverallFill.style.width = Length.Percent(masterRatio * 100f);

            foreach (var kv in honorTierCounts)
                kv.Value.text = $"{AchievementTracker.Catalog.Count(def => def.Tier == kv.Key && IsUnlocked(def))} / {tracker.TotalInTier(kv.Key)} 枚";

            int visibleCount = 0;
            foreach (AchievementDefinition def in AchievementTracker.Catalog)
            {
                if (!honorCards.TryGetValue(def.Id, out HonorCardRefs ui))
                    continue;

                AchievementStatus st = TrackerFor(def).GetStatus(def.Id);
                bool matchesCat = !honorCategoryFilter.HasValue || def.Category == honorCategoryFilter.Value;
                bool matchesTier = !honorTierFilter.HasValue || def.Tier == honorTierFilter.Value;
                bool matchesState = !honorUnlockedFilter.HasValue || st.Unlocked == honorUnlockedFilter.Value;
                bool show = matchesCat && matchesTier && matchesState;
                ui.Card.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (!show)
                    continue;

                visibleCount++;
                ui.Card.EnableInClassList("honor-card-unlocked", st.Unlocked);
                ui.Card.EnableInClassList("honor-card-locked", !st.Unlocked);
                ui.Medal.SetState(def.Tier, def.Emblem, st.Unlocked);
                ui.ProgressFill.style.width = Length.Percent((float)(st.Ratio * 100.0));
                ui.ProgressText.text = $"进度 {st.ClampedProgress.ToString("#,0", CultureInfo.InvariantCulture)} / {def.Target.ToString("#,0", CultureInfo.InvariantCulture)} {def.Unit}";
                ui.TimeText.text = st.Unlocked ? $"达成于 {st.FormattedUnlockedLocalTime}" : "暗金浮雕 · 待解锁";
            }

            AchievementTracker TrackerFor(AchievementDefinition def) => def.Category == AchievementCategory.LanParty ? lanTracker : tracker;
            bool IsUnlocked(AchievementDefinition def) => TrackerFor(def).IsUnlocked(def.Id);

            if (honorsEmptyLabel != null)
                honorsEmptyLabel.style.display = visibleCount == 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
