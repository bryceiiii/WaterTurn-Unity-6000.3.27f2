using System.Collections.Generic;
using UnityEngine;

namespace WaterTurn
{
    /// <summary>
    /// Procedural sprites the hub needs: soft glows, rings and the pearl used by
    /// the chapter overlay and the tide heart. Everything is generated once and
    /// cached; nothing here is imported from disk.
    /// </summary>
    public static class HubArt
    {
        static Sprite circle, glow, ring, pearl;

        // The project runs with domain reload disabled, so these statics outlive
        // the objects Unity destroys when play mode stops; the cache is dropped
        // on play-mode entry to avoid handing out destroyed sprites.
        static readonly List<Sprite> madeSprites = new List<Sprite>();
        static readonly List<Texture2D> madeTextures = new List<Texture2D>();

        public static Sprite Circle => circle != null ? circle : circle = MakeCircle(32);
        public static Sprite Glow => glow != null ? glow : glow = MakeGlow(128);
        public static Sprite Ring => ring != null ? ring : ring = MakeRing(128, .055f);
        public static Sprite Pearl => pearl != null ? pearl : pearl = MakePearl();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => ClearCache();

        public static void ClearCache()
        {
            for (int i = 0; i < madeSprites.Count; i++) Release(madeSprites[i]);
            for (int i = 0; i < madeTextures.Count; i++) Release(madeTextures[i]);
            madeSprites.Clear();
            madeTextures.Clear();
            circle = glow = ring = pearl = null;
        }

        // "== null" is Unity's overload, so objects destroyed at the end of the
        // previous play session are skipped instead of throwing.
        static void Release(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        static Texture2D NewTex(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
        }

        static Sprite SpriteFrom(Texture2D tex)
        {
            var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100f);
            sprite.hideFlags = HideFlags.DontSave;
            madeTextures.Add(tex);
            madeSprites.Add(sprite);
            return sprite;
        }

        static Color32 Clear => new Color32(0, 0, 0, 0);

        static Sprite MakeCircle(int size)
        {
            var tex = NewTex(size, size);
            var px = new Color32[size * size];
            float c = (size - 1) * .5f, rad = size * .5f - .5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                float a = Mathf.Clamp01(rad - d + .5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            return SpriteFrom(tex);
        }

        static Sprite MakeGlow(int size)
        {
            var tex = NewTex(size, size);
            var px = new Color32[size * size];
            float c = (size - 1) * .5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) / c;
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.4f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            return SpriteFrom(tex);
        }

        static Sprite MakeRing(int size, float thickness)
        {
            var tex = NewTex(size, size);
            var px = new Color32[size * size];
            float c = (size - 1) * .5f, rad = size * .5f - 1f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) / rad;
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - .82f) / thickness);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            return SpriteFrom(tex);
        }

        static Sprite MakePearl()
        {
            const int size = 64;
            var tex = NewTex(size, size);
            var px = new Color32[size * size];
            float cx = size * .5f, cy = size * .5f, rad = size * .46f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - cx, dy = y - cy;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / rad;
                if (d > 1f) { px[y * size + x] = Clear; continue; }
                // Offset highlight towards the upper-left, like the water pearl.
                float hl = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), new Vector2(cx - 7, cy + 7)) / (rad * .85f));
                Color col = Color.Lerp(new Color(0.85f, .77f, .60f), Color.white, Mathf.Pow(1f - d, .7f));
                col = Color.Lerp(col, new Color(1f, .98f, .92f), hl * .8f);
                col.a = 1f;
                px[y * size + x] = col;
            }
            // A little cold iridescence at the lower-right.
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - cx, dy = y - cy;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / rad;
                if (d > 1f) continue;
                float iri = Mathf.Clamp01((dx / rad) * .5f - (dy / rad) * .5f);
                if (iri <= 0f) continue;
                var col = (Color)px[y * size + x];
                col = Color.Lerp(col, new Color(.70f, .86f, 1f), iri * .22f);
                px[y * size + x] = col;
            }
            tex.SetPixels32(px); tex.Apply();
            return SpriteFrom(tex);
        }
    }
}
