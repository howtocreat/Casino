using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Casino
{
    internal sealed class LoungeAtmosphere : VisualElement
    {
        private const int DustCount = 34;
        private readonly CasinoController controller;
        private readonly (float X, float Y, float Radius, float Alpha, float Speed, float Phase)[] dust =
            new (float, float, float, float, float, float)[DustCount];
        private IVisualElementScheduledItem motion;
        private double lastFrame;
        private float elapsed;

        internal LoungeAtmosphere(CasinoController controller)
        {
            this.controller = controller;
            AddToClassList("lounge-atmosphere");
            pickingMode = PickingMode.Ignore;
            var random = new System.Random(311);
            for (int i = 0; i < dust.Length; i++)
                dust[i] = ((float)random.NextDouble(), (float)random.NextDouble(),
                    1.1f + 1.6f * (float)random.NextDouble(),
                    0.10f + 0.24f * (float)random.NextDouble(),
                    2.4f + 4.0f * (float)random.NextDouble(),
                    (float)(random.NextDouble() * Math.PI * 2.0));

            generateVisualContent += Draw;
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
        }

        internal static Texture2D CreateScrimTexture()
        {
            const int width = 96;
            const int height = 48;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                // Texture2D y=0 is bottom, y=height-1 is top
                float ny = y / (float)(height - 1);
                float topBand = Mathf.SmoothStep(0.84f, 1.0f, ny) * 0.24f;
                float bottomBand = Mathf.SmoothStep(0.18f, 0.0f, ny) * 0.28f;
                for (int x = 0; x < width; x++)
                {
                    float nx = x / (float)(width - 1);
                    // Deep emerald vignette on left for title legibility; softer warm window on right
                    float leftFade = Mathf.Lerp(0.90f, 0.24f, Mathf.SmoothStep(0.08f, 0.72f, nx));
                    float rightEdge = Mathf.SmoothStep(0.88f, 1.0f, nx) * 0.14f;
                    float alpha = Mathf.Clamp01(leftFade + topBand + bottomBand + rightEdge);
                    byte r = (byte)Mathf.RoundToInt(Mathf.Lerp(7f, 12f, nx));
                    byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(19f, 26f, nx));
                    byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(14f, 19f, nx));
                    pixels[y * width + x] = new Color32(r, g, b, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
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
            Vector2 origin = new Vector2(width * 0.68f, height * 0.24f);
            float extent = Mathf.Max(width, height) * 0.56f;
            const int bands = 20;
            gold.a = 1f - Mathf.Pow(1f - 0.09f, 1f / bands);
            painter.fillColor = gold;
            for (int band = bands; band >= 1; band--)
            {
                float radius = extent * Mathf.Sqrt((float)band / bands);
                FillCircle(painter, origin, radius);
            }

            foreach (var particle in dust)
            {
                float y = Mathf.Repeat(particle.Y * height - elapsed * particle.Speed, height);
                float drift = Mathf.Sin(elapsed * 0.55f + particle.Phase) * 8f;
                float x = Mathf.Repeat(particle.X * width + drift, width);
                float pulse = 0.78f + 0.22f * Mathf.Sin(elapsed * 1.1f + particle.Phase);
                gold.a = particle.Alpha * pulse;
                painter.fillColor = gold;
                FillCircle(painter, new Vector2(x, y), particle.Radius);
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
        private Color baseColor = new Color32(15, 36, 28, 255);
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
