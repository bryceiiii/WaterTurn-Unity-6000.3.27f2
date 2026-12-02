using UnityEngine;

namespace WaterTurn
{
    /// <summary>
    /// 吸水海绵的程序化精灵：项目里还没有海绵素材，这里用像素点现画一块。
    /// 24×24、Point 过滤，放大到一格时和 PunyDungeon 的像素地板是同一档次。
    ///
    /// 两张图，对应海绵的两种状态：
    /// - <see cref="Dry"/>：暖黄、气孔是干的深色小洞，只有三个孔底留一点水光（「它碰过水」）。
    ///   关卡开局用它，玩家看到的是一块「还没喝饱」的海绵。
    /// - <see cref="Wet"/>：整体转成湿青灰、孔洞全部灌满亮水色、外沿压一道水痕，
    ///   并且比干的时候更圆更鼓——吸过水之后它就一直保持这个状态。
    ///
    /// 只换贴图不动尺寸：轮廓完全一致，所以吸水那一刻换成湿图不会有位移跳动。
    /// 和 <see cref="HubArt"/> 一样只生成一次并缓存；域重载关闭时缓存要在进 Play 前清掉。
    /// </summary>
    public static class SpongeArt
    {
        const int Size = 24;
        const int FrameCount = 6;
        const string ResourcePrefix = "Art/Sponge/sponge_";

        static Sprite[] frames;
        static Sprite[] absorbFrames;
        static Sprite proceduralDry;
        static Sprite proceduralWet;
        static Texture2D dryTexture;
        static Texture2D wetTexture;

        /// <summary>干海绵（关卡开局的样子）。</summary>
        public static Sprite Dry => EnsureFrames()[0];

        /// <summary>吸水过程动画（4 帧：压扁吸液 → 拉长浸润 → 饱胀 → 回弹）。</summary>
        public static Sprite[] AbsorbFrames
        {
            get
            {
                EnsureFrames();
                return absorbFrames;
            }
        }

        /// <summary>吸饱水的海绵（喝过一格水之后永久保持）。</summary>
        public static Sprite Wet => EnsureFrames()[FrameCount - 1];

        public static Sprite Sponge => Dry;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => ClearCache();

        static Sprite[] EnsureFrames()
        {
            if (frames != null) return frames;

            frames = new Sprite[FrameCount];
            for (int i = 0; i < FrameCount; i++)
                frames[i] = Resources.Load<Sprite>(ResourcePrefix + (i + 1));

            if (frames[0] == null) frames[0] = proceduralDry != null ? proceduralDry : proceduralDry = Make(false);
            if (frames[FrameCount - 1] == null)
                frames[FrameCount - 1] = proceduralWet != null ? proceduralWet : proceduralWet = Make(true);
            for (int i = 1; i < FrameCount - 1; i++)
                if (frames[i] == null) frames[i] = i < FrameCount - 2 ? frames[0] : frames[FrameCount - 1];

            absorbFrames = new[] { frames[1], frames[2], frames[3], frames[4] };
            return frames;
        }

        public static void ClearCache()
        {
            Release(proceduralDry);
            Release(proceduralWet);
            Release(dryTexture);
            Release(wetTexture);
            frames = null;
            absorbFrames = null;
            proceduralDry = null;
            proceduralWet = null;
            dryTexture = null;
            wetTexture = null;
        }

        static void Release(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        static Sprite Make(bool soaked)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[Size * Size];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 0);

            // 干：暖黄；湿：青灰。湿态整体压暗一档，水色才亮得出来。
            var top = soaked ? new Color32(126, 158, 132, 255) : new Color32(219, 199, 132, 255);
            var low = soaked ? new Color32(84, 112, 96, 255) : new Color32(171, 147, 88, 255);
            var soakedTint = new Color32(116, 133, 100, 255);
            var rim = soaked ? new Color32(30, 46, 40, 255) : new Color32(50, 41, 23, 255);
            var pore = soaked ? new Color32(58, 86, 78, 255) : new Color32(88, 74, 42, 255);
            var poreWet = soaked ? new Color32(150, 224, 220, 255) : new Color32(112, 176, 172, 255);
            var lit = soaked ? new Color32(198, 226, 214, 255) : new Color32(248, 236, 186, 255);

            float cx = (Size - 1) * .5f, cy = Size * .47f;
            const float rx = 9.8f, ry = 8.2f;

            bool Inside(int x, int y)
            {
                // 圆角方块：海绵是压扁的一块，不是球。指数越高越方。
                float dx = Mathf.Abs(x - cx) / rx;
                float dy = Mathf.Abs(y - cy) / ry;
                float d = Mathf.Pow(dx, 4f) + Mathf.Pow(dy, 3.4f);
                // 边缘按坐标抖一格，轮廓就不会像一块贴图方块；底面保持平，海绵是坐在格子上的。
                float jitter = y < 6 || (Hash(x * 7 + y * 13) % 100) >= 16 ? 1f : 1.05f;
                return d <= jitter;
            }

