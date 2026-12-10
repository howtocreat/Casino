using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    /// <summary>
    /// Vector-drawn playing card using UI Toolkit MeshGenerationContext (Painter2D):
    /// Shared across all single-player card games and LAN Texas Hold'em.
    /// Supports per-instance skin overrides for Shop thumbnails & Collection previews.
    /// </summary>
    public sealed class VectorPlayingCard : VisualElement
    {
        private static readonly Color32 IvoryPaper = new Color32(246, 234, 210, 255);
        private static readonly Color32 TournamentPaper = new Color32(250, 246, 236, 255);
        private static readonly Color32 ObsidianPaper = new Color32(22, 24, 31, 255);
        private static readonly Color32 ObsidianInner = new Color32(31, 34, 44, 255);
        private static readonly Color32 GoldOuter = new Color32(198, 160, 94, 235);
        private static readonly Color32 GoldInner = new Color32(174, 136, 74, 165);
        private static readonly Color32 GoldBright = new Color32(244, 206, 122, 255);
        private static readonly Color32 SuitRed = new Color32(162, 42, 49, 255);
        private static readonly Color32 SuitRuby = new Color32(236, 88, 96, 255);
        private static readonly Color32 SuitBlue = new Color32(28, 92, 168, 255);
        private static readonly Color32 SuitGreen = new Color32(24, 122, 68, 255);
        private static readonly Color32 SuitDark = new Color32(25, 39, 34, 255);

        private static readonly Color32 BackCrimson = new Color32(106, 42, 47, 255);
        private static readonly Color32 BackCrimsonDeep = new Color32(78, 28, 33, 255);
        private static readonly Color32 BackGold = new Color32(214, 177, 112, 210);
        private static readonly Color32 BackLattice = new Color32(196, 157, 94, 92);

        private static string activeBackSkin = "card-back-crimson";
        private static string activeFaceSkin = "faces-ivory";
        private static event Action PaletteChanged;

        public static string ActiveBackSkin => activeBackSkin;
        public static string ActiveFaceSkin => activeFaceSkin;

        public static void SetSkins(string backSkinId, string faceSkinId)
        {
            string normBack = NormalizeBackSkin(backSkinId);
            string normFace = NormalizeFaceSkin(faceSkinId);
            if (activeBackSkin == normBack && activeFaceSkin == normFace)
                return;
            activeBackSkin = normBack;
            activeFaceSkin = normFace;
            PaletteChanged?.Invoke();
        }

        public static string NormalizeBackSkin(string id) => CosmeticCatalog.NormalizeId(CosmeticCategory.CardBack, id);

        public static string NormalizeFaceSkin(string id) => CosmeticCatalog.NormalizeId(CosmeticCategory.CardFace, id);

        private static readonly Lazy<Font> SerifRanks = new Lazy<Font>(() =>
            Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman", "Liberation Serif" }, 18));

        private readonly Label topRank;
        private readonly Label bottomRank;
        private readonly Label backMonogram;
        private bool isEmptySlot;
        private bool isBack = true;
        private string renderedBackSkin;
        private string renderedFaceSkin;
        private string overrideBackSkin;
        private string overrideFaceSkin;
        private bool flipHighlight;
        private Card card;

        private string EffectiveBackSkin => string.IsNullOrEmpty(overrideBackSkin) ? activeBackSkin : overrideBackSkin;
        private string EffectiveFaceSkin => string.IsNullOrEmpty(overrideFaceSkin) ? activeFaceSkin : overrideFaceSkin;
        private bool EffectiveFourColor => EffectiveFaceSkin is "faces-four-color" or "faces-midnight-royal";
        private bool EffectiveBlackGold => EffectiveFaceSkin == "faces-black-gold";
        private bool GildedFace => EffectiveFaceSkin == "faces-gilded-serif";
        private bool MidnightFace => EffectiveFaceSkin == "faces-midnight-royal";

        public VectorPlayingCard(string overrideBackId = null, string overrideFaceId = null)
        {
            overrideBackSkin = string.IsNullOrEmpty(overrideBackId) ? null : NormalizeBackSkin(overrideBackId);
            overrideFaceSkin = string.IsNullOrEmpty(overrideFaceId) ? null : NormalizeFaceSkin(overrideFaceId);

            AddToClassList("playing-card");
            pickingMode = PickingMode.Ignore;

            topRank = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
            topRank.AddToClassList("vector-card-corner");
            topRank.AddToClassList("vector-card-corner-top");

            bottomRank = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
            bottomRank.AddToClassList("vector-card-corner");
            bottomRank.AddToClassList("vector-card-corner-bottom");

            backMonogram = new Label("M") { pickingMode = PickingMode.Ignore, enableRichText = false };
            backMonogram.AddToClassList("vector-card-monogram");

            Add(topRank);
            Add(bottomRank);
            Add(backMonogram);

            generateVisualContent += OnGenerateVisualContent;
            RegisterCallback<GeometryChangedEvent>(_ => RefreshBottomRank());
            RegisterCallback<AttachToPanelEvent>(_ => { PaletteChanged += OnPaletteChanged; RefreshPalette(); });
            RegisterCallback<DetachFromPanelEvent>(_ => PaletteChanged -= OnPaletteChanged);
            SetBack();
        }

        public void SetSkinOverride(string backId, string faceId)
        {
            overrideBackSkin = string.IsNullOrEmpty(backId) ? null : NormalizeBackSkin(backId);
            overrideFaceSkin = string.IsNullOrEmpty(faceId) ? null : NormalizeFaceSkin(faceId);
            RefreshPalette();
        }

        public void SetFlipHighlight(bool active)
        {
            if (flipHighlight == active)
                return;
            flipHighlight = active;
            EnableInClassList("party-card-flipping", active);
            MarkDirtyRepaint();
        }

        private void OnPaletteChanged() => RefreshPalette();

        internal void RefreshPalette()
        {
            if (isEmptySlot)
                return;
            renderedBackSkin = EffectiveBackSkin;
            renderedFaceSkin = EffectiveFaceSkin;
            ApplySuitClasses();
            if (isBack)
                RefreshBackMonogram();
            MarkDirtyRepaint();
        }

        private void RefreshBackMonogram()
        {
            string skin = EffectiveBackSkin;
            bool showM = isBack && !isEmptySlot && (skin == "card-back-crimson" || skin == "card-back-lisboa");
            backMonogram.style.display = showM ? DisplayStyle.Flex : DisplayStyle.None;
            backMonogram.EnableInClassList("vector-card-monogram-lisboa", skin == "card-back-lisboa");
        }

        private void ApplySuitClasses()
        {
            bool front = !isEmptySlot && !isBack;
            bool blackGold = front && EffectiveBlackGold;
            bool useFour = front && EffectiveFourColor;
            bool isRed = front && (card.Suit == Suit.Hearts || (!useFour && card.Suit == Suit.Diamonds));
            bool isBlue = front && useFour && card.Suit == Suit.Diamonds;
            bool isGreen = front && useFour && card.Suit == Suit.Clubs;

            EnableInClassList("card-face-black-gold", blackGold);
            EnableInClassList("card-red", isRed);
            EnableInClassList("card-blue", isBlue);
            EnableInClassList("card-green", isGreen);

            StyleColor rankColor = front && (GildedFace || MidnightFace)
                ? new StyleColor(SuitColorFor(card.Suit)) : new StyleColor(StyleKeyword.Null);
            StyleFont rankFont = front && GildedFace && SerifRanks.Value != null
                ? new StyleFont(SerifRanks.Value) : new StyleFont(StyleKeyword.Null);
            topRank.style.color = bottomRank.style.color = rankColor;
            topRank.style.unityFont = bottomRank.style.unityFont = rankFont;
        }

        private Color32 SuitColorFor(Suit suit)
        {
            if (MidnightFace)
                return suit switch
                {
                    Suit.Hearts => new Color32(255, 112, 128, 255),
                    Suit.Diamonds => new Color32(156, 224, 255, 255),
                    Suit.Clubs => new Color32(104, 234, 173, 255),
                    _ => new Color32(255, 222, 151, 255)
                };
            if (GildedFace)
                return suit is Suit.Hearts or Suit.Diamonds ? new Color32(156, 20, 48, 255) : new Color32(24, 21, 24, 255);
            if (EffectiveBlackGold)
            {
                return suit switch
                {
                    Suit.Hearts or Suit.Diamonds => SuitRuby,
                    _ => GoldBright
                };
            }

            bool useFour = EffectiveFourColor;
            return suit switch
            {
                Suit.Hearts => SuitRed,
                Suit.Diamonds => useFour ? SuitBlue : SuitRed,
                Suit.Clubs => useFour ? SuitGreen : SuitDark,
                _ => SuitDark
            };
        }

        public void SetEmptySlot()
        {
            if (isEmptySlot)
                return;
            isEmptySlot = true;
            EnableInClassList("poker-empty-card", true);
            EnableInClassList("card-front", false);
            EnableInClassList("card-back", false);
            ApplySuitClasses();
            topRank.style.display = DisplayStyle.None;
            bottomRank.style.display = DisplayStyle.None;
            backMonogram.style.display = DisplayStyle.None;
            MarkDirtyRepaint();
        }

        public void SetBack()
        {
            string backSkin = EffectiveBackSkin;
            if (!isEmptySlot && isBack && ClassListContains("card-back") && renderedBackSkin == backSkin)
                return;
            isEmptySlot = false;
            isBack = true;
            renderedBackSkin = backSkin;
            EnableInClassList("poker-empty-card", false);
            EnableInClassList("card-back", true);
            EnableInClassList("card-front", false);
            ApplySuitClasses();
            topRank.style.display = DisplayStyle.None;
            bottomRank.style.display = DisplayStyle.None;
            RefreshBackMonogram();
            MarkDirtyRepaint();
        }

        public void SetFace(Card next)
        {
            string faceSkin = EffectiveFaceSkin;
            if (!isEmptySlot && !isBack && card.Rank == next.Rank && card.Suit == next.Suit &&
                renderedFaceSkin == faceSkin && ClassListContains("card-front"))
                return;
            isEmptySlot = false;
            isBack = false;
            renderedFaceSkin = faceSkin;
            card = next;
            EnableInClassList("poker-empty-card", false);
            EnableInClassList("card-back", false);
            EnableInClassList("card-front", true);
            ApplySuitClasses();
            topRank.text = next.RankText;
            bottomRank.text = next.RankText;
            topRank.style.display = DisplayStyle.Flex;
            RefreshBottomRank();
            backMonogram.style.display = DisplayStyle.None;
            MarkDirtyRepaint();
        }

        private void OnGenerateVisualContent(MeshGenerationContext mgc)
        {
            Rect rect = contentRect;
            if (rect.width < 12f || rect.height < 16f || isEmptySlot)
                return;

            Painter2D p = mgc.painter2D;
            float w = rect.width;
            float h = rect.height;
            bool compact = w < 44f;
            if (isBack)
                DrawCardBack(p, w, h, compact, EffectiveBackSkin);
            else
                DrawCardFront(p, w, h, compact);

            if (flipHighlight)
            {
                p.strokeColor = new Color32(255, 224, 138, 250);
                p.lineWidth = compact ? 1.8f : 2.4f;
                DrawRoundedRect(p, 1.0f, 1.0f, w - 2.0f, h - 2.0f, compact ? 3.5f : 5.0f);
                p.Stroke();
            }
        }

        private void RefreshBottomRank()
        {
            DisplayStyle display = !isBack && !isEmptySlot && contentRect.width >= 44f ? DisplayStyle.Flex : DisplayStyle.None;
            if (bottomRank.style.display != display)
                bottomRank.style.display = display;
        }

        private static void DrawCardBack(Painter2D p, float w, float h, bool compact, string skinId)
        {
            if (PavilionCosmeticArt.PaintBack(p, new Rect(0, 0, w, h), skinId))
                return;
            switch (skinId)
            {
                case "card-back-lotus":
                    DrawCardBackLotus(p, w, h, compact);
                    return;
                case "card-back-lisboa":
                    DrawCardBackLisboa(p, w, h, compact);
                    return;
                case "card-back-porcelain":
                    DrawCardBackPorcelain(p, w, h, compact);
                    return;
                default:
                    DrawCardBackCrimson(p, w, h, compact);
                    return;
            }
        }

        private static void DrawCardBackCrimson(Painter2D p, float w, float h, bool compact)
        {
            p.fillColor = BackCrimson;
            DrawRoundedRect(p, 0.5f, 0.5f, w - 1f, h - 1f, 4.5f);
            p.Fill();

            float inset1 = compact ? 2.5f : 3.6f;
            float inset2 = compact ? 4.2f : 5.8f;

            p.fillColor = BackCrimsonDeep;
            DrawRoundedRect(p, inset2, inset2, w - inset2 * 2f, h - inset2 * 2f, 2f);
            p.Fill();

            float left = inset2 + 1.5f;
            float right = w - inset2 - 1.5f;
            float top = inset2 + 1.5f;
            float bottom = h - inset2 - 1.5f;
            float step = compact ? 6.5f : 8.5f;

            p.strokeColor = BackLattice;
            p.lineWidth = 0.85f;
            p.BeginPath();
            for (float d = -(bottom - top); d < (right - left) + (bottom - top); d += step)
            {
                ClipDiagonal(p, left, top, right, bottom, d, 1f);
                ClipDiagonal(p, left, top, right, bottom, d, -1f);
            }
            p.Stroke();

            p.strokeColor = BackGold;
            p.lineWidth = 1.1f;
            DrawRoundedRect(p, inset1, inset1, w - inset1 * 2f, h - inset1 * 2f, 3f);
            p.Stroke();

            p.lineWidth = 0.75f;
            DrawRoundedRect(p, inset2, inset2, w - inset2 * 2f, h - inset2 * 2f, 2f);
            p.Stroke();

            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float rx = Mathf.Min(w * 0.28f, compact ? 9f : 13f);
            float ry = Mathf.Min(h * 0.22f, compact ? 10f : 15f);

            p.fillColor = BackCrimson;
            p.strokeColor = BackGold;
            p.lineWidth = 1.0f;
            p.BeginPath();
            p.MoveTo(new Vector2(cx, cy - ry));
            p.LineTo(new Vector2(cx + rx, cy));
            p.LineTo(new Vector2(cx, cy + ry));
            p.LineTo(new Vector2(cx - rx, cy));
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }

        private static void DrawCardBackLotus(Painter2D p, float w, float h, bool compact)
        {
            var jadeOuter = new Color32(20, 78, 60, 255);
            var jadeDeep = new Color32(13, 52, 42, 255);
            var jadeMint = new Color32(138, 212, 178, 215);
            var jadeGold = new Color32(226, 194, 126, 225);

            p.fillColor = jadeOuter;
            DrawRoundedRect(p, 0.5f, 0.5f, w - 1f, h - 1f, 4.5f);
            p.Fill();

            float inset1 = compact ? 2.4f : 3.6f;
            float inset2 = compact ? 4.0f : 5.8f;

            p.fillColor = jadeDeep;
            DrawRoundedRect(p, inset2, inset2, w - inset2 * 2f, h - inset2 * 2f, 2.2f);
            p.Fill();

            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float r = Mathf.Min(w, h) * 0.30f;

            // Subtle jade pond ripple circles
            p.strokeColor = new Color32(124, 196, 164, 72);
            p.lineWidth = 0.85f;
            for (int ring = 1; ring <= 2; ring++)
            {
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), r * (0.85f + ring * 0.35f), 0f, 360f);
                p.Stroke();
            }

            // Double celadon-gold frame
            p.strokeColor = jadeGold;
            p.lineWidth = 1.1f;
            DrawRoundedRect(p, inset1, inset1, w - inset1 * 2f, h - inset1 * 2f, 3f);
            p.Stroke();

            p.strokeColor = jadeMint;
            p.lineWidth = 0.75f;
            DrawRoundedRect(p, inset2, inset2, w - inset2 * 2f, h - inset2 * 2f, 2f);
            p.Stroke();

            // Multi-petal Imperial Jade Lotus Emblem (翡翠莲印)
            // Side petals
            for (int side = -1; side <= 1; side += 2)
            {
                p.fillColor = new Color32(84, 172, 138, 225);
                p.strokeColor = jadeGold;
                p.lineWidth = 0.85f;
                p.BeginPath();
                p.MoveTo(new Vector2(cx, cy + r * 0.65f));
                p.BezierCurveTo(
                    new Vector2(cx + side * r * 1.15f, cy + r * 0.35f),
                    new Vector2(cx + side * r * 1.05f, cy - r * 0.45f),
                    new Vector2(cx + side * r * 0.30f, cy - r * 0.62f));
                p.BezierCurveTo(
                    new Vector2(cx + side * r * 0.45f, cy + r * 0.05f),
                    new Vector2(cx + side * r * 0.35f, cy + r * 0.45f),
                    new Vector2(cx, cy + r * 0.65f));
                p.ClosePath();
                p.Fill();
                p.Stroke();
            }

            // Center upright lotus petal
            p.fillColor = jadeMint;
            p.strokeColor = jadeGold;
            p.lineWidth = 0.95f;
            p.BeginPath();
            p.MoveTo(new Vector2(cx, cy - r * 0.96f));
            p.BezierCurveTo(
                new Vector2(cx + r * 0.56f, cy - r * 0.25f),
                new Vector2(cx + r * 0.48f, cy + r * 0.45f),
                new Vector2(cx, cy + r * 0.68f));
            p.BezierCurveTo(
                new Vector2(cx - r * 0.48f, cy + r * 0.45f),
                new Vector2(cx - r * 0.56f, cy - r * 0.25f),
                new Vector2(cx, cy - r * 0.96f));
            p.ClosePath();
            p.Fill();
            p.Stroke();

            // Lotus base gold crescent & center jewel
            p.fillColor = jadeGold;
            p.BeginPath();
            p.Arc(new Vector2(cx, cy + r * 0.12f), Mathf.Max(1.8f, r * 0.16f), 0f, 360f);
            p.Fill();
        }

        private static void DrawCardBackLisboa(Painter2D p, float w, float h, bool compact)
        {
            var lacquer = new Color32(42, 24, 18, 255);
            var lacquerDeep = new Color32(25, 14, 11, 255);
            var goldFoil = new Color32(246, 206, 116, 240);
            var goldSoft = new Color32(206, 158, 72, 130);

            p.fillColor = lacquer;
            DrawRoundedRect(p, 0.5f, 0.5f, w - 1f, h - 1f, 4.5f);
            p.Fill();

            float inset1 = compact ? 2.4f : 3.5f;
            float inset2 = compact ? 4.2f : 5.8f;

            p.fillColor = lacquerDeep;
            DrawRoundedRect(p, inset2, inset2, w - inset2 * 2f, h - inset2 * 2f, 2f);
            p.Fill();

            float cx = w * 0.5f;
            float cy = h * 0.5f;

            // Art-Deco sunburst rays radiating from Lisboa dome
            p.strokeColor = goldSoft;
            p.lineWidth = 0.75f;
            int rays = compact ? 8 : 12;
            float rayRx = w * 0.5f - inset2 - 1.5f;
            float rayRy = h * 0.5f - inset2 - 1.5f;
            for (int i = 0; i < rays; i++)
            {
                float a = i * Mathf.PI * 2f / rays;
                p.BeginPath();
                p.MoveTo(new Vector2(cx, cy));
                p.LineTo(new Vector2(cx + Mathf.Cos(a) * rayRx, cy + Mathf.Sin(a) * rayRy));
                p.Stroke();
            }

            // Geometric Grand Palace dome arches (top & bottom symmetry)
            p.strokeColor = goldFoil;
            p.lineWidth = 0.9f;
            float archW = w * 0.34f;
            float archH = h * 0.28f;
            p.BeginPath();
            p.MoveTo(new Vector2(cx - archW, cy));
            p.BezierCurveTo(new Vector2(cx - archW, cy - archH), new Vector2(cx + archW, cy - archH), new Vector2(cx + archW, cy));
            p.BezierCurveTo(new Vector2(cx + archW, cy + archH), new Vector2(cx - archW, cy + archH), new Vector2(cx - archW, cy));
            p.ClosePath();
            p.Stroke();

            // Double gilded Art-Deco frame
            p.strokeColor = goldFoil;
            p.lineWidth = 1.25f;
            DrawRoundedRect(p, inset1, inset1, w - inset1 * 2f, h - inset1 * 2f, 3f);
            p.Stroke();

            p.lineWidth = 0.75f;
            DrawRoundedRect(p, inset2, inset2, w - inset2 * 2f, h - inset2 * 2f, 2f);
            p.Stroke();

            // Central gilded octagonal crest behind 'M'
            float cr = Mathf.Min(w, h) * (compact ? 0.25f : 0.26f);
            p.fillColor = lacquer;
            p.strokeColor = goldFoil;
            p.lineWidth = 1.15f;
            p.BeginPath();
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                var pt = new Vector2(cx + Mathf.Cos(a) * cr, cy + Mathf.Sin(a) * cr);
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }

        private static void DrawCardBackPorcelain(Painter2D p, float w, float h, bool compact)
        {
            var glaze = new Color32(236, 242, 248, 255);
            var cobalt = new Color32(28, 76, 146, 255);
            var cobaltMid = new Color32(54, 108, 178, 210);
            var cobaltSoft = new Color32(94, 146, 206, 125);

            p.fillColor = glaze;
            DrawRoundedRect(p, 0.5f, 0.5f, w - 1f, h - 1f, 4.5f);
            p.Fill();

            float inset1 = compact ? 2.4f : 3.5f;
            float inset2 = compact ? 4.2f : 5.8f;

            // Cobalt porcelain outer & inner frames
            p.strokeColor = cobalt;
            p.lineWidth = 1.35f;
            DrawRoundedRect(p, inset1, inset1, w - inset1 * 2f, h - inset1 * 2f, 3f);
            p.Stroke();

            p.strokeColor = cobaltMid;
            p.lineWidth = 0.8f;
            DrawRoundedRect(p, inset2, inset2, w - inset2 * 2f, h - inset2 * 2f, 2f);
            p.Stroke();

            // Maritime Silk Road sea waves at top & bottom (海水江崖纹)
            float left = inset2 + 1.5f;
            float right = w - inset2 - 1.5f;
            float waveSpan = (right - left) / 3f;
            p.strokeColor = cobaltSoft;
            p.lineWidth = 0.9f;
            for (int row = 0; row < 2; row++)
            {
                float yTop = inset2 + 5f + row * 4.5f;
                float yBot = h - inset2 - 5f - row * 4.5f;
                for (int s = 0; s < 3; s++)
                {
                    float sx = left + (s + 0.5f) * waveSpan;
                    p.BeginPath();
                    p.Arc(new Vector2(sx, yTop), waveSpan * 0.48f, 180f, 360f);
                    p.Stroke();
                    p.BeginPath();
                    p.Arc(new Vector2(sx, yBot), waveSpan * 0.48f, 0f, 180f);
                    p.Stroke();
                }
            }

            // Central cobalt blue-and-white medallion & peony scroll
            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float r = Mathf.Min(w, h) * 0.27f;

            p.fillColor = cobalt;
            p.BeginPath();
            p.Arc(new Vector2(cx, cy), r, 0f, 360f);
            p.Fill();

            p.strokeColor = glaze;
            p.lineWidth = 1.0f;
            p.BeginPath();
            p.Arc(new Vector2(cx, cy), r * 0.72f, 0f, 360f);
            p.Stroke();

            // 4 porcelain petals inside medallion
            p.fillColor = glaze;
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                p.BeginPath();
                p.Arc(new Vector2(cx + Mathf.Cos(a) * r * 0.34f, cy + Mathf.Sin(a) * r * 0.34f), r * 0.22f, 0f, 360f);
                p.Fill();
            }

            p.fillColor = cobalt;
            p.BeginPath();
            p.Arc(new Vector2(cx, cy), r * 0.18f, 0f, 360f);
            p.Fill();
        }

        private void DrawCardFront(Painter2D p, float w, float h, bool compact)
        {
            bool blackGold = EffectiveBlackGold || MidnightFace;
            bool fourColorFace = EffectiveFourColor;
            bool pavilionFace = GildedFace || MidnightFace;
            float unit = Mathf.Min(w, h);
            Color32 rim = GildedFace ? new Color32(178, 120, 41, 255) : blackGold ? GoldBright : GoldOuter;

            p.fillColor = MidnightFace ? new Color32(13, 26, 52, 255) : GildedFace ? new Color32(255, 239, 207, 255) :
                blackGold ? ObsidianPaper : fourColorFace ? TournamentPaper : IvoryPaper;
            DrawRoundedRect(p, 0.5f, 0.5f, w - 1f, h - 1f, 4.5f);
            p.Fill();

            float outerPad = pavilionFace ? unit * .065f : compact ? 2.2f : 3.2f;
            float innerPad = pavilionFace ? unit * .108f : compact ? 3.8f : 5.2f;

            if (blackGold)
            {
                p.fillColor = MidnightFace ? new Color32(20, 41, 76, 255) : ObsidianInner;
                DrawRoundedRect(p, innerPad, innerPad, w - innerPad * 2f, h - innerPad * 2f, 2.2f);
                p.Fill();
            }

            p.strokeColor = rim;
            p.lineWidth = pavilionFace ? unit * .022f : blackGold ? 1.25f : 1.0f;
            DrawRoundedRect(p, outerPad, outerPad, w - outerPad * 2f, h - outerPad * 2f, 3f);
            p.Stroke();

            p.strokeColor = blackGold ? new Color32(218, 174, 92, 165) : GoldInner;
            p.lineWidth = pavilionFace ? unit * .012f : .75f;
            DrawRoundedRect(p, innerPad, innerPad, w - innerPad * 2f, h - innerPad * 2f, 2f);
            p.Stroke();

            // Four-color tournament subtle suit corner band for instant glanceability
            Color32 suitColor = SuitColorFor(card.Suit);
            if (fourColorFace && !compact)
            {
                Color tint = suitColor;
                tint.a = 0.10f;
                p.fillColor = tint;
                DrawRoundedRect(p, innerPad + 1f, innerPad + 1f, w - (innerPad + 1f) * 2f, 15f, 1.5f);
                p.Fill();
            }

            float cx = w * 0.5f;
            float cy = h * 0.54f;

            if (!compact)
            {
                DrawSuit(p, card.Suit, innerPad + 6.2f, innerPad + 18.5f, 3.8f, suitColor);
                DrawSuit(p, card.Suit, w - innerPad - 6.2f, h - innerPad - 18.5f, 3.8f, suitColor);
            }

            if (card.Rank >= 11 && !compact)
            {
                DrawCourtEmblem(p, card.Rank, card.Suit, cx, w * 0.5f < 30f ? h * 0.52f : h * 0.50f, w, h, suitColor, blackGold);
            }
            else if (card.Rank == 1 && !compact)
            {
                p.strokeColor = rim;
                p.lineWidth = 1.0f;
                p.BeginPath();
                p.Arc(new Vector2(cx, h * 0.52f), Mathf.Min(w, h) * 0.25f, 0f, 360f);
                p.Stroke();
                DrawSuit(p, card.Suit, cx, h * 0.52f, Mathf.Min(w, h) * 0.19f, suitColor);
            }
            else
            {
                float suitRadius = compact ? Mathf.Min(w, h) * 0.21f : Mathf.Min(w, h) * 0.20f;
                DrawSuit(p, card.Suit, cx, compact ? h * 0.62f : cy, suitRadius, suitColor);
            }
        }

        private static void DrawCourtEmblem(Painter2D p, int rank, Suit suit, float cx, float cy, float w, float h, Color32 suitColor, bool blackGold)
        {
            float boxW = w * 0.50f;
            float boxH = h * 0.48f;

            p.fillColor = blackGold ? new Color32(38, 36, 44, 230) : new Color32(236, 220, 188, 180);
            p.strokeColor = blackGold ? GoldBright : GoldOuter;
            p.lineWidth = 1.0f;
            DrawRoundedRect(p, cx - boxW * 0.5f, cy - boxH * 0.5f, boxW, boxH, 2.5f);
            p.Fill();
            p.Stroke();

            Color32 brass = blackGold ? GoldBright : new Color32(182, 138, 66, 255);
            float crownY = cy - boxH * 0.14f;
            float r = Mathf.Min(boxW, boxH) * 0.34f;

            if (rank == 13)
            {
                p.fillColor = brass;
                p.strokeColor = suitColor;
                p.lineWidth = 0.9f;
                p.BeginPath();
                p.MoveTo(new Vector2(cx - r, crownY + r * 0.45f));
                p.LineTo(new Vector2(cx - r * 1.05f, crownY - r * 0.45f));
                p.LineTo(new Vector2(cx - r * 0.45f, crownY + r * 0.05f));
                p.LineTo(new Vector2(cx, crownY - r * 0.72f));
                p.LineTo(new Vector2(cx + r * 0.45f, crownY + r * 0.05f));
                p.LineTo(new Vector2(cx + r * 1.05f, crownY - r * 0.45f));
                p.LineTo(new Vector2(cx + r, crownY + r * 0.45f));
                p.ClosePath();
                p.Fill();
                p.Stroke();
            }
            else if (rank == 12)
            {
                p.fillColor = brass;
                p.strokeColor = suitColor;
                p.lineWidth = 0.9f;
                p.BeginPath();
                p.MoveTo(new Vector2(cx - r, crownY + r * 0.42f));
                p.BezierCurveTo(
                    new Vector2(cx - r * 0.9f, crownY - r * 0.55f),
                    new Vector2(cx - r * 0.25f, crownY - r * 0.20f),
                    new Vector2(cx, crownY - r * 0.75f));
                p.BezierCurveTo(
                    new Vector2(cx + r * 0.25f, crownY - r * 0.20f),
                    new Vector2(cx + r * 0.9f, crownY - r * 0.55f),
                    new Vector2(cx + r, crownY + r * 0.42f));
                p.ClosePath();
                p.Fill();
                p.Stroke();
            }
            else
            {
                p.fillColor = brass;
                p.strokeColor = suitColor;
                p.lineWidth = 0.9f;
                p.BeginPath();
                p.MoveTo(new Vector2(cx - r * 0.85f, crownY - r * 0.50f));
                p.LineTo(new Vector2(cx + r * 0.85f, crownY - r * 0.50f));
                p.LineTo(new Vector2(cx + r * 0.75f, crownY + r * 0.08f));
                p.LineTo(new Vector2(cx, crownY + r * 0.62f));
                p.LineTo(new Vector2(cx - r * 0.75f, crownY + r * 0.08f));
                p.ClosePath();
                p.Fill();
                p.Stroke();
            }

            DrawSuit(p, suit, cx, cy + boxH * 0.23f, r * 0.58f, suitColor);
        }

        internal static void DrawSuit(Painter2D p, Suit suit, float cx, float cy, float r, Color32 color)
        {
            p.fillColor = color;
            switch (suit)
            {
                case Suit.Diamonds:
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx, cy - r * 1.12f));
                    p.BezierCurveTo(new Vector2(cx + r * 0.28f, cy - r * 0.36f), new Vector2(cx + r * 0.52f, cy - r * 0.16f), new Vector2(cx + r * 0.88f, cy));
                    p.BezierCurveTo(new Vector2(cx + r * 0.52f, cy + r * 0.16f), new Vector2(cx + r * 0.28f, cy + r * 0.36f), new Vector2(cx, cy + r * 1.12f));
                    p.BezierCurveTo(new Vector2(cx - r * 0.28f, cy + r * 0.36f), new Vector2(cx - r * 0.52f, cy + r * 0.16f), new Vector2(cx - r * 0.88f, cy));
                    p.BezierCurveTo(new Vector2(cx - r * 0.52f, cy - r * 0.16f), new Vector2(cx - r * 0.28f, cy - r * 0.36f), new Vector2(cx, cy - r * 1.12f));
                    p.ClosePath();
                    p.Fill();
                    break;

                case Suit.Hearts:
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx, cy + r * 1.05f));
                    p.BezierCurveTo(new Vector2(cx - r * 1.22f, cy + r * 0.22f), new Vector2(cx - r * 1.12f, cy - r * 0.95f), new Vector2(cx, cy - r * 0.34f));
                    p.BezierCurveTo(new Vector2(cx + r * 1.12f, cy - r * 0.95f), new Vector2(cx + r * 1.22f, cy + r * 0.22f), new Vector2(cx, cy + r * 1.05f));
                    p.ClosePath();
                    p.Fill();
                    break;

                case Suit.Spades:
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx, cy - r * 1.08f));
                    p.BezierCurveTo(new Vector2(cx + r * 1.18f, cy - r * 0.12f), new Vector2(cx + r * 1.05f, cy + r * 0.85f), new Vector2(cx + r * 0.16f, cy + r * 0.42f));
                    p.LineTo(new Vector2(cx + r * 0.38f, cy + r * 1.05f));
                    p.LineTo(new Vector2(cx - r * 0.38f, cy + r * 1.05f));
                    p.LineTo(new Vector2(cx - r * 0.16f, cy + r * 0.42f));
                    p.BezierCurveTo(new Vector2(cx - r * 1.05f, cy + r * 0.85f), new Vector2(cx - r * 1.18f, cy - r * 0.12f), new Vector2(cx, cy - r * 1.08f));
                    p.ClosePath();
                    p.Fill();
                    break;

                case Suit.Clubs:
                    float leafR = r * 0.44f;
                    p.BeginPath();
                    p.Arc(new Vector2(cx, cy - r * 0.42f), leafR, 0f, 360f);
                    p.Fill();
                    p.BeginPath();
                    p.Arc(new Vector2(cx - r * 0.45f, cy + r * 0.12f), leafR, 0f, 360f);
                    p.Fill();
                    p.BeginPath();
                    p.Arc(new Vector2(cx + r * 0.45f, cy + r * 0.12f), leafR, 0f, 360f);
                    p.Fill();
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx - r * 0.14f, cy + r * 0.05f));
                    p.LineTo(new Vector2(cx + r * 0.14f, cy + r * 0.05f));
                    p.LineTo(new Vector2(cx + r * 0.36f, cy + r * 1.04f));
                    p.LineTo(new Vector2(cx - r * 0.36f, cy + r * 1.04f));
                    p.ClosePath();
                    p.Fill();
                    break;
            }
        }

        private static void ClipDiagonal(Painter2D p, float left, float top, float right, float bottom, float offset, float slope)
        {
            var pts = new Vector2[4];
            int count = 0;

            float xAtTop = left + offset;
            if (xAtTop >= left && xAtTop <= right)
                pts[count++] = new Vector2(xAtTop, top);

            float xAtBottom = left + offset + slope * (bottom - top);
            if (xAtBottom >= left && xAtBottom <= right)
                pts[count++] = new Vector2(xAtBottom, bottom);

            float yAtLeft = top + (0f - offset) / slope;
            if (yAtLeft > top && yAtLeft < bottom)
                pts[count++] = new Vector2(left, yAtLeft);

            float yAtRight = top + (right - left - offset) / slope;
            if (yAtRight > top && yAtRight < bottom)
                pts[count++] = new Vector2(right, yAtRight);

            if (count >= 2)
            {
                p.MoveTo(pts[0]);
                p.LineTo(pts[1]);
            }
        }

        internal static void DrawRoundedRect(Painter2D p, float x, float y, float w, float h, float r)
        {
            r = Mathf.Min(r, Mathf.Min(w, h) * 0.5f);
            p.BeginPath();
            p.MoveTo(new Vector2(x + r, y));
            p.LineTo(new Vector2(x + w - r, y));
            p.Arc(new Vector2(x + w - r, y + r), r, -90f, 0f);
            p.LineTo(new Vector2(x + w, y + h - r));
            p.Arc(new Vector2(x + w - r, y + h - r), r, 0f, 90f);
            p.LineTo(new Vector2(x + r, y + h));
            p.Arc(new Vector2(x + r, y + h - r), r, 90f, 180f);
            p.LineTo(new Vector2(x, y + r));
            p.Arc(new Vector2(x + r, y + r), r, 180f, 270f);
            p.ClosePath();
        }
    }

    /// <summary>
    /// Vector-drawn Macau round chip (10/50/100/500/1000) or rectangular VIP Plaque (5000/25000).
    /// Draws the equipped cosmetic chip style and supports preview overrides.
    /// </summary>
    public sealed class CasinoChipGraphic : VisualElement
    {
        private static string activeChipStyle = "chips-ceramic";
        public static event Action StyleChanged;

        public static string ActiveChipStyle => activeChipStyle;

        public static void SetChipStyle(string styleId)
        {
            string norm = NormalizeChipStyle(styleId);
            if (activeChipStyle == norm)
                return;
            activeChipStyle = norm;
            StyleChanged?.Invoke();
        }

        public static string NormalizeChipStyle(string styleId) => CosmeticCatalog.NormalizeId(CosmeticCategory.ChipStyle, styleId);

        private readonly int denomination;
        private readonly bool mini;
        private readonly Label faceLabel;
        private string overrideStyleId;

        private string EffectiveStyle => string.IsNullOrEmpty(overrideStyleId) ? activeChipStyle : overrideStyleId;

        public CasinoChipGraphic(int denomination, bool mini = false, string overrideStyleId = null)
        {
            this.denomination = denomination;
            this.mini = mini;
            this.overrideStyleId = string.IsNullOrEmpty(overrideStyleId) ? null : NormalizeChipStyle(overrideStyleId);
            pickingMode = PickingMode.Ignore;
            AddToClassList(WagerLimits.IsPlaque(denomination) ? "chip-graphic-plaque" : "chip-graphic-round");
            if (mini)
                AddToClassList("chip-graphic-mini");
            else
            {
                faceLabel = new Label(FormatChipFace(denomination)) { pickingMode = PickingMode.Ignore, enableRichText = false };
                faceLabel.AddToClassList("chip-graphic-label");
                Add(faceLabel);
            }
            generateVisualContent += Draw;
            RegisterCallback<AttachToPanelEvent>(_ => { StyleChanged += OnStyleChanged; OnStyleChanged(); });
            RegisterCallback<DetachFromPanelEvent>(_ => StyleChanged -= OnStyleChanged);
            OnStyleChanged();
        }

        public void SetStyleOverride(string styleId)
        {
            overrideStyleId = string.IsNullOrEmpty(styleId) ? null : NormalizeChipStyle(styleId);
            OnStyleChanged();
        }

        private void OnStyleChanged()
        {
            if (faceLabel != null)
            {
                faceLabel.style.color = EffectiveStyle == "chip-ivory-brass"
                    ? new StyleColor(new Color32(61, 35, 17, 255)) : new StyleColor(StyleKeyword.Null);
                faceLabel.style.translate = EffectiveStyle == "chip-obsidian-crown"
                    ? new StyleTranslate(new Translate(0f, 3f, 0f)) : new StyleTranslate(StyleKeyword.Null);
            }
            MarkDirtyRepaint();
        }

        public static string FormatChipFace(int value) => value >= 1000
            ? (value % 1000 == 0 ? (value / 1000).ToString(CultureInfo.InvariantCulture) + "K" : value.ToString("#,0", CultureInfo.InvariantCulture))
            : value.ToString(CultureInfo.InvariantCulture);

        internal static (Color32 Body, Color32 Accent, Color32 Center) PaletteFor(int value, string styleId = null)
        {
            string style = string.IsNullOrEmpty(styleId) ? activeChipStyle : NormalizeChipStyle(styleId);
            return style switch
            {
                "chips-crystal" => value switch
                {
                    <= 10 => (new Color32(56, 152, 168, 240), new Color32(220, 248, 255, 255), new Color32(34, 108, 128, 245)),
                    <= 50 => (new Color32(72, 124, 198, 240), new Color32(228, 242, 255, 255), new Color32(44, 84, 154, 245)),
                    <= 100 => (new Color32(114, 96, 188, 240), new Color32(236, 228, 255, 255), new Color32(76, 62, 144, 245)),
                    <= 500 => (new Color32(168, 78, 134, 240), new Color32(255, 226, 244, 255), new Color32(118, 48, 94, 245)),
                    <= 1000 => (new Color32(204, 152, 68, 240), new Color32(255, 246, 214, 255), new Color32(148, 104, 38, 245)),
                    <= 5000 => (new Color32(182, 56, 84, 240), new Color32(255, 232, 238, 255), new Color32(128, 34, 58, 245)),
                    _ => (new Color32(48, 146, 134, 240), new Color32(226, 255, 248, 255), new Color32(28, 98, 92, 245))
                },
                "chips-obsidian" => value switch
                {
                    <= 10 => (new Color32(24, 26, 30, 255), new Color32(142, 214, 178, 255), new Color32(14, 16, 20, 255)),
                    <= 50 => (new Color32(24, 26, 32, 255), new Color32(138, 194, 238, 255), new Color32(14, 16, 20, 255)),
                    <= 100 => (new Color32(22, 22, 26, 255), new Color32(244, 204, 118, 255), new Color32(13, 14, 18, 255)),
                    <= 500 => (new Color32(28, 22, 34, 255), new Color32(222, 162, 238, 255), new Color32(18, 14, 22, 255)),
                    <= 1000 => (new Color32(34, 28, 20, 255), new Color32(252, 214, 122, 255), new Color32(20, 16, 12, 255)),
                    <= 5000 => (new Color32(36, 18, 22, 255), new Color32(248, 196, 116, 255), new Color32(22, 11, 14, 255)),
                    _ => (new Color32(18, 28, 24, 255), new Color32(252, 222, 138, 255), new Color32(11, 18, 15, 255))
                },
                "chips-jade" => value switch
                {
                    <= 10 => (new Color32(46, 126, 98, 255), new Color32(214, 244, 224, 255), new Color32(32, 92, 72, 255)),
                    <= 50 => (new Color32(34, 114, 102, 255), new Color32(238, 214, 152, 255), new Color32(22, 82, 74, 255)),
                    <= 100 => (new Color32(26, 94, 72, 255), new Color32(242, 212, 134, 255), new Color32(18, 66, 52, 255)),
                    <= 500 => (new Color32(52, 112, 84, 255), new Color32(246, 224, 168, 255), new Color32(34, 78, 58, 255)),
                    <= 1000 => (new Color32(78, 136, 92, 255), new Color32(250, 214, 124, 255), new Color32(52, 96, 62, 255)),
                    <= 5000 => (new Color32(30, 108, 86, 255), new Color32(246, 210, 126, 255), new Color32(20, 74, 58, 255)),
                    _ => (new Color32(20, 88, 68, 255), new Color32(255, 226, 146, 255), new Color32(12, 60, 46, 255))
                },
                _ => value switch
                {
                    <= 10 => (new Color32(42, 108, 82, 255), new Color32(230, 224, 202, 255), new Color32(26, 68, 52, 255)),
                    <= 50 => (new Color32(36, 86, 108, 255), new Color32(224, 192, 128, 255), new Color32(22, 54, 69, 255)),
                    <= 100 => (new Color32(32, 38, 39, 255), new Color32(214, 174, 104, 255), new Color32(19, 23, 24, 255)),
                    <= 500 => (new Color32(92, 46, 94, 255), new Color32(236, 202, 138, 255), new Color32(58, 28, 60, 255)),
                    <= 1000 => (new Color32(178, 126, 44, 255), new Color32(114, 34, 38, 255), new Color32(124, 84, 24, 255)),
                    <= 5000 => (new Color32(122, 34, 44, 255), new Color32(232, 198, 128, 255), new Color32(84, 21, 29, 255)),
                    _ => (new Color32(22, 74, 56, 255), new Color32(242, 210, 140, 255), new Color32(14, 48, 36, 255))
                }
            };
        }

        private void Draw(MeshGenerationContext mgc)
        {
            Rect rect = contentRect;
            if (rect.width < 4f || rect.height < 4f)
                return;

            Painter2D p = mgc.painter2D;
            string style = EffectiveStyle;
            if (PavilionCosmeticArt.IsPavilionChip(style))
            {
                PavilionCosmeticArt.PaintChip(p, rect, style, WagerLimits.IsPlaque(denomination),
                    PaletteFor(denomination, style).Body, labeled: !mini);
                return;
            }
            var (body, accent, center) = PaletteFor(denomination, style);
            float w = rect.width;
            float h = rect.height;

            if (WagerLimits.IsPlaque(denomination))
            {
                p.fillColor = body;
                VectorPlayingCard.DrawRoundedRect(p, 0.5f, 0.5f, w - 1f, h - 1f, mini ? 2f : 5f);
                p.Fill();

                p.strokeColor = accent;
                p.lineWidth = mini ? 1f : (style == "chips-obsidian" ? 1.8f : 1.5f);
                VectorPlayingCard.DrawRoundedRect(p, 1.2f, 1.2f, w - 2.4f, h - 2.4f, mini ? 1.5f : 4f);
                p.Stroke();

                if (!mini)
                {
                    p.fillColor = center;
                    VectorPlayingCard.DrawRoundedRect(p, 4.5f, 4.5f, w - 9f, h - 9f, 2.5f);
                    p.Fill();
                    p.lineWidth = 0.85f;
                    VectorPlayingCard.DrawRoundedRect(p, 4.5f, 4.5f, w - 9f, h - 9f, 2.5f);
                    p.Stroke();

                    if (style == "chips-crystal")
                    {
                        p.strokeColor = new Color32(255, 255, 255, 115);
                        p.lineWidth = 1.6f;
                        p.BeginPath();
                        p.MoveTo(new Vector2(6f, h - 6f));
                        p.LineTo(new Vector2(w * 0.42f, 5f));
                        p.Stroke();
                    }
                    else if (style == "chips-jade")
                    {
                        p.fillColor = accent;
                        p.BeginPath();
                        p.Arc(new Vector2(7f, 7f), 1.4f, 0f, 360f);
                        p.Arc(new Vector2(w - 7f, 7f), 1.4f, 0f, 360f);
                        p.Arc(new Vector2(7f, h - 7f), 1.4f, 0f, 360f);
                        p.Arc(new Vector2(w - 7f, h - 7f), 1.4f, 0f, 360f);
                        p.Fill();
                    }
                }
                return;
            }

            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float radius = Mathf.Min(w, h) * 0.5f - 0.8f;

            p.fillColor = body;
            p.BeginPath();
            p.Arc(new Vector2(cx, cy), radius, 0f, 360f);
            p.Fill();

            if (style == "chips-obsidian")
            {
                // Outer 24K gold rim + 8 gold diamond inlays
                p.strokeColor = new Color32(244, 206, 122, 235);
                p.lineWidth = mini ? 1.1f : 1.5f;
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), radius - 0.5f, 0f, 360f);
                p.Stroke();

                p.strokeColor = accent;
                p.lineWidth = mini ? 1.2f : 2.2f;
                for (int i = 0; i < 8; i++)
                {
                    float a0 = i * 45f + 10f;
                    p.BeginPath();
                    p.Arc(new Vector2(cx, cy), radius - (mini ? 1.0f : 2.2f), a0, a0 + 14f);
                    p.Stroke();
                }
            }
            else if (style == "chips-crystal")
            {
                // Translucent faceted ring & crystal gleam
                p.strokeColor = accent;
                p.lineWidth = mini ? 1.2f : 2.0f;
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), radius - 0.8f, 0f, 360f);
                p.Stroke();

                p.strokeColor = new Color32(255, 255, 255, 130);
                p.lineWidth = mini ? 1.0f : 1.7f;
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), radius * 0.80f, -145f, -55f);
                p.Stroke();
            }
            else if (style == "chips-jade")
            {
                // Carved imperial jade notches + gold bezel
                p.strokeColor = accent;
                p.lineWidth = mini ? 1.2f : 2.1f;
                for (int i = 0; i < 4; i++)
                {
                    float a0 = i * 90f + 18f;
                    p.BeginPath();
                    p.Arc(new Vector2(cx, cy), radius - (mini ? 0.9f : 1.7f), a0, a0 + 54f);
                    p.Stroke();
                }
            }
            else
            {
                // Classic ceramic 6 edge spots
                p.strokeColor = accent;
                p.lineWidth = mini ? 1.3f : 2.6f;
                for (int i = 0; i < 6; i++)
                {
                    float a0 = i * 60f + 12f;
                    float a1 = a0 + 22f;
                    p.BeginPath();
                    p.Arc(new Vector2(cx, cy), radius - (mini ? 0.8f : 1.5f), a0, a1);
                    p.Stroke();
                }
            }

            if (!mini)
            {
                p.fillColor = center;
                p.BeginPath();
                if (style == "chips-crystal" || style == "chips-jade")
                {
                    float octR = radius * 0.70f;
                    for (int i = 0; i < 8; i++)
                    {
                        float a = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                        var pt = new Vector2(cx + Mathf.Cos(a) * octR, cy + Mathf.Sin(a) * octR);
                        if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
                    }
                    p.ClosePath();
                }
                else
                {
                    p.Arc(new Vector2(cx, cy), radius * 0.68f, 0f, 360f);
                }
                p.Fill();

                p.strokeColor = accent;
                p.lineWidth = 1.0f;
                p.Stroke();
            }
        }
    }

    /// <summary>
    /// Vector-drawn Fan-Tan Silver Dome Cup (银盅), shown closed before reveal and lifted open when counting jade beads.
    /// </summary>
    public sealed class FanTanSilverCup : VisualElement
    {
        private bool lifted;

        public FanTanSilverCup()
        {
            AddToClassList("fantan-cup");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public void SetLifted(bool isLifted)
        {
            if (lifted == isLifted)
                return;
            lifted = isLifted;
            EnableInClassList("fantan-cup-lifted", isLifted);
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext mgc)
        {
            Rect rect = contentRect;
            if (rect.width < 16f || rect.height < 16f)
                return;

            Painter2D p = mgc.painter2D;
            float w = rect.width;
            float h = rect.height;
            float cx = w * 0.5f;

            var silverBase = new Color32(174, 184, 182, 255);
            var silverHighlight = new Color32(226, 232, 228, 255);
            var silverRim = new Color32(118, 128, 126, 255);
            var brassKnob = new Color32(204, 166, 96, 255);

            p.fillColor = silverBase;
            p.strokeColor = brassKnob;
            p.lineWidth = 1.4f;
            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.12f, h * 0.78f));
            p.BezierCurveTo(
                new Vector2(w * 0.15f, h * 0.24f),
                new Vector2(w * 0.85f, h * 0.24f),
                new Vector2(w * 0.88f, h * 0.78f));
            p.ClosePath();
            p.Fill();
            p.Stroke();

            p.strokeColor = silverHighlight;
            p.lineWidth = 1.8f;
            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.25f, h * 0.66f));
            p.BezierCurveTo(
                new Vector2(w * 0.28f, h * 0.36f),
                new Vector2(w * 0.48f, h * 0.32f),
                new Vector2(w * 0.56f, h * 0.34f));
            p.Stroke();

            p.fillColor = silverRim;
            p.strokeColor = brassKnob;
            p.lineWidth = 1.1f;
            VectorPlayingCard.DrawRoundedRect(p, w * 0.07f, h * 0.76f, w * 0.86f, h * 0.13f, 3f);
            p.Fill();
            p.Stroke();

            p.fillColor = brassKnob;
            p.BeginPath();
            p.Arc(new Vector2(cx, h * 0.22f), Mathf.Min(w, h) * 0.09f, 0f, 360f);
            p.Fill();
        }
    }
}
