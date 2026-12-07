using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WaterTurn
{
    /// <summary>
    /// Renders the "转潮" start-screen title as a pixel-art water glyph simulation:
    /// water shimmers through the strokes, gathers at the bottom edges, drips downward
    /// as glowing cyan droplets, and splashes into concentric ripples on the dark water below.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public sealed class StartTitleWaterView : MonoBehaviour
    {
        const int TexWidth = 320;
        const int TexHeight = 180;
        const int GlyphScale = 2;
        const int WaterTopY = 36;
        const int GlyphTopY = 154;

        static readonly Color32 Transparent = new Color32(0, 0, 0, 0);
        static readonly Color32 WaterDeep = new Color32(3, 13, 25, 255);
        static readonly Color32 WaterShore = new Color32(6, 22, 38, 255);
        static readonly Color32 WaterBandA = new Color32(10, 38, 60, 255);
        static readonly Color32 WaterBandB = new Color32(15, 58, 86, 255);

        static readonly Color32 GlyphDark = new Color32(13, 86, 95, 255);
        static readonly Color32 GlyphMid = new Color32(20, 118, 128, 255);
        static readonly Color32 GlyphBright = new Color32(34, 152, 162, 255);

        static readonly Color32 DropTopColor = new Color32(24, 136, 146, 255);
        static readonly Color32 DropMidColor = new Color32(44, 188, 206, 255);
        static readonly Color32 DropGlowColor = new Color32(118, 245, 255, 255);
        static readonly Color32 SplashCoreColor = new Color32(140, 250, 255, 255);

        static readonly string[] ZhuanRows =
        {
            "....##........##.....",
            "....##........##.....",
            ".########...#######..",
            ".########...#######..",
            "...##........##......",
            "...##........##......",
            "..##........##.......",
            "..##..##..##########.",
            ".#######..##########.",
            ".#######.....##......",
            "....##......##.......",
            "....##......##.......",
            "....##.....########..",
            ".########..########..",
            ".#######.......##....",
            "....##........##.##..",
            "....##.......##..##..",
            "....##...........##..",
            "....##............##.",
            "....#................",
            "....#................",
        };

        static readonly string[] ChaoRows =
        {
            ".........##............",
            ".##......##.......#####",
            ".##...#########..######",
            "..##..#########..##..##",
            ".........##......##..##",
            "......########...##..##",
            "......########...######",
            ".##...##....##...######",
            ".##...########...##..##",
            "..##..########...##..##",
            "......##....##...##..##",
            "......########...######",
            "......########...######",
            ".........##......##..##",
            "..##..#########..##..##",
            ".##...#########..##..##",
            ".##......##......##..##",
            ".##......##.....##...##",
            ".........##.....##...##",
            ".........#..........###",
            ".........#...........#.",
        };

        struct DripEmitter
        {
            public int x;
            public int y;
            public float timer;
            public float interval;
            public float phase;
            public bool large;
        }

        struct Droplet
        {
            public float x;
            public float y;
            public float vy;
            public float targetY;
            public int size;
        }

        struct Ripple
        {
            public float x;
            public float y;
            public float age;
            public float duration;
            public float maxRadiusX;
        }

        struct Sparkle
        {
            public int x;
            public int y;
            public float phase;
            public float speed;
        }

        Texture2D texture;
        Color32[] pixels;
        bool[,] glyphMask;
        int[] shoreHeights;
        float[] columnMeltOffset;

        readonly List<DripEmitter> emitters = new List<DripEmitter>();
        readonly List<Droplet> droplets = new List<Droplet>();
        readonly List<Ripple> ripples = new List<Ripple>();
        readonly List<Sparkle> sparkles = new List<Sparkle>();

        System.Random rng;
        float simTime;
        bool flowingOut;
        float flowOutTime;

        public bool IsFlowComplete => flowingOut && flowOutTime >= 0.55f && droplets.Count == 0;

        public void TriggerFlowDown()
        {
            if (flowingOut) return;
            flowingOut = true;
            flowOutTime = 0f;
            emitters.Clear();
        }

        void Awake()
        {
            rng = new System.Random(20261207);
            texture = new Texture2D(TexWidth, TexHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "StartTitleWaterTex"
            };
            pixels = new Color32[TexWidth * TexHeight];
            glyphMask = new bool[TexWidth, TexHeight];
            shoreHeights = new int[TexWidth];
            columnMeltOffset = new float[TexWidth];
            for (int x = 0; x < TexWidth; x++)
                columnMeltOffset[x] = Mathf.Sin(x * 0.16f) * 4.5f + Mathf.Cos(x * 0.37f) * 2.5f + (float)rng.NextDouble() * 3.5f;

            var raw = GetComponent<RawImage>();
            raw.texture = texture;
            raw.color = Color.white;
            raw.raycastTarget = false;

            BuildGlyphMask();
            BuildShoreline();
            BuildEmitters();
            BuildSparkles();

            // Pre-warm so droplets and ripples are already active on the first frame.
            const float prewarmStep = 1f / 30f;
            for (int i = 0; i < 90; i++)
                StepSimulation(prewarmStep);

            RenderFrame();
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            StepSimulation(dt);
            RenderFrame();
        }

        void OnDestroy()
        {
            if (texture != null)
            {
                Destroy(texture);
                texture = null;
            }
        }

        void BuildGlyphMask()
        {
            int zhuanW = ZhuanRows[0].Length * GlyphScale;
            int chaoW = ChaoRows[0].Length * GlyphScale;
            const int charGap = 8;
            int totalW = zhuanW + charGap + chaoW;
            int startX = (TexWidth - totalW) / 2;

            StampGlyph(ZhuanRows, startX, GlyphTopY);
            StampGlyph(ChaoRows, startX + zhuanW + charGap, GlyphTopY);
        }

        void StampGlyph(string[] rows, int originX, int topY)
        {
            for (int r = 0; r < rows.Length; r++)
            {
                string row = rows[r];
                for (int c = 0; c < row.Length; c++)
                {
                    if (row[c] != '#') continue;
                    int px = originX + c * GlyphScale;
                    int pyTop = topY - r * GlyphScale;
                    for (int dy = 0; dy < GlyphScale; dy++)
                    {
                        for (int dx = 0; dx < GlyphScale; dx++)
                        {
                            int x = px + dx;
                            int y = pyTop - dy;
                            if (x >= 0 && x < TexWidth && y >= 0 && y < TexHeight)
                                glyphMask[x, y] = true;
                        }
                    }
                }
            }
        }

        void BuildShoreline()
        {
            for (int x = 0; x < TexWidth; x++)
            {
                float nx = x / (float)TexWidth;
                float edge = Mathf.Max(0f, 1f - nx * 4.5f) + Mathf.Max(0f, (nx - 0.78f) * 4.5f);
                float ridge = Mathf.Sin(x * 0.11f) * 2.2f + Mathf.Cos(x * 0.27f) * 1.4f;
                shoreHeights[x] = Mathf.Clamp(Mathf.RoundToInt(WaterTopY - 2 + edge * 14f + ridge * edge), WaterTopY - 4, WaterTopY + 14);
            }
        }

        void BuildEmitters()
        {
            for (int x = 1; x < TexWidth - 1; x++)
            {
                for (int y = WaterTopY + 10; y < TexHeight - 1; y++)
                {
                    if (!glyphMask[x, y] || glyphMask[x, y - 1]) continue;

                    // Thin out adjacent emitters so drips stay organic rather than forming a solid curtain.
                    bool isStrokeTip = !glyphMask[x, y - 2] && (!glyphMask[x - 1, y - 1] || !glyphMask[x + 1, y - 1]);
                    if (!isStrokeTip && (x % 3 != 0)) continue;

                    float interval = isStrokeTip
                        ? Mathf.Lerp(2.0f, 3.8f, (float)rng.NextDouble())
                        : Mathf.Lerp(3.6f, 6.8f, (float)rng.NextDouble());

                    emitters.Add(new DripEmitter
                    {
                        x = x,
                        y = y,
                        timer = (float)rng.NextDouble() * interval,
                        interval = interval,
                        phase = (float)rng.NextDouble() * Mathf.PI * 2f,
                        large = isStrokeTip && rng.NextDouble() < 0.45
                    });
                }
            }
        }

        void BuildSparkles()
        {
            int[] xs = { 48, 96, 160, 214, 258 };
            int[] ys = { 8, 18, 12, 24, 14 };
            for (int i = 0; i < xs.Length; i++)
            {
                sparkles.Add(new Sparkle
                {
                    x = xs[i],
                    y = ys[i],
                    phase = i * 1.3f,
                    speed = 1.6f + i * 0.35f
                });
            }
        }

        void StepSimulation(float dt)
        {
            simTime += dt;

            if (flowingOut)
            {
                flowOutTime += dt;
                const float meltDuration = 0.52f;
                float meltProgress = Mathf.Clamp01(flowOutTime / meltDuration);
                float baseFrontY = Mathf.Lerp(GlyphTopY - 46f, GlyphTopY + 8f, meltProgress);

                for (int x = 0; x < TexWidth; x++)
                {
                    float frontY = baseFrontY + columnMeltOffset[x];
                    for (int y = WaterTopY + 10; y <= GlyphTopY; y++)
                    {
                        if (!glyphMask[x, y] || y > frontY) continue;
                        glyphMask[x, y] = false;
                        if (droplets.Count < 800 && rng.NextDouble() < 0.72)
                        {
                            droplets.Add(new Droplet
                            {
                                x = x + ((float)rng.NextDouble() - 0.5f) * 0.8f,
                                y = y,
                                vy = Mathf.Lerp(26f, 56f, (float)rng.NextDouble()),
                                targetY = Mathf.Lerp(10f, WaterTopY - 4f, (float)rng.NextDouble()),
                                size = rng.NextDouble() < 0.22 ? 2 : 1
                            });
                        }
                    }
                }
            }

            for (int i = 0; i < emitters.Count; i++)
            {
                var e = emitters[i];
                e.timer += dt;
                if (e.timer >= e.interval)
                {
                    e.timer -= e.interval;
                    e.interval = Mathf.Lerp(2.4f, 5.8f, (float)rng.NextDouble());
                    if (droplets.Count < 16)
                    {
                        droplets.Add(new Droplet
                        {
                            x = e.x,
                            y = e.y - 1f,
                            vy = Mathf.Lerp(10f, 18f, (float)rng.NextDouble()),
                            targetY = Mathf.Lerp(12f, WaterTopY - 10f, (float)rng.NextDouble()),
                            size = e.large && rng.NextDouble() < 0.5 ? 2 : 1
                        });
                    }
                }
                emitters[i] = e;
            }

            float gravity = flowingOut ? 245f : 88f;
            int maxRipples = flowingOut ? 28 : 7;
            for (int i = droplets.Count - 1; i >= 0; i--)
            {
                var d = droplets[i];
                d.vy += gravity * dt;
                d.y -= d.vy * dt;
                if (d.y <= d.targetY)
                {
                    if (ripples.Count < maxRipples && (!flowingOut || rng.NextDouble() < 0.16))
                    {
                        ripples.Add(new Ripple
                        {
                            x = d.x,
                            y = d.targetY,
                            age = 0f,
                            duration = d.size > 1 ? 1.45f : 1.05f,
                            maxRadiusX = d.size > 1 ? Mathf.Lerp(20f, 30f, (float)rng.NextDouble()) : Mathf.Lerp(11f, 18f, (float)rng.NextDouble())
                        });
                    }
                    droplets.RemoveAt(i);
                }
                else
                {
                    droplets[i] = d;
                }
            }

            for (int i = ripples.Count - 1; i >= 0; i--)
            {
                var r = ripples[i];
                r.age += dt;
                if (r.age >= r.duration)
                    ripples.RemoveAt(i);
                else
                    ripples[i] = r;
            }
        }

        void RenderFrame()
        {
            Array.Fill(pixels, Transparent);

            RenderWaterSurface();
            RenderRipples();
            RenderSparkles();
            RenderGlyphs();
            RenderHangingDrips();
            RenderDroplets();

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
        }

        void RenderWaterSurface()
        {
            for (int y = 0; y < WaterTopY + 14; y++)
            {
                for (int x = 0; x < TexWidth; x++)
                {
                    if (y > shoreHeights[x]) continue;

                    if (y > WaterTopY)
                    {
                        SetPixel(x, y, WaterShore);
                        continue;
                    }

                    // Horizontal pixel wave bands drifting slowly across the water.
                    float waveA = Mathf.Sin(x * 0.085f + y * 0.65f + simTime * 1.1f);
                    float waveB = Mathf.Cos(x * 0.045f - y * 0.9f - simTime * 0.7f);
                    float band = waveA * 0.6f + waveB * 0.4f;

                    Color32 color = WaterDeep;
                    if (band > 0.58f && (y % 3 != 0))
                        color = WaterBandB;
                    else if (band > 0.22f && (y % 2 == 0))
                        color = WaterBandA;

                    SetPixel(x, y, color);
                }
            }
        }

        void RenderRipples()
        {
            for (int i = 0; i < ripples.Count; i++)
            {
                var r = ripples[i];
                float p = Mathf.Clamp01(r.age / r.duration);
                float fade = 1f - p;

                // Splash column right after impact.
                if (r.age < 0.22f)
                {
                    int splashH = r.age < 0.1f ? 3 : 2;
                    int cx = Mathf.RoundToInt(r.x);
                    int cy = Mathf.RoundToInt(r.y);
                    for (int sy = 0; sy < splashH; sy++)
                        BlendPixel(cx, cy + sy, SplashCoreColor, 1f - r.age / 0.22f);
                }

                // Primary outer ring + trailing inner ring.
                DrawPixelEllipse(r.x, r.y, Mathf.Lerp(2f, r.maxRadiusX, EaseOut(p)), fade * 0.95f);
                if (p > 0.18f)
                {
                    float p2 = (p - 0.18f) / 0.82f;
                    DrawPixelEllipse(r.x, r.y, Mathf.Lerp(1.5f, r.maxRadiusX * 0.65f, EaseOut(p2)), (1f - p2) * 0.72f);
                }
            }
        }

        void DrawPixelEllipse(float cx, float cy, float rx, float alpha)
        {
            if (alpha <= 0.04f || rx < 1f) return;
            float ry = Mathf.Max(1f, rx * 0.27f);
            int steps = Mathf.Max(16, Mathf.CeilToInt(rx * 5f));
            Color32 ringColor = Color32.Lerp(WaterBandB, DropGlowColor, Mathf.Clamp01(alpha));

            for (int s = 0; s < steps; s++)
            {
                float a = s * (Mathf.PI * 2f / steps);
                int px = Mathf.RoundToInt(cx + Mathf.Cos(a) * rx);
                int py = Mathf.RoundToInt(cy + Mathf.Sin(a) * ry);
                if (py >= 0 && py <= WaterTopY)
                    BlendPixel(px, py, ringColor, alpha);
            }
        }

        void RenderSparkles()
        {
            for (int i = 0; i < sparkles.Count; i++)
            {
                var s = sparkles[i];
                float pulse = 0.5f + 0.5f * Mathf.Sin(simTime * s.speed + s.phase);
                if (pulse > 0.35f)
                    BlendPixel(s.x, s.y, DropGlowColor, (pulse - 0.35f) / 0.65f);
            }
        }

        void RenderGlyphs()
        {
            for (int y = WaterTopY; y < TexHeight; y++)
            {
                for (int x = 0; x < TexWidth; x++)
                {
                    if (!glyphMask[x, y]) continue;

                    // Subtle downward-flowing water caustic bands inside the characters.
                    float flow = Mathf.Sin(y * 0.32f + simTime * 3.4f + Mathf.Sin(x * 0.18f) * 1.6f);
                    float shimmer = Mathf.Cos(x * 0.22f - y * 0.18f + simTime * 1.9f);
                    float v = flow * 0.65f + shimmer * 0.35f;

                    Color32 c = GlyphMid;
                    if (v > 0.45f) c = GlyphBright;
                    else if (v < -0.45f) c = GlyphDark;

                    SetPixel(x, y, c);
                }
            }
        }

        void RenderHangingDrips()
        {
            for (int i = 0; i < emitters.Count; i++)
            {
                var e = emitters[i];
                float fill = e.timer / Mathf.Max(0.1f, e.interval);
                int dripLen = fill > 0.82f ? 3 : fill > 0.52f ? 2 : fill > 0.25f ? 1 : 0;
                if (dripLen == 0) continue;

                for (int dy = 1; dy <= dripLen; dy++)
                {
                    Color32 c = dy == dripLen ? DropMidColor : GlyphMid;
                    SetPixel(e.x, e.y - dy, c);
                }
            }
        }

        void RenderDroplets()
        {
            for (int i = 0; i < droplets.Count; i++)
            {
                var d = droplets[i];
                int px = Mathf.RoundToInt(d.x);
                int py = Mathf.RoundToInt(d.y);

                float fallProgress = Mathf.InverseLerp(GlyphTopY - 40f, WaterTopY, d.y);
                Color32 c = fallProgress < 0.5f
                    ? Color32.Lerp(DropTopColor, DropMidColor, fallProgress * 2f)
                    : Color32.Lerp(DropMidColor, DropGlowColor, (fallProgress - 0.5f) * 2f);

                for (int dy = 0; dy < d.size; dy++)
                    for (int dx = 0; dx < d.size; dx++)
                        SetPixel(px + dx, py + dy, c);

                // Faint vertical trail pixel above fast-falling droplets.
                if (d.vy > 42f)
                {
                    BlendPixel(px, py + d.size, DropTopColor, 0.45f);
                    if (flowingOut && d.vy > 85f)
                        BlendPixel(px, py + d.size + 1, DropTopColor, 0.25f);
                }
            }
        }

        void SetPixel(int x, int y, Color32 color)
        {
            if ((uint)x >= TexWidth || (uint)y >= TexHeight) return;
            pixels[y * TexWidth + x] = color;
        }

        void BlendPixel(int x, int y, Color32 color, float alpha)
        {
            if ((uint)x >= TexWidth || (uint)y >= TexHeight) return;
            int idx = y * TexWidth + x;
            Color32 dst = pixels[idx];
            float a = Mathf.Clamp01(alpha);
            if (dst.a == 0)
            {
                pixels[idx] = new Color32(color.r, color.g, color.b, (byte)Mathf.RoundToInt(255f * a));
                return;
            }
            pixels[idx] = Color32.Lerp(dst, color, a);
            pixels[idx].a = 255;
        }

        static float EaseOut(float t) => 1f - (1f - t) * (1f - t);
    }
}
