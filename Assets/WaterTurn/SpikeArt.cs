using UnityEngine;

namespace WaterTurn
{
    /// <summary>
    /// 尖刺（Grate / 'G'）的逐帧精灵缓存：基于原图集 T19_7（16×16）扩展出的
    /// 缩回态、6 帧缓动伸出、伸出待机（含冷光闪烁）与 6 帧缓动收回序列。
    /// 资源位于 Resources/Art/Spike/spike_1..15。
    /// </summary>
    public static class SpikeArt
    {
        public const float FrameRate = 15f;
        const int TotalFrames = 15;
        const string ResourcePrefix = "Art/Spike/spike_";

        static Sprite[] allFrames;
        static Sprite[] extendFrames;
        static Sprite[] retractFrames;

        public static Sprite Retracted => EnsureFrames()[0];
        public static Sprite Idle => EnsureFrames()[7];
        public static Sprite Glint => EnsureFrames()[8];
        public static Sprite[] ExtendFrames
        {
            get
            {
                EnsureFrames();
                return extendFrames;
            }
        }

        public static Sprite[] RetractFrames
        {
            get
            {
                EnsureFrames();
                return retractFrames;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => ClearCache();

        public static void ClearCache()
        {
            allFrames = null;
            extendFrames = null;
            retractFrames = null;
        }

        static Sprite[] EnsureFrames()
        {
            if (allFrames != null) return allFrames;

            allFrames = new Sprite[TotalFrames];
            for (int i = 0; i < TotalFrames; i++)
                allFrames[i] = Resources.Load<Sprite>(ResourcePrefix + (i + 1));

            extendFrames = new Sprite[6];
            for (int i = 0; i < 6; i++)
                extendFrames[i] = allFrames[1 + i];

            retractFrames = new Sprite[6];
            for (int i = 0; i < 6; i++)
                retractFrames[i] = allFrames[9 + i];

            return allFrames;
        }
    }
}
