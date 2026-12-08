using UnityEngine;

namespace WaterTurn
{
    /// <summary>Which way the fish art is drawn to face.</summary>
    public enum FishFacing
    {
        Right = 0,
        Left = 1,
        Up = 2,
        Down = 3,
    }

    /// <summary>
    /// The hand-drawn pixel fish, imported from the Aseprite project under
    /// Assets/Resources/Art/Fish.  Swim frames are 48x48, four per direction at
    /// 110 ms each; every direction also has a six-frame idle hover and a death
    /// set.  The jump sets are imported too but not played yet.
    /// </summary>
    public static class FishArt
    {
        public const int FrameCount = 4;
        public const float FrameSeconds = .110f;
        public const float FramePixels = 48f;

        static readonly string[] Names = {"right", "left", "up", "down"};
        static readonly Sprite[][] swim = new Sprite[4][];
        static readonly Sprite[][] jump = new Sprite[4][];
        static readonly Sprite[][] idle = new Sprite[4][];
        static bool swimReady;
        static bool idleReady;

        public const int IdleFrameCount = 6;

        /// <summary>
        /// Idle timing straight from the tag: 220/180/320 twice, about 1.44 s a
        /// loop.  Two slow holds with a quicker beat between them — a uniform
        /// frame time makes the hover read as a mechanical jitter.
        /// </summary>
        public static readonly float[] IdleSeconds = {.22f, .18f, .32f, .22f, .18f, .32f};

        public static float IdleTotalSeconds
        {
            get
            {
                float total = 0f;
                foreach (float seconds in IdleSeconds) total += seconds;
                return total;
            }
        }

        /// <summary>The single death set: hit, twitch, belly-up, drift, sink, vanish.</summary>
        static Sprite[] death;
        static bool deathReady;

        /// <summary>Per-frame durations of the death set, straight from the Aseprite tags.</summary>
        public static readonly float[] DeathSeconds = {.07f, .07f, .07f, .07f, .07f, .08f};

        public const int DeathFrameCount = 6;

        /// <summary>Whole death animation, about 1.08 s.</summary>
        public static float DeathTotalSeconds
        {
            get
            {
                float total = 0f;
                foreach (float seconds in DeathSeconds) total += seconds;
                return total;
            }
        }

        /// <summary>True once every swim frame has been found in Resources.</summary>
        public static bool Ready => swimReady;

        public static Sprite[] Swim(FishFacing facing)
        {
            if (!swimReady) swimReady = LoadSet(swim, "swim");
            return swim[(int)facing];
        }

        public static Sprite[] Jump(FishFacing facing)
        {
            var set = jump[(int)facing];
            if (set == null || set.Length == 0 || set[0] == null) LoadSet(jump, "jump");
            return jump[(int)facing];
        }

        /// <summary>The six-frame hover, one set per facing.</summary>
        public static Sprite[] Idle(FishFacing facing)
        {
            if (!idleReady) idleReady = LoadFrames(idle, "idle", IdleFrameCount);
            return idle[(int)facing];
        }

        /// <summary>
        /// The death frames. They are drawn facing right; mirror the Image for a
        /// left-facing death (the art pack has one arrow for this set by design).
        /// </summary>
        public static Sprite[] Death()
        {
            if (!deathReady)
            {
                var frames = new Sprite[DeathFrameCount];
                bool complete = true;
                for (int i = 0; i < DeathFrameCount; i++)
                {
                    frames[i] = Resources.Load<Sprite>("Art/Fish/death_" + i);
                    if (frames[i] == null) complete = false;
                }
                death = frames;
                deathReady = complete;
                if (!complete)
                    Debug.LogWarning("WaterTurn: 小鱼死亡动画缺失（Art/Fish/death_0..5）。");
            }
            return death;
        }

        /// <summary>The six-frame joyful bounce set for returning to the Tidal Hall.</summary>
        static Sprite[] bounce;
        static bool bounceReady;

        public const int BounceFrameCount = 6;
        public static readonly float[] BounceSeconds = { .07f, .075f, .075f, .075f, .075f, .075f };

