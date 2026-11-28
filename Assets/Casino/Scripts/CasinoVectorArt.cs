using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    /// <summary>
    /// Vector-drawn playing card using UI Toolkit MeshGenerationContext (Painter2D):
    /// - Double antique-gold inner frame
    /// - Custom Bézier suits (Spades, Hearts, Diamonds, Clubs)
    /// - J / Q / K royal court crests & ornate Ace centerpiece
    /// - Crimson-brass diamond lattice card back
    /// Supports in-place updates without recreating elements.
    /// </summary>
    public sealed class VectorPlayingCard : VisualElement
    {
        private static readonly Color32 IvoryPaper = new Color32(246, 234, 210, 255);
        private static readonly Color32 GoldOuter = new Color32(198, 160, 94, 235);
        private static readonly Color32 GoldInner = new Color32(174, 136, 74, 165);
        private static readonly Color32 SuitRed = new Color32(162, 42, 49, 255);
        private static readonly Color32 SuitDark = new Color32(25, 39, 34, 255);
        private static readonly Color32 BackCrimson = new Color32(106, 42, 47, 255);
        private static readonly Color32 BackCrimsonDeep = new Color32(78, 28, 33, 255);
        private static readonly Color32 BackGold = new Color32(214, 177, 112, 210);
        private static readonly Color32 BackLattice = new Color32(196, 157, 94, 92);

        private readonly Label topRank;
        private readonly Label bottomRank;
        private readonly Label backMonogram;
        private bool isEmptySlot;
        private bool isBack = true;
        private Card card;

        public VectorPlayingCard()
        {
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
            SetBack();
        }

        public void SetEmptySlot()
        {
            if (isEmptySlot)
                return;
            isEmptySlot = true;
            EnableInClassList("poker-empty-card", true);
            EnableInClassList("card-front", false);
            EnableInClassList("card-back", false);
            EnableInClassList("card-red", false);
            topRank.style.display = DisplayStyle.None;
            bottomRank.style.display = DisplayStyle.None;
            backMonogram.style.display = DisplayStyle.None;
            MarkDirtyRepaint();
        }

        public void SetBack()
        {
            if (!isEmptySlot && isBack && ClassListContains("card-back"))
                return;
            isEmptySlot = false;
            isBack = true;
            EnableInClassList("poker-empty-card", false);
            EnableInClassList("card-back", true);
            EnableInClassList("card-front", false);
            EnableInClassList("card-red", false);
            topRank.style.display = DisplayStyle.None;
            bottomRank.style.display = DisplayStyle.None;
            backMonogram.style.display = DisplayStyle.Flex;
            MarkDirtyRepaint();
        }

        public void SetFace(Card next)
        {
            if (!isEmptySlot && !isBack && card.Rank == next.Rank && card.Suit == next.Suit && ClassListContains("card-front"))
                return;
            isEmptySlot = false;
            isBack = false;
            card = next;
            EnableInClassList("poker-empty-card", false);
            EnableInClassList("card-back", false);
            EnableInClassList("card-front", true);
            EnableInClassList("card-red", next.IsRed);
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
            {
                DrawCardBack(p, w, h, compact);
                return;
            }

            DrawCardFront(p, w, h, compact);
        }

        private void RefreshBottomRank()
        {
            DisplayStyle display = !isBack && !isEmptySlot && contentRect.width >= 44f ? DisplayStyle.Flex : DisplayStyle.None;
            if (bottomRank.style.display != display)
                bottomRank.style.display = display;
        }

        private static void DrawCardBack(Painter2D p, float w, float h, bool compact)
        {
            // Base deep crimson fill
            p.fillColor = BackCrimson;
            DrawRoundedRect(p, 0.5f, 0.5f, w - 1f, h - 1f, 4.5f);
            p.Fill();

            float inset1 = compact ? 2.5f : 3.6f;
            float inset2 = compact ? 4.2f : 5.8f;

            p.fillColor = BackCrimsonDeep;
            DrawRoundedRect(p, inset2, inset2, w - inset2 * 2f, h - inset2 * 2f, 2f);
            p.Fill();

            // Diamond lattice pattern inside inner frame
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

            // Double antique-gold frame
            p.strokeColor = BackGold;
            p.lineWidth = 1.1f;
            DrawRoundedRect(p, inset1, inset1, w - inset1 * 2f, h - inset1 * 2f, 3f);
            p.Stroke();

            p.lineWidth = 0.75f;
            DrawRoundedRect(p, inset2, inset2, w - inset2 * 2f, h - inset2 * 2f, 2f);
            p.Stroke();

            // Central diamond medallion behind 'M'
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

        private void DrawCardFront(Painter2D p, float w, float h, bool compact)
        {
            p.fillColor = IvoryPaper;
            DrawRoundedRect(p, 0.5f, 0.5f, w - 1f, h - 1f, 4.5f);
            p.Fill();

            // Double gold hairline inner border
            float outerPad = compact ? 2.2f : 3.2f;
            float innerPad = compact ? 3.8f : 5.2f;

            p.strokeColor = GoldOuter;
            p.lineWidth = 1.0f;
            DrawRoundedRect(p, outerPad, outerPad, w - outerPad * 2f, h - outerPad * 2f, 3f);
            p.Stroke();

            p.strokeColor = GoldInner;
            p.lineWidth = 0.75f;
            DrawRoundedRect(p, innerPad, innerPad, w - innerPad * 2f, h - innerPad * 2f, 2f);
            p.Stroke();

            Color32 suitColor = card.IsRed ? SuitRed : SuitDark;
            float cx = w * 0.5f;
            float cy = h * 0.54f;

            if (!compact)
            {
                // Mini suit under top-left rank & above bottom-right rank
                DrawSuit(p, card.Suit, innerPad + 6.2f, innerPad + 18.5f, 3.8f, suitColor);
                DrawSuit(p, card.Suit, w - innerPad - 6.2f, h - innerPad - 18.5f, 3.8f, suitColor);
            }

            if (card.Rank >= 11 && !compact)
            {
                DrawCourtEmblem(p, card.Rank, card.Suit, cx, w * 0.5f < 30f ? h * 0.52f : h * 0.50f, w, h, suitColor);
            }
            else if (card.Rank == 1 && !compact)
            {
                // Ornate Ace wreath around center suit
                p.strokeColor = GoldOuter;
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

        private static void DrawCourtEmblem(Painter2D p, int rank, Suit suit, float cx, float cy, float w, float h, Color32 suitColor)
        {
            float boxW = w * 0.50f;
            float boxH = h * 0.48f;

            // Royal brass inner cartouche
            p.fillColor = new Color32(236, 220, 188, 180);
            p.strokeColor = GoldOuter;
            p.lineWidth = 1.0f;
            DrawRoundedRect(p, cx - boxW * 0.5f, cy - boxH * 0.5f, boxW, boxH, 2.5f);
            p.Fill();
            p.Stroke();

            Color32 brass = new Color32(182, 138, 66, 255);
            float crownY = cy - boxH * 0.14f;
            float r = Mathf.Min(boxW, boxH) * 0.34f;

            if (rank == 13)
            {
                // King: Three-spire sovereign crown + jewel band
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
                // Queen: Arched Imperial Lotus Diadem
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
                // Jack: Heraldic Knight Shield & Halberd Chevron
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
            // Line: x - left = offset + slope * (y - top) when slope > 0, or x - left = offset - (y - top)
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
    /// Vector-drawn Macau round ceramic chip (10/50/100/500/1000) or rectangular VIP Plaque (5000/25000).
    /// </summary>
    public sealed class CasinoChipGraphic : VisualElement
    {
        private int denomination;
        private readonly bool mini;

        public CasinoChipGraphic(int denomination, bool mini = false)
        {
            this.denomination = denomination;
            this.mini = mini;
            pickingMode = PickingMode.Ignore;
            AddToClassList(WagerLimits.IsPlaque(denomination) ? "chip-graphic-plaque" : "chip-graphic-round");
            if (mini)
                AddToClassList("chip-graphic-mini");
            else
            {
                var label = new Label(FormatChipFace(denomination)) { pickingMode = PickingMode.Ignore, enableRichText = false };
                label.AddToClassList("chip-graphic-label");
                Add(label);
            }
            generateVisualContent += Draw;
        }

        public static string FormatChipFace(int value) => value >= 1000
            ? (value % 1000 == 0 ? (value / 1000).ToString(CultureInfo.InvariantCulture) + "K" : value.ToString("#,0", CultureInfo.InvariantCulture))
            : value.ToString(CultureInfo.InvariantCulture);

        internal static (Color32 Body, Color32 Accent, Color32 Center) PaletteFor(int value) => value switch
        {
            <= 10 => (new Color32(42, 108, 82, 255), new Color32(230, 224, 202, 255), new Color32(26, 68, 52, 255)),
            <= 50 => (new Color32(36, 86, 108, 255), new Color32(224, 192, 128, 255), new Color32(22, 54, 69, 255)),
            <= 100 => (new Color32(32, 38, 39, 255), new Color32(214, 174, 104, 255), new Color32(19, 23, 24, 255)),
            <= 500 => (new Color32(92, 46, 94, 255), new Color32(236, 202, 138, 255), new Color32(58, 28, 60, 255)),
            <= 1000 => (new Color32(178, 126, 44, 255), new Color32(114, 34, 38, 255), new Color32(124, 84, 24, 255)),
            <= 5000 => (new Color32(122, 34, 44, 255), new Color32(232, 198, 128, 255), new Color32(84, 21, 29, 255)),
            _ => (new Color32(22, 74, 56, 255), new Color32(242, 210, 140, 255), new Color32(14, 48, 36, 255))
        };

        private void Draw(MeshGenerationContext mgc)
        {
            Rect rect = contentRect;
            if (rect.width < 4f || rect.height < 4f)
                return;

            Painter2D p = mgc.painter2D;
            var (body, accent, center) = PaletteFor(denomination);
            float w = rect.width;
            float h = rect.height;

            if (WagerLimits.IsPlaque(denomination))
            {
                // Macau VIP rectangular plaque
                p.fillColor = body;
                VectorPlayingCard.DrawRoundedRect(p, 0.5f, 0.5f, w - 1f, h - 1f, mini ? 2f : 5f);
                p.Fill();

                p.strokeColor = accent;
                p.lineWidth = mini ? 1f : 1.5f;
                VectorPlayingCard.DrawRoundedRect(p, 1.2f, 1.2f, w - 2.4f, h - 2.4f, mini ? 1.5f : 4f);
                p.Stroke();

                if (!mini)
                {
                    p.fillColor = center;
                    VectorPlayingCard.DrawRoundedRect(p, 4.5f, 4.5f, w - 9f, h - 9f, 2.5f);
                    p.Fill();
                    p.lineWidth = 0.8f;
                    VectorPlayingCard.DrawRoundedRect(p, 4.5f, 4.5f, w - 9f, h - 9f, 2.5f);
                    p.Stroke();
                }
                return;
            }

            // Round ceramic chip with 6 edge spots & brass inner ring
            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float radius = Mathf.Min(w, h) * 0.5f - 0.8f;

            p.fillColor = body;
            p.BeginPath();
            p.Arc(new Vector2(cx, cy), radius, 0f, 360f);
            p.Fill();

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

            if (!mini)
            {
                p.fillColor = center;
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), radius * 0.68f, 0f, 360f);
                p.Fill();

                p.strokeColor = accent;
                p.lineWidth = 1.0f;
                p.BeginPath();
                p.Arc(new Vector2(cx, cy), radius * 0.68f, 0f, 360f);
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

            // Brushed pewter-silver dome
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

            // Specular highlight arc on dome
            p.strokeColor = silverHighlight;
            p.lineWidth = 1.8f;
            p.BeginPath();
            p.MoveTo(new Vector2(w * 0.25f, h * 0.66f));
            p.BezierCurveTo(
                new Vector2(w * 0.28f, h * 0.36f),
                new Vector2(w * 0.48f, h * 0.32f),
                new Vector2(w * 0.56f, h * 0.34f));
            p.Stroke();

            // Flared base lip
            p.fillColor = silverRim;
            p.strokeColor = brassKnob;
            p.lineWidth = 1.1f;
            VectorPlayingCard.DrawRoundedRect(p, w * 0.07f, h * 0.76f, w * 0.86f, h * 0.13f, 3f);
            p.Fill();
            p.Stroke();

            // Top brass finial knob
            p.fillColor = brassKnob;
            p.BeginPath();
            p.Arc(new Vector2(cx, h * 0.22f), Mathf.Min(w, h) * 0.09f, 0f, 360f);
            p.Fill();
        }
    }
}
