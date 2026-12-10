using System;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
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

        private static string activeCosmeticFrameId = "frame-classic";
        internal static event Action CosmeticFrameChanged;

        internal static string ActiveCosmeticFrameId => activeCosmeticFrameId;

        internal static void SetCosmeticFrame(string frameId)
        {
            string norm = NormalizeCosmeticFrame(frameId);
            if (activeCosmeticFrameId == norm)
                return;
            activeCosmeticFrameId = norm;
            CosmeticFrameChanged?.Invoke();
        }

        internal static string NormalizeCosmeticFrame(string frameId) => CosmeticCatalog.NormalizeId(CosmeticCategory.AvatarFrame, frameId);

        private readonly Image customPhoto;
        private readonly VisualElement frameOverlay;
        private int badge;
        private int frame;
        private Texture2D customTexture;
        private string cosmeticFrameOverride;
        private bool useGlobalCosmeticFrame = true;
        private IVisualElementScheduledItem frameAnimation;

        private string EffectiveCosmeticFrame => !string.IsNullOrEmpty(cosmeticFrameOverride)
            ? cosmeticFrameOverride
            : (useGlobalCosmeticFrame ? activeCosmeticFrameId : "frame-classic");

        internal CasinoAvatar(int badge, int frame, Texture2D customTexture = null, string cosmeticFrameOverride = null, bool followGlobalFrame = true)
        {
            this.cosmeticFrameOverride = string.IsNullOrEmpty(cosmeticFrameOverride) ? null : NormalizeCosmeticFrame(cosmeticFrameOverride);
            useGlobalCosmeticFrame = followGlobalFrame;
            pickingMode = PickingMode.Ignore;
            AddToClassList("party-avatar");

            customPhoto = new Image
            {
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
            customPhoto.style.position = Position.Absolute;
            customPhoto.style.left = 0;
            customPhoto.style.top = 0;
            customPhoto.style.right = 0;
            customPhoto.style.bottom = 0;
            customPhoto.style.display = DisplayStyle.None;
            Add(customPhoto);

            frameOverlay = new VisualElement { pickingMode = PickingMode.Ignore };
            frameOverlay.style.position = Position.Absolute;
            frameOverlay.style.left = 0;
            frameOverlay.style.top = 0;
            frameOverlay.style.right = 0;
            frameOverlay.style.bottom = 0;
            frameOverlay.style.display = DisplayStyle.None;
            frameOverlay.generateVisualContent += DrawFrameOverlay;
            Add(frameOverlay);

            generateVisualContent += Draw;
            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                CosmeticFrameChanged += OnCosmeticFrameChanged;
                CasinoTableThemeStyle.Changed += UpdateFrameAnimation;
                OnCosmeticFrameChanged();
            });
            RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                CosmeticFrameChanged -= OnCosmeticFrameChanged;
                CasinoTableThemeStyle.Changed -= UpdateFrameAnimation;
                frameAnimation?.Pause();
                frameAnimation = null;
            });
            SetArt(badge, frame, customTexture);
        }

        internal void SetCosmeticFrameOverride(string frameId)
        {
            cosmeticFrameOverride = string.IsNullOrEmpty(frameId) ? null : NormalizeCosmeticFrame(frameId);
            OnCosmeticFrameChanged();
        }

        private void OnCosmeticFrameChanged()
        {
            frameOverlay.style.display = (customTexture != null || EffectiveCosmeticFrame != "frame-classic") ? DisplayStyle.Flex : DisplayStyle.None;
            UpdateFrameAnimation();
            MarkDirtyRepaint();
            frameOverlay.MarkDirtyRepaint();
        }

        private void UpdateFrameAnimation()
        {
            bool animate = panel != null && !Application.isBatchMode && !CasinoTableThemeStyle.CompactAnimations &&
                EffectiveCosmeticFrame == "frame-celestial-gold";
            if (animate && frameAnimation == null)
                frameAnimation = frameOverlay.schedule.Execute(frameOverlay.MarkDirtyRepaint).Every(42);
            else if (!animate && frameAnimation != null)
            {
                frameAnimation.Pause();
                frameAnimation = null;
                frameOverlay.MarkDirtyRepaint();
            }
        }

        internal void SetArt(int emblem, int tier, Texture2D custom = null)
        {
            badge = Math.Clamp(emblem, 0, Names.Length - 1);
            frame = Math.Clamp(tier, 0, Frames.Length - 1);
            customTexture = custom;
            bool hasCustom = customTexture != null;
            customPhoto.image = customTexture;
            customPhoto.style.display = hasCustom ? DisplayStyle.Flex : DisplayStyle.None;
            frameOverlay.style.display = (hasCustom || EffectiveCosmeticFrame != "frame-classic") ? DisplayStyle.Flex : DisplayStyle.None;
            MarkDirtyRepaint();
            frameOverlay.MarkDirtyRepaint();
        }

        internal void SetCustomTexture(Texture2D custom) => SetArt(badge, frame, custom);

        private void Draw(MeshGenerationContext context)
        {
            float size = Mathf.Min(contentRect.width, contentRect.height);
            if (size < 16)
                return;
            var ink = new MedalPainter(context.painter2D, contentRect.center, size / 100f);
            Color field = Fields[badge];
            Color trim = RimLight[frame];

            ink.Regular(0, 0, 48, 8, Rim[frame], trim);
            if (customTexture != null)
            {
                ink.Regular(0, 0, 42, 8, new Color32(14, 24, 20, 255), Color.clear);
                return;
            }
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

        private void DrawFrameOverlay(MeshGenerationContext context)
        {
            string cosFrame = EffectiveCosmeticFrame;
            if (customTexture == null && cosFrame == "frame-classic")
                return;
            float size = Mathf.Min(contentRect.width, contentRect.height);
            if (size < 16)
                return;
            var ink = new MedalPainter(context.painter2D, contentRect.center, size / 100f);
            Color trim = RimLight[frame];
            if (customTexture != null)
            {
                ink.Regular(0, 0, 42.2f, 8, Color.clear, trim);
                ink.Regular(0, 0, 40.5f, 8, Color.clear, new Color(trim.r, trim.g, trim.b, 0.38f));
                for (int i = 0; i < 8; i++)
                {
                    float angle = (45 * i + 22.5f) * Mathf.Deg2Rad;
                    ink.Circle(44 * Mathf.Cos(angle), 44 * Mathf.Sin(angle), 1.4f, trim);
                }
            }

            float phase = frameAnimation == null ? .18f : (Time.realtimeSinceStartup * .18f) % 1f;
            Rect frameRect = new Rect(contentRect.center - Vector2.one * (size * .5f), Vector2.one * size);
            if (PavilionCosmeticArt.PaintFrame(context.painter2D, frameRect, cosFrame, phase))
                return;

            if (cosFrame == "frame-lantern")
            {
                // 限定流光·灯海: warm golden-vermilion lantern halo + 8 glowing lantern beads
                Color glowOuter = new Color32(246, 152, 62, 115);
                Color glowBright = new Color32(255, 218, 126, 250);
                Color lanternCore = new Color32(238, 92, 64, 240);
                ink.Regular(0, 0, 48.6f, 8, Color.clear, glowOuter);
                ink.Regular(0, 0, 46.2f, 8, Color.clear, glowBright);
                for (int i = 0; i < 8; i++)
                {
                    float a = (45f * i) * Mathf.Deg2Rad;
                    ink.Circle(46.5f * Mathf.Cos(a), 46.5f * Mathf.Sin(a), 2.5f, lanternCore, glowBright);
                }
            }
            else if (cosFrame == "frame-pearl")
            {
                // 限定流光·月珠: cool moonlit silver-pearl luminous aura + 8 moon-pearl orbs
                Color pearlOuter = new Color32(158, 214, 248, 120);
                Color pearlBright = new Color32(236, 248, 255, 250);
                Color pearlCore = new Color32(188, 232, 255, 245);
                ink.Regular(0, 0, 48.6f, 8, Color.clear, pearlOuter);
                ink.Regular(0, 0, 46.2f, 8, Color.clear, pearlBright);
                for (int i = 0; i < 8; i++)
                {
                    float a = (45f * i) * Mathf.Deg2Rad;
                    ink.Circle(46.5f * Mathf.Cos(a), 46.5f * Mathf.Sin(a), 2.5f, pearlCore, pearlBright);
                }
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

    internal static class CasinoAvatarImage
    {
        internal const int TargetSize = 128;
        private const long MaxFileBytes = 20L * 1024L * 1024L;

        internal static string PickImageFile()
        {
            if (Application.isBatchMode)
                return null;
#if UNITY_EDITOR
            string picked = UnityEditor.EditorUtility.OpenFilePanel("选择自定义头像图片", string.Empty, "png,jpg,jpeg");
            return string.IsNullOrWhiteSpace(picked) ? null : picked;
#elif UNITY_STANDALONE_WIN
            return PickImageFileWindows();
#else
            return null;
#endif
        }

        internal static bool ImportAndSave(string sourcePath, string destinationPngPath, out Texture2D maskedTexture, out string error)
        {
            maskedTexture = null;
            error = null;
            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            {
                error = "未找到所选图片文件。";
                return false;
            }

            try
            {
                var info = new FileInfo(sourcePath);
                if (info.Length <= 0 || info.Length > MaxFileBytes)
                {
                    error = "图片大小超出限制（最大 20 MB）。";
                    return false;
                }

                byte[] bytes = File.ReadAllBytes(sourcePath);
                var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (!source.LoadImage(bytes, markNonReadable: false) || source.width < 8 || source.height < 8)
                    {
                        error = "无法解析所选图片，请使用有效的 PNG 或 JPG 文件。";
                        return false;
                    }

                    Color32[] squarePixels = CenterCropAndResize(source.GetPixels32(), source.width, source.height, TargetSize);
                    var squareTex = new Texture2D(TargetSize, TargetSize, TextureFormat.RGBA32, false);
                    try
                    {
                        squareTex.SetPixels32(squarePixels);
                        squareTex.Apply(false, false);
                        byte[] pngBytes = squareTex.EncodeToPNG();
                        if (pngBytes == null || pngBytes.Length == 0)
                        {
                            error = "头像压缩编码失败。";
                            return false;
                        }

                        string dir = Path.GetDirectoryName(destinationPngPath);
                        if (!string.IsNullOrEmpty(dir))
                            Directory.CreateDirectory(dir);
                        string tmp = destinationPngPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                        try
                        {
                            File.WriteAllBytes(tmp, pngBytes);
                            if (File.Exists(destinationPngPath))
                                File.Replace(tmp, destinationPngPath, null);
                            else
                                File.Move(tmp, destinationPngPath);
                        }
                        finally
                        {
                            if (File.Exists(tmp))
                                File.Delete(tmp);
                        }
                    }
                    finally
                    {
                        DestroyTexture(squareTex);
                    }

                    maskedTexture = BuildOctagonMaskedTexture(squarePixels, TargetSize);
                    return true;
                }
                finally
                {
                    DestroyTexture(source);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                error = "导入头像失败 · " + ex.Message;
                return false;
            }
        }

        internal static Texture2D LoadMaskedAvatar(string pngPath)
        {
            if (string.IsNullOrWhiteSpace(pngPath) || !File.Exists(pngPath))
                return null;
            try
            {
                return LoadMaskedAvatarFromBytes(File.ReadAllBytes(pngPath));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                return null;
            }
        }

        internal static Texture2D LoadMaskedAvatarFromBytes(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0)
                return null;
            try
            {
                var raw = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (!raw.LoadImage(bytes, markNonReadable: false) || raw.width < 8 || raw.height < 8)
                        return null;
                    Color32[] pixels = raw.width == TargetSize && raw.height == TargetSize
                        ? raw.GetPixels32()
                        : CenterCropAndResize(raw.GetPixels32(), raw.width, raw.height, TargetSize);
                    return BuildOctagonMaskedTexture(pixels, TargetSize);
                }
                finally
                {
                    DestroyTexture(raw);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                return null;
            }
        }

        /// <summary>
        /// Reads a local custom avatar file and produces a protocol-v4-compliant static 8-bit PNG
        /// (<= 128x128, <= 12,288 bytes, strictly IHDR+IDAT+IEND) for LAN AvatarUpload.
        /// </summary>
        internal static byte[] LoadNetworkAvatarPng(string pngPath)
        {
            if (string.IsNullOrWhiteSpace(pngPath) || !File.Exists(pngPath))
                return null;
            try
            {
                byte[] rawBytes = File.ReadAllBytes(pngPath);
                if (rawBytes.Length <= PartyAvatar.MaxBytes && PartyAvatar.Create(rawBytes) != null)
                    return rawBytes;

                var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (!source.LoadImage(rawBytes, markNonReadable: false) || source.width < 8 || source.height < 8)
                        return null;
                    Color32[] sourcePixels = source.GetPixels32();
                    int srcW = source.width;
                    int srcH = source.height;
                    int[] sizes = { 128, 96, 80, 64, 48, 32 };
                    foreach (int dim in sizes)
                    {
                        Color32[] resized = srcW == dim && srcH == dim
                            ? sourcePixels
                            : CenterCropAndResize(sourcePixels, srcW, srcH, dim);
                        byte[] encoded = EncodeStrictRgbPng(resized, dim, dim);
                        if (encoded != null && encoded.Length <= PartyAvatar.MaxBytes && PartyAvatar.Create(encoded) != null)
                            return encoded;
                    }
                    return null;
                }
                finally
                {
                    DestroyTexture(source);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                return null;
            }
        }

        internal static byte[] EncodeStrictRgbPng(Color32[] bottomUpPixels, int width, int height)
        {
            if (bottomUpPixels == null || width <= 0 || height <= 0 || bottomUpPixels.Length < width * height)
                return null;
            int stride = width * 3 + 1;
            var raw = new byte[stride * height];
            for (int y = 0; y < height; y++)
            {
                int srcRow = (height - 1 - y) * width;
                int dstRow = y * stride;
                // Sub filter (1) compresses photographic gradients substantially better than None (0).
                raw[dstRow] = 1;
                byte prevR = 0, prevG = 0, prevB = 0;
                for (int x = 0; x < width; x++)
                {
                    Color32 px = bottomUpPixels[srcRow + x];
                    int offset = dstRow + 1 + x * 3;
                    raw[offset] = (byte)(px.r - prevR);
                    raw[offset + 1] = (byte)(px.g - prevG);
                    raw[offset + 2] = (byte)(px.b - prevB);
                    prevR = px.r;
                    prevG = px.g;
                    prevB = px.b;
                }
            }

            byte[] zlib;
            using (var zlibStream = new MemoryStream())
            {
                zlibStream.WriteByte(0x78);
                zlibStream.WriteByte(0x9C);
                using (var deflate = new DeflateStream(zlibStream, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
                    deflate.Write(raw, 0, raw.Length);
                uint a = 1;
                uint b = 0;
                for (int i = 0; i < raw.Length; i++)
                {
                    a = (a + raw[i]) % 65521;
                    b = (b + a) % 65521;
                }
                WriteBigEndian(zlibStream, (b << 16) | a);
                zlib = zlibStream.ToArray();
            }

            using var png = new MemoryStream(zlib.Length + 64);
            png.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
            var ihdr = new byte[13];
            WriteBigEndian(ihdr, 0, (uint)width);
            WriteBigEndian(ihdr, 4, (uint)height);
            ihdr[8] = 8; // 8-bit depth
            ihdr[9] = 2; // RGB
            ihdr[10] = 0;
            ihdr[11] = 0;
            ihdr[12] = 0;
            WritePngChunk(png, 0x49484452u, ihdr);
            WritePngChunk(png, 0x49444154u, zlib);
            WritePngChunk(png, 0x49454E44u, Array.Empty<byte>());
            return png.ToArray();
        }

        private static void WritePngChunk(Stream output, uint type, byte[] data)
        {
            WriteBigEndian(output, (uint)data.Length);
            var typeBytes = new byte[4];
            WriteBigEndian(typeBytes, 0, type);
            output.Write(typeBytes, 0, 4);
            if (data.Length > 0)
                output.Write(data, 0, data.Length);
            uint crc = UpdateCrc(uint.MaxValue, typeBytes);
            crc = UpdateCrc(crc, data);
            WriteBigEndian(output, ~crc);
        }

        private static uint UpdateCrc(uint crc, byte[] bytes)
        {
            for (int i = 0; i < bytes.Length; i++)
            {
                crc ^= bytes[i];
                for (int bit = 0; bit < 8; bit++)
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
            return crc;
        }

        private static void WriteBigEndian(Stream output, uint value)
        {
            output.WriteByte((byte)(value >> 24));
            output.WriteByte((byte)(value >> 16));
            output.WriteByte((byte)(value >> 8));
            output.WriteByte((byte)value);
        }

        private static void WriteBigEndian(byte[] buffer, int offset, uint value)
        {
            buffer[offset] = (byte)(value >> 24);
            buffer[offset + 1] = (byte)(value >> 16);
            buffer[offset + 2] = (byte)(value >> 8);
            buffer[offset + 3] = (byte)value;
        }

        internal static void DestroyTexture(Texture2D texture)
        {
            if (texture == null)
                return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(texture);
            else
                UnityEngine.Object.DestroyImmediate(texture);
        }

        private static Color32[] CenterCropAndResize(Color32[] src, int srcW, int srcH, int targetSize)
        {
            int side = Math.Min(srcW, srcH);
            int ox = (srcW - side) / 2;
            int oy = (srcH - side) / 2;
            var dst = new Color32[targetSize * targetSize];
            float scale = side / (float)targetSize;
            int samplesPerAxis = scale >= 2.0f ? Math.Min(4, Mathf.CeilToInt(scale)) : 1;

            for (int y = 0; y < targetSize; y++)
            {
                for (int x = 0; x < targetSize; x++)
                {
                    if (samplesPerAxis == 1)
                    {
                        float sx = ox + (x + 0.5f) * scale - 0.5f;
                        float sy = oy + (y + 0.5f) * scale - 0.5f;
                        dst[y * targetSize + x] = SampleBilinear(src, srcW, srcH, sx, sy);
                    }
                    else
                    {
                        float r = 0f, g = 0f, b = 0f, a = 0f;
                        int total = samplesPerAxis * samplesPerAxis;
                        float subStep = scale / samplesPerAxis;
                        for (int syIdx = 0; syIdx < samplesPerAxis; syIdx++)
                        {
                            float sy = oy + y * scale + (syIdx + 0.5f) * subStep - 0.5f;
                            for (int sxIdx = 0; sxIdx < samplesPerAxis; sxIdx++)
                            {
                                float sx = ox + x * scale + (sxIdx + 0.5f) * subStep - 0.5f;
                                Color32 c = SampleBilinear(src, srcW, srcH, sx, sy);
                                r += c.r;
                                g += c.g;
                                b += c.b;
                                a += c.a;
                            }
                        }
                        float inv = 1f / total;
                        dst[y * targetSize + x] = new Color32(
                            (byte)Mathf.Clamp(Mathf.RoundToInt(r * inv), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(g * inv), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(b * inv), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(a * inv), 0, 255));
                    }
                }
            }
            return dst;
        }

        private static Color32 SampleBilinear(Color32[] pixels, int w, int h, float fx, float fy)
        {
            fx = Mathf.Clamp(fx, 0f, w - 1.001f);
            fy = Mathf.Clamp(fy, 0f, h - 1.001f);
            int x0 = (int)fx;
            int y0 = (int)fy;
            int x1 = Math.Min(x0 + 1, w - 1);
            int y1 = Math.Min(y0 + 1, h - 1);
            float tx = fx - x0;
            float ty = fy - y0;

            Color32 c00 = pixels[y0 * w + x0];
            Color32 c10 = pixels[y0 * w + x1];
            Color32 c01 = pixels[y1 * w + x0];
            Color32 c11 = pixels[y1 * w + x1];

            float w00 = (1f - tx) * (1f - ty);
            float w10 = tx * (1f - ty);
            float w01 = (1f - tx) * ty;
            float w11 = tx * ty;

            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(c00.r * w00 + c10.r * w10 + c01.r * w01 + c11.r * w11), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(c00.g * w00 + c10.g * w10 + c01.g * w01 + c11.g * w11), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(c00.b * w00 + c10.b * w10 + c01.b * w01 + c11.b * w11), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(c00.a * w00 + c10.a * w10 + c01.a * w01 + c11.a * w11), 0, 255));
        }

        private static Texture2D BuildOctagonMaskedTexture(Color32[] squarePixels, int size)
        {
            var masked = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            float apothem = (size * 0.422f) * 0.92387953f;
            float invSpan = 1f / (2f * apothem);

            for (int y = 0; y < size; y++)
            {
                float dy = y - center;
                float ady = Mathf.Abs(dy);
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float adx = Mathf.Abs(dx);
                    float d = Mathf.Max(Mathf.Max(adx, ady), (adx + ady) * 0.70710678f) - apothem;
                    float coverage = Mathf.Clamp01(0.5f - d);
                    if (coverage <= 0.001f)
                    {
                        masked[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float u = dx * invSpan + 0.5f;
                    float v = dy * invSpan + 0.5f;
                    Color32 c = SampleBilinear(squarePixels, size, size, u * (size - 1), v * (size - 1));
                    byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(c.a * coverage), 0, 255);
                    masked[y * size + x] = new Color32(c.r, c.g, c.b, alpha);
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(masked);
            texture.Apply(false, true);
            return texture;
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OpenFileName
        {
            public int lStructSize;
            public IntPtr hwndOwner;
            public IntPtr hInstance;
            public string lpstrFilter;
            public IntPtr lpstrCustomFilter;
            public int nMaxCustFilter;
            public int nFilterIndex;
            public IntPtr lpstrFile;
            public int nMaxFile;
            public IntPtr lpstrFileTitle;
            public int nMaxFileTitle;
            public string lpstrInitialDir;
            public string lpstrTitle;
            public int Flags;
            public short nFileOffset;
            public short nFileExtension;
            public string lpstrDefExt;
            public IntPtr lCustData;
            public IntPtr lpfnHook;
            public string lpTemplateName;
            public IntPtr pvReserved;
            public int dwReserved;
            public int FlagsEx;
        }

        [DllImport("comdlg32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool GetOpenFileNameW(ref OpenFileName ofn);

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        private static string PickImageFileWindows()
        {
            const int MaxChars = 4096;
            const int OfnPathMustExist = 0x00000800;
            const int OfnFileMustExist = 0x00001000;
            const int OfnNoChangeDir = 0x00000008;
            const int OfnExplorer = 0x00080000;

            IntPtr fileBuffer = Marshal.AllocHGlobal(MaxChars * sizeof(char));
            try
            {
                Marshal.WriteInt16(fileBuffer, 0);
                var ofn = new OpenFileName
                {
                    lStructSize = Marshal.SizeOf<OpenFileName>(),
                    hwndOwner = GetActiveWindow(),
                    lpstrFilter = "图片文件 (*.png;*.jpg;*.jpeg)\0*.png;*.jpg;*.jpeg\0PNG (*.png)\0*.png\0JPEG (*.jpg;*.jpeg)\0*.jpg;*.jpeg\0\0",
                    nFilterIndex = 1,
                    lpstrFile = fileBuffer,
                    nMaxFile = MaxChars,
                    lpstrTitle = "选择自定义头像图片",
                    Flags = OfnPathMustExist | OfnFileMustExist | OfnNoChangeDir | OfnExplorer
                };
                if (!GetOpenFileNameW(ref ofn))
                    return null;
                string selected = Marshal.PtrToStringUni(fileBuffer);
                return string.IsNullOrWhiteSpace(selected) ? null : selected;
            }
            catch (Exception)
            {
                return null;
            }
            finally
            {
                Marshal.FreeHGlobal(fileBuffer);
            }
        }
#endif
    }
}