        public static float BounceTotalSeconds
        {
            get
            {
                float total = 0f;
                foreach (float seconds in BounceSeconds) total += seconds;
                return total;
            }
        }

        public static Sprite[] Bounce()
        {
            if (!bounceReady)
            {
                var frames = new Sprite[BounceFrameCount];
                bool complete = true;
                for (int i = 0; i < BounceFrameCount; i++)
                {
                    frames[i] = Resources.Load<Sprite>("Art/Fish/Bounce/bounce_right_" + i);
                    if (frames[i] == null) complete = false;
                }
                bounce = frames;
                bounceReady = complete;
                if (!complete)
                    Debug.LogWarning("WaterTurn: 小鱼弹跳动画缺失（Art/Fish/Bounce/bounce_right_0..5）。");
            }
            return bounce;
        }

        /// <summary>Ten frames (~1.69 s): belly-up unconscious, struggle roll, snap upright, settle into idle_right_0.</summary>
        static Sprite[] wakeUp;
        static bool wakeUpReady;

        public const int WakeUpFrameCount = 10;
        public const int WakeUpFlipFrame = 5;
        public static readonly float[] WakeUpSeconds =
            { .24f, .24f, .22f, .15f, .12f, .11f, .12f, .14f, .17f, .18f };

        public static float WakeUpTotalSeconds
        {
            get
            {
                float total = 0f;
                foreach (float seconds in WakeUpSeconds) total += seconds;
                return total;
            }
        }

        public static Sprite[] WakeUp()
        {
            if (!wakeUpReady)
            {
                var frames = new Sprite[WakeUpFrameCount];
                bool complete = true;
                for (int i = 0; i < WakeUpFrameCount; i++)
                {
                    frames[i] = Resources.Load<Sprite>("Art/Fish/WakeUp/wakeup_right_" + i);
                    if (frames[i] == null) complete = false;
                }
                wakeUp = frames;
                wakeUpReady = complete;
                if (!complete)
                    Debug.LogWarning("WaterTurn: 小鱼醒来动画缺失（Art/Fish/WakeUp/wakeup_right_0..9）。");
            }
            return wakeUp;
        }

        /// <summary>Current animation frame for a running clock, in seconds.</summary>
        public static int FrameAt(float seconds) =>
            Mathf.FloorToInt(seconds / FrameSeconds) % FrameCount;

        /// <summary>Idle frame for a running clock, honouring the per-frame holds.</summary>
        public static int IdleFrameAt(float seconds)
        {
            float total = IdleTotalSeconds;
            if (total <= 0f) return 0;
            float time = Mathf.Repeat(seconds, total);
            for (int i = 0; i < IdleFrameCount; i++)
            {
                if (time < IdleSeconds[i]) return i;
                time -= IdleSeconds[i];
            }
            return IdleFrameCount - 1;
        }

        /// <summary>
        /// Start time of one idle frame. A one-off animation that ends on the pose
        /// of idle frame N hands back at that frame's start, so the idle loop
        /// continues instead of popping to frame 0.
        /// </summary>
        public static float IdleFrameStart(int index)
        {
            float time = 0f;
            for (int i = 0; i < index && i < IdleFrameCount; i++) time += IdleSeconds[i];
            return time;
        }

        // ------------------------------------------------------------ bubbles
        /// <summary>Ten frames, one second: a burst from the mouth while idling sideways.</summary>
        public const int BubbleFrameCount = 10;
        public static readonly float[] BubbleSeconds =
            {.10f, .10f, .10f, .10f, .10f, .10f, .10f, .10f, .10f, .10f};

        public static float BubbleTotalSeconds => .10f * BubbleFrameCount;

        static Sprite[] bubbleRight, bubbleLeft;
        static bool bubbleReady;

