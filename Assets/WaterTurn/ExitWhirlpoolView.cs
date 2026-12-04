using UnityEngine;
using UnityEngine.UI;

namespace WaterTurn
{
    /// <summary>
    /// 古石涌泉 / 归水石井出口（Prop_Exit）的逐帧循环漩涡播放组件。
    /// 资源位于 Resources/Art/Exit/exit_1..8（24×24，24 PPU，8 帧平滑循环）。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public sealed class ExitWhirlpoolView : MonoBehaviour
    {
        public const int TotalFrames = 8;
        public const float FrameDuration = 0.105f;
        const string ResourcePrefix = "Art/Exit/exit_";

        static Sprite[] cachedFrames;

        Image target;
        int lastFrame = -1;

        public static Sprite FirstFrame => EnsureFrames()[0];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => cachedFrames = null;

        static Sprite[] EnsureFrames()
        {
            if (cachedFrames != null) return cachedFrames;

            cachedFrames = new Sprite[TotalFrames];
            for (int i = 0; i < TotalFrames; i++)
                cachedFrames[i] = Resources.Load<Sprite>(ResourcePrefix + (i + 1));
            return cachedFrames;
        }

        void Awake()
        {
            target = GetComponent<Image>();
            ApplyFrame(0);
        }

        void OnEnable()
        {
            if (target == null) target = GetComponent<Image>();
            lastFrame = -1;
            UpdateFrame();
        }

        void Update() => UpdateFrame();

        void UpdateFrame()
        {
            if (target == null) return;
            int index = Mathf.FloorToInt(Time.time / FrameDuration) % TotalFrames;
            if (index < 0) index += TotalFrames;
            if (index == lastFrame) return;
            ApplyFrame(index);
        }

        void ApplyFrame(int index)
        {
            var frames = EnsureFrames();
            Sprite frame = frames[index];
            if (frame == null) return;
            target.sprite = frame;
            lastFrame = index;
        }
    }
}