            // 1. 海绵本体：上亮下沉，下半截透出水的颜色。
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                if (!Inside(x, y)) continue;
                float down = Mathf.InverseLerp(cy + ry, cy - ry, y);   // 0 = 顶, 1 = 底
                var c = Color32.Lerp(top, low, down * .75f);
                // 干态只有贴着地面的下半截被水泡过；湿态整块都已经喝透。
                float soak = soaked ? 1f : Mathf.Clamp01((5f - y) / 4f);
                if (soak > 0f) c = Color32.Lerp(c, soakedTint, soak * (soaked ? .45f : .9f));
                // 右下再压一层，别让整块摊平。
                float shade = Mathf.Clamp01(((x - cx) + (cy - y)) / (Size * 1.2f));
                c = Color32.Lerp(c, new Color32(120, 104, 64, 255), shade * .26f);
                px[y * Size + x] = c;
            }

            // 2. 气孔：一排排松散的 1–2 像素小洞（洗澡海绵那种），越靠下越少。
            int[,] holes =
            {
                {7, 13, 0}, {10, 15, 0}, {14, 14, 1}, {17, 15, 0}, {6, 10, 0},
                {9, 11, 0}, {13, 10, 0}, {16, 9, 0}, {19, 12, 0}, {8, 16, 0},
                {12, 17, 0}, {15, 18, 0}, {11, 7, 0}, {17, 18, 0},
            };
            for (int i = 0; i < holes.GetLength(0); i++)
            {
                int hx = holes[i, 0], hy = holes[i, 1], r = holes[i, 2];
                for (int oy = -r; oy <= r; oy++)
                for (int ox = -r; ox <= r; ox++)
                {
                    int x2 = hx + ox, y2 = hy + oy;
                    if (x2 < 0 || y2 < 0 || x2 >= Size || y2 >= Size) continue;
                    if (!Inside(x2, y2)) continue;
                    px[y2 * Size + x2] = pore;
                }
            }
            if (soaked)
            {
                // 喝饱了：每个孔都灌满水光，一眼能数出「它把这些水存在身上」。
                for (int i = 0; i < holes.GetLength(0); i++)
                {
                    int hx = holes[i, 0], hy = holes[i, 1];
                    if (!Inside(hx, hy)) continue;
                    px[hy * Size + hx] = poreWet;
                }
            }
            else
            {
                // 三个孔底留水光，说明它以前喝过水。
                px[14 * Size + 14] = poreWet;
                px[11 * Size + 9] = poreWet;
                px[18 * Size + 15] = poreWet;
            }

            // 3. 描边 + 上沿亮边：贴着轮廓走一圈，让海绵从黄土地上立起来。
            var stroke = (Color32[]) px.Clone();
            for (int y = 1; y < Size - 1; y++)
            for (int x = 1; x < Size - 1; x++)
            {
                if (!Inside(x, y)) continue;
                if (Inside(x - 1, y) && Inside(x + 1, y) && Inside(x, y - 1) && Inside(x, y + 1)) continue;
                // 只有上半圈的顶边给亮色，其余走到深描边——底部再亮就像浮在地上。
                bool topEdge = !Inside(x, y + 1) && y > cy;
                stroke[y * Size + x] = topEdge ? lit : rim;
            }
            px = stroke;

            // 4. 底部：往地上瘫一圈阴影，再滴两点水光。
            for (int x = 0; x < Size; x++)
            for (int y = 2; y < 4; y++)
            {
                if (!Inside(x, y) || !Inside(x, y + 1)) continue;
                px[y * Size + x] = Color32.Lerp(px[y * Size + x], rim, .5f);
            }
            if (soaked)
            {
                // 湿态在底边挤出三滴水：水从孔里被挤出来的那种感觉。
                px[1 * Size + 8] = poreWet;
                px[0 * Size + 9] = poreWet;
                px[1 * Size + 15] = poreWet;
                px[2 * Size + 16] = new Color32(120, 196, 192, 255);
            }

            tex.SetPixels32(px);
            tex.Apply();
            if (soaked) wetTexture = tex;
            else dryTexture = tex;
            var sprite = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(.5f, .5f), 100f);
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        static int Hash(int value)
        {
            unchecked
            {
                value = (value ^ 61) ^ (value >> 16);
                value += value << 3;
                value ^= value >> 4;
                value *= 0x27d4eb2d;
                value ^= value >> 15;
                return value & 0x7fffffff;
            }
        }
    }
}