        /// <summary>Bubble burst for a side facing. Null for up/down: the art only exists sideways.</summary>
        public static Sprite[] Bubble(FishFacing facing)
        {
            if (!bubbleReady)
            {
                bubbleRight = LoadSide("bubble", "right", BubbleFrameCount);
                bubbleLeft = LoadSide("bubble", "left", BubbleFrameCount);
                bubbleReady = bubbleRight != null && bubbleLeft != null;
            }
            if (facing == FishFacing.Right) return bubbleRight;
            if (facing == FishFacing.Left) return bubbleLeft;
            return null;
        }

        // --------------------------------------------------------------- dozing
        /// <summary>Twelve frames, ~2.2 s: eyes drift shut, hold, open again.</summary>
        public const int DozeFrameCount = 12;
        public static readonly float[] DozeSeconds =
            {.13f, .13f, .16f, .20f, .26f, .26f, .26f, .26f, .16f, .13f, .13f, .13f};

        public static float DozeTotalSeconds => .13f + .13f + .16f + .20f + .26f * 4f + .16f + .13f * 3f;

        static Sprite[] dozeUp, dozeDown;
        static bool dozeReady;

        /// <summary>Doze for an up/down facing. Null sideways: the art only exists top-down.</summary>
        public static Sprite[] Doze(FishFacing facing)
        {
            if (!dozeReady)
            {
                dozeUp = LoadSide("doze", "up", DozeFrameCount);
                dozeDown = LoadSide("doze", "down", DozeFrameCount);
                dozeReady = dozeUp != null && dozeDown != null;
            }
            if (facing == FishFacing.Up) return dozeUp;
            if (facing == FishFacing.Down) return dozeDown;
            return null;
        }

        /// <summary>
        /// Which idle frame the last bubble frame matches (pixel-identical to
        /// idle_*_3), and which one the last doze frame matches (idle_*_5).
        /// </summary>
        public const int BubbleReturnIdleFrame = 3;
        public const int DozeReturnIdleFrame = 5;

        /// <summary>Loads one facing of a one-off set; null when any frame is missing.</summary>
        static Sprite[] LoadSide(string kind, string facing, int count)
        {
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                frames[i] = Resources.Load<Sprite>("Art/Fish/" + kind + "_" + facing + "_" + i);
                if (frames[i] == null)
                {
                    Debug.LogWarning("WaterTurn: 小鱼素材缺失 " + kind + "_" + facing + "_" + i);
                    return null;
                }
            }
            return frames;
        }

        /// <summary>Frame index for an unevenly timed, non-looping set (clamped to the last frame).</summary>
        public static int OnceFrameAt(float seconds, float[] durations)
        {
            if (durations == null || durations.Length == 0) return 0;
            float t = seconds;
            for (int i = 0; i < durations.Length; i++)
            {
                if (t < durations[i]) return i;
                t -= durations[i];
            }
            return durations.Length - 1;
        }

        public static FishFacing FacingOf(Vector2 velocity, FishFacing fallback)
        {
            if (velocity.sqrMagnitude < 1f) return fallback;
            if (Mathf.Abs(velocity.x) >= Mathf.Abs(velocity.y))
                return velocity.x >= 0 ? FishFacing.Right : FishFacing.Left;
            return velocity.y >= 0 ? FishFacing.Up : FishFacing.Down;
        }

        static bool LoadSet(Sprite[][] sets, string kind) => LoadFrames(sets, kind, FrameCount);

        static bool LoadFrames(Sprite[][] sets, string kind, int count)
        {
            bool complete = true;
            string folder = kind == "jump" ? "Art/Fish/Jump/" : "Art/Fish/";
            for (int f = 0; f < sets.Length; f++)
            {
                var frames = new Sprite[count];
                for (int i = 0; i < count; i++)
                {
                    frames[i] = Resources.Load<Sprite>(folder + kind + "_" + Names[f] + "_" + i);
                    if (frames[i] == null) complete = false;
                }
                sets[f] = frames;
            }
            if (!complete)
                Debug.LogWarning("WaterTurn: 小鱼素材缺失（" + kind + "）· 检查 Assets/Resources/Art/Fish 是否已导入。");
            return complete;
        }
    }
}
