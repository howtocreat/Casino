using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    internal sealed class LoungeAtmosphere : VisualElement
    {
        private const int DustCount = 28;
        private readonly CasinoController controller;
        private readonly (float X, float Y, float Radius, float Alpha, float Speed)[] dust =
            new (float, float, float, float, float)[DustCount];
        private IVisualElementScheduledItem motion;
        private double lastFrame;
        private float elapsed;

        internal LoungeAtmosphere(CasinoController controller)
        {
            this.controller = controller;
            AddToClassList("lounge-atmosphere");
            pickingMode = PickingMode.Ignore;
            var random = new System.Random(310);
            for (int i = 0; i < dust.Length; i++)
                dust[i] = ((float)random.NextDouble(), (float)random.NextDouble(), 1.2f + 1.4f * (float)random.NextDouble(),
                    0.12f + 0.20f * (float)random.NextDouble(), 2f + 3f * (float)random.NextDouble());

            generateVisualContent += Draw;
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
        }

        private void OnAttached(AttachToPanelEvent evt)
        {
            controller.Changed += RefreshMotion;
            RefreshMotion();
        }

        private void OnDetached(DetachFromPanelEvent evt)
        {
            controller.Changed -= RefreshMotion;
            motion?.Pause();
        }

        private void RefreshMotion()
        {
            bool compact = controller.CompactAnimations;
            parent?.EnableInClassList("shell-compact-motion", compact);
            if (compact || Application.isBatchMode)
            {
                motion?.Pause();
                return;
            }
            if (motion?.isActive == true)
                return;
            lastFrame = Time.realtimeSinceStartupAsDouble;
            if (motion == null)
                motion = schedule.Execute(Animate).Every(80);
            else
                motion.Resume();
        }

        private void Animate()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            elapsed += (float)Math.Min(now - lastFrame, 0.2);
            lastFrame = now;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            float width = contentRect.width;
            float height = contentRect.height;
            if (width <= 0f || height <= 0f)
                return;

            Painter2D painter = context.painter2D;
            Color gold = resolvedStyle.color;
            Vector2 origin = new Vector2(width * 0.35f, height * 0.30f);
            float extent = Mathf.Max(width, height) * 0.72f;
            const int bands = 24;
            gold.a = 1f - Mathf.Pow(1f - 0.08f, 1f / bands);
            painter.fillColor = gold;
            for (int band = bands; band >= 1; band--)
            {
                float radius = extent * Mathf.Sqrt((float)band / bands);
                FillCircle(painter, origin, radius);
            }

            foreach (var particle in dust)
            {
                float y = Mathf.Repeat(particle.Y * height - elapsed * particle.Speed, height);
                gold.a = particle.Alpha;
                painter.fillColor = gold;
                FillCircle(painter, new Vector2(particle.X * width, y), particle.Radius);
            }
        }

        private static void FillCircle(Painter2D painter, Vector2 center, float radius)
        {
            painter.BeginPath();
            painter.Arc(center, radius, 0f, 360f);
            painter.ClosePath();
            painter.Fill();
        }
    }

    internal sealed class LoungeBadge : VisualElement
    {
        private readonly bool roulette;
        private Color baseColor = new Color32(26, 32, 45, 255);
        private Color highlight = new Color32(245, 215, 138, 255);
        private static readonly CustomStyleProperty<Color> BadgeBase = new CustomStyleProperty<Color>("--lounge-badge-base");
        private static readonly CustomStyleProperty<Color> BadgeHighlight = new CustomStyleProperty<Color>("--lounge-badge-highlight");

        internal LoungeBadge(bool roulette)
        {
            this.roulette = roulette;
            pickingMode = PickingMode.Ignore;
            AddToClassList("lounge-badge");
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(evt =>
            {
                if (evt.customStyle.TryGetValue(BadgeBase, out Color silhouette))
                    baseColor = silhouette;
                if (evt.customStyle.TryGetValue(BadgeHighlight, out Color edge))
                    highlight = edge;
                MarkDirtyRepaint();
            });
        }

        private void Draw(MeshGenerationContext context)
        {
            float size = Mathf.Min(contentRect.width, contentRect.height);
            if (size <= 0f)
                return;
            Painter2D painter = context.painter2D;
            Color gold = resolvedStyle.color;
            Vector2 center = new Vector2(0.5f, 0.5f);

            // A clipped octagonal base, the central motif, and a separate champagne bevel.
            painter.fillColor = baseColor;
            Polygon(painter, center, 0.48f, size, 8);
            painter.Fill();
            painter.strokeColor = gold;
            painter.lineWidth = size * 0.015f;
            painter.Stroke();

            if (roulette)
                DrawRoulette(painter, center, size, gold);
            else
                DrawLinkedChips(painter, size, gold);

            painter.strokeColor = highlight;
            painter.lineWidth = size * 0.011f;
            Polygon(painter, center, 0.445f, size, 8);
            painter.Stroke();
        }

        private void DrawRoulette(Painter2D painter, Vector2 center, float size, Color gold)
        {
            painter.strokeColor = gold;
            Ring(painter, center, 0.335f, size);
            Ring(painter, center, 0.232f, size);
            for (int index = 0; index < 12; index++)
            {
                float angle = 2f * Mathf.PI * index / 12;
                Vector2 radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Segment(painter, center + radial * 0.233f, center + radial * 0.335f, size);
            }
            VectorPlayingCard.DrawSuit(painter, Suit.Spades, center.x * size, center.y * size,
                size * 0.125f, (Color32)highlight);
            painter.fillColor = highlight;
            painter.BeginPath();
            painter.Arc(new Vector2(0.696f, 0.304f) * size, 0.023f * size, 0f, 360f);
            painter.ClosePath();
            painter.Fill();
        }

        private void DrawLinkedChips(Painter2D painter, float size, Color gold)
        {
            var high = new Vector2(0.39f, 0.37f);
            var low = new Vector2(0.61f, 0.63f);
            painter.strokeColor = highlight;
            Segment(painter, high, low, size);
            DrawChip(painter, high, size, gold);
            DrawChip(painter, low, size, gold);
        }

        private void DrawChip(Painter2D painter, Vector2 center, float size, Color gold)
        {
            painter.fillColor = baseColor;
            painter.strokeColor = gold;
            Circle(painter, center, 0.194f, size);
            painter.Fill();
            painter.Stroke();
            for (int index = 0; index < 6; index++)
            {
                float angle = 2f * Mathf.PI * index / 6;
                Vector2 radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Segment(painter, center + radial * 0.154f, center + radial * 0.192f, size);
            }
            painter.strokeColor = highlight;
            Ring(painter, center, 0.128f, size);
            Polygon(painter, center, 0.062f, size, 4);
            painter.Stroke();
        }

        private static void Polygon(Painter2D painter, Vector2 center, float radius, float size, int points)
        {
            painter.BeginPath();
            for (int index = 0; index < points; index++)
            {
                float angle = 2f * Mathf.PI * (index + (points == 8 ? 0.5f : 0f)) / points;
                Vector2 point = (center + radius * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle))) * size;
                if (index == 0)
                    painter.MoveTo(point);
                else
                    painter.LineTo(point);
            }
            painter.ClosePath();
        }

        private static void Segment(Painter2D painter, Vector2 start, Vector2 end, float size)
        {
            painter.BeginPath();
            painter.MoveTo(start * size);
            painter.LineTo(end * size);
            painter.Stroke();
        }

        private static void Circle(Painter2D painter, Vector2 center, float radius, float size)
        {
            painter.BeginPath();
            painter.Arc(center * size, radius * size, 0f, 360f);
            painter.ClosePath();
        }

        private static void Ring(Painter2D painter, Vector2 center, float radius, float size)
        {
            Circle(painter, center, radius, size);
            painter.Stroke();
        }
    }
}
