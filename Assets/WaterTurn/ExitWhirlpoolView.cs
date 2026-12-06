using System.Collections;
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
        public static readonly Color BoardTint = new Color(.86f, .90f, .84f);
        public const int TotalFrames = 8;
        public const float FrameDuration = 0.105f;
        const string ResourcePrefix = "Art/Exit/exit_";

        static Sprite[] cachedFrames;

        Image target;
        Image ripple;
        Image floorInset;
        Color baseColor;
        bool releasing;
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
            baseColor = target.color;
            var ring = Resources.Load<Sprite>("Art/Hub/Fx/Ripple/ripple_3");
            if (ring != null)
            {
                ripple = HubUi.NewImage(transform, "Exit Ripple", Vector2.zero, Vector2.zero, ring, Color.clear);
                var rect = ripple.rectTransform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.sizeDelta = Vector2.zero;
                ripple.preserveAspect = true;
            }
            ApplyFrame(0);
        }

        void OnEnable()
        {
            if (target == null) target = GetComponent<Image>();
            releasing = false;
            target.color = baseColor;
            lastFrame = -1;
            UpdateFrame();
        }

        void Update()
        {
            UpdateFrame();
            if (releasing || ripple == null) return;
            float wave = .5f + .5f * Mathf.Sin(Time.unscaledTime * 2.2f);
            PaintRipple(Mathf.Lerp(1.01f, 1.13f, wave), Mathf.Lerp(.06f, .15f, wave));
        }

        internal void PlaceFloorInset(RectTransform board, Vector2 position, float cellSize)
        {
            if (floorInset == null)
            {
                var sprite = Resources.Load<Sprite>("Art/Exit/exit_inset");
                if (sprite == null) return;
                floorInset = HubUi.NewImage(board, "Exit Floor Inset", position, Vector2.one * cellSize,
                    sprite, Color.white);
                floorInset.raycastTarget = false;
            }
            floorInset.rectTransform.anchoredPosition = position;
            floorInset.rectTransform.sizeDelta = Vector2.one * cellSize;
            floorInset.transform.SetAsLastSibling();
        }

        void OnDestroy()
        {
            if (floorInset != null) Destroy(floorInset.gameObject);
        }

        internal IEnumerator Release()
        {
            releasing = true;
            const float duration = .36f;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                target.color = Color.Lerp(Color.Lerp(baseColor, Color.white, .35f), Color.clear, k);
                PaintRipple(Mathf.Lerp(1.08f, 1.58f, k), .52f * (1f - k));
                yield return null;
            }
            target.color = Color.clear;
            PaintRipple(1.58f, 0f);
        }

        void PaintRipple(float scale, float alpha)
        {
            if (ripple == null) return;
            ripple.rectTransform.localScale = Vector3.one * scale;
            ripple.color = new Color(.56f, .76f, .80f, alpha);
        }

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
