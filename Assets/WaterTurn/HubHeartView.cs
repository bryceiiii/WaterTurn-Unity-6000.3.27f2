using UnityEngine;
using UnityEngine.UI;

namespace WaterTurn
{
    /// <summary>
    /// Visible tideheart planted on a hub door cell. It is presentation only;
    /// the interaction rule remains in WaterGame and HubRoomView.
    /// </summary>
    public sealed class HubHeartView : MonoBehaviour
    {
        RectTransform root;
        CanvasGroup group;
        Image glow, outerRing, innerRing, pearl;
        Text caption;
        float clock;
        bool focused;
        bool available = true;

        public void Build(Transform parent, Vector2 position, float cell, string label)
        {
            root = JellyRunUi.NewRect(parent, "TideHeart", position, Vector2.one * (cell * 1.7f));
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            glow = JellyRunUi.NewImage(root, "HeartGlow", Vector2.zero,
                Vector2.one * (cell * 2.1f), JellyRunArt.Glow,
                new Color(0.30f, 0.95f, 0.94f, .16f));
            outerRing = JellyRunUi.NewImage(root, "HeartRing", Vector2.zero,
                Vector2.one * (cell * .62f), JellyRunArt.Ring,
                new Color(0.45f, 0.96f, 0.94f, .72f));
            innerRing = JellyRunUi.NewImage(root, "HeartInner", Vector2.zero,
                Vector2.one * (cell * .38f), JellyRunArt.Ring,
                new Color(0.90f, 1f, 1f, .82f));
            pearl = JellyRunUi.NewImage(root, "HeartCore", Vector2.zero,
                Vector2.one * (cell * .20f), JellyRunArt.Pearl, Color.white);

            caption = JellyRunUi.NewText(root, "HeartCaption", label, 13,
                new Color(0.70f, 0.98f, 0.96f, .94f), TextAnchor.MiddleCenter,
                new Vector2(0f, -cell * .64f), new Vector2(cell * 1.8f, 22f));
            caption.fontStyle = FontStyle.Bold;
        }

        public void SetFocus(bool focusedNow, bool unlocked)
        {
            focused = focusedNow;
            available = unlocked;
            group.alpha = unlocked ? 1f : .56f;
        }

        void Update()
        {
            if (root == null) return;
            clock += Time.unscaledDeltaTime;
            float pulse = 1f + Mathf.Sin(clock * (focused ? 4.6f : 2.1f)) *
                          (focused ? .10f : .035f);
            float glowPulse = 1f + Mathf.Sin(clock * 2.4f) * .08f;
            root.localScale = Vector3.one * pulse;
            glow.rectTransform.localScale = Vector3.one * glowPulse;
            glow.color = focused
                ? new Color(0.35f, 1f, 0.96f, .42f)
                : new Color(0.30f, 0.95f, 0.94f, .16f);
            outerRing.color = focused
                ? new Color(0.78f, 1f, 1f, 1f)
                : new Color(0.45f, 0.96f, 0.94f, .72f);
            innerRing.color = available
                ? new Color(0.90f, 1f, 1f, focused ? 1f : .82f)
                : new Color(0.55f, 0.62f, 0.62f, .55f);
            pearl.color = available ? Color.white : new Color(0.55f, 0.66f, 0.66f, .82f);
            caption.color = available
                ? new Color(0.70f, 0.98f, 0.96f, focused ? 1f : .94f)
                : new Color(0.53f, 0.60f, 0.60f, .82f);
        }
    }
}
