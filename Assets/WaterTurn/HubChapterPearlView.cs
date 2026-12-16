using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace WaterTurn
{
    /// <summary>
    /// The chapter pearl shown after a hub room is solved. It borrows the
    /// pearl, beam and four-pip language of the hub's tide hearts.
    /// </summary>
    public sealed class HubChapterPearlView : MonoBehaviour
    {
        RectTransform root;
        CanvasGroup group;
        Image glow, ring, pearl;
        Image[] pips = new Image[Campaign.LevelsPerChapter];
        Text title, range, prompt;
        HubRoomView owner;
        int chapter = -1;
        bool shown;
        float clock;

        public bool IsShown => shown;

        void Update()
        {
            if (!shown) return;
            clock += Time.unscaledDeltaTime;
            float pulse = 1f + Mathf.Sin(clock * 2.2f) * .055f;
            if (pearl != null) pearl.rectTransform.localScale = Vector3.one * pulse;
            if (glow != null)
            {
                float alpha = .22f + Mathf.Sin(clock * 1.8f) * .06f;
                var color = glow.color;
                color.a = alpha;
                glow.color = color;
            }

            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.eKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame))
            {
                StartChapter();
                return;
            }
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && owner != null)
            {
                owner.ExitToCentral();
                return;
            }

            var mouse = Mouse.current;
            if (MobileControls.Tapped || mouse != null && mouse.leftButton.wasPressedThisFrame) StartChapter();
        }

        public void Show(HubRoomView room, int chapterIndex)
        {
            owner = room;
            chapter = Mathf.Clamp(chapterIndex, 0, 4);
            EnsureVisuals();
            Refresh();
            root.gameObject.SetActive(true);
            group.alpha = 0f;
            shown = true;
            clock = 0f;
            StopAllCoroutines();
            StartCoroutine(FadeIn());
        }

        public void Hide()
        {
            shown = false;
            if (root != null) root.gameObject.SetActive(false);
        }

        void StartChapter()
        {
            if (!shown || owner == null) return;
            shown = false;
            owner.StartChapter();
        }

        System.Collections.IEnumerator FadeIn()
        {
            for (float elapsed = 0f; elapsed < .22f; elapsed += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.SmoothStep(0f, 1f, elapsed / .22f);
                yield return null;
            }
            group.alpha = 1f;
        }

        void Refresh()
        {
            int cleared = HubProgress.ClearedInChapter(chapter);
            LocalizedLabel.Set(title, "第" + (chapter + 1) + "章 · " + Campaign.Chapters[chapter].Split('/')[1].Trim());
            LocalizedLabel.Set(range, "关卡 " + (chapter * Campaign.LevelsPerChapter + 1).ToString("00") + "–" +
                         (chapter * Campaign.LevelsPerChapter + Campaign.LevelsPerChapter).ToString("00") +
                         "   ·   " + cleared + " / " + Campaign.LevelsPerChapter);
            for (int i = 0; i < pips.Length; i++)
            {
                pips[i].color = i < cleared
                    ? new Color32(120, 239, 234, 255)
                    : new Color(1f, 1f, 1f, .18f);
            }
            bool touch = WebRuntimeBridge.UseTouchControls;
            LocalizedLabel.Set(prompt, touch
                ? (cleared >= Campaign.LevelsPerChapter ? "轻触屏幕重玩本章" : "轻触屏幕继续本章")
                : (cleared >= Campaign.LevelsPerChapter ? "E / Enter   重玩本章" : "E / Enter   继续本章"));
        }

        void EnsureVisuals()
        {
            if (root != null) return;
            Transform parent = owner != null && owner.hud != null ? owner.hud.transform : transform;
            root = HubUi.NewRect(parent, "ChapterPearlOverlay", Vector2.zero, new Vector2(1280f, 800f));
            root.SetAsLastSibling();
            group = root.gameObject.AddComponent<CanvasGroup>();

            var dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.035f, 0.045f, .72f);
            dim.raycastTarget = false;

            var panel = HubUi.NewImage(root, "Panel", new Vector2(0f, -18f), new Vector2(760f, 430f),
                null, new Color32(10, 34, 40, 246));
            HubUi.NewImage(panel.transform, "TopLine", new Vector2(0f, 198f), new Vector2(680f, 2f),
                null, new Color(120 / 255f, 239 / 255f, 234 / 255f, .35f));

            glow = HubUi.NewImage(panel.transform, "Glow", new Vector2(0f, 18f), new Vector2(250f, 250f),
                HubArt.Glow, new Color(1f, 1f, 1f, .25f));
            ring = HubUi.NewImage(panel.transform, "Ring", new Vector2(0f, 18f), new Vector2(104f, 104f),
                HubArt.Ring, new Color(120 / 255f, 239 / 255f, 234 / 255f, .92f));
            pearl = HubUi.NewImage(panel.transform, "Pearl", new Vector2(0f, 18f), new Vector2(48f, 48f),
                HubArt.Pearl, Color.white);
            pearl.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            title = HubUi.NewText(panel.transform, "Title", "", 30,
                new Color32(236, 255, 251, 255), TextAnchor.MiddleCenter,
                new Vector2(0f, 138f), new Vector2(690f, 42f));
            title.fontStyle = FontStyle.Bold;
            range = HubUi.NewText(panel.transform, "Range", "", 17,
                new Color(0.72f, 0.9f, 0.9f, .92f), TextAnchor.MiddleCenter,
                new Vector2(0f, 100f), new Vector2(680f, 28f));

            for (int i = 0; i < pips.Length; i++)
            {
                pips[i] = HubUi.NewImage(panel.transform, "Pip " + i,
                    new Vector2(-(pips.Length - 1) * 16f + i * 32f, -78f), new Vector2(14f, 14f),
                    HubArt.Circle, new Color(1f, 1f, 1f, .18f));
            }

            prompt = HubUi.NewText(panel.transform, "Prompt", "", 18,
                new Color32(255, 208, 132, 255), TextAnchor.MiddleCenter,
                new Vector2(0f, -150f), new Vector2(680f, 32f));
            prompt.fontStyle = FontStyle.Bold;
            HubUi.NewText(panel.transform, "Back",
                WebRuntimeBridge.UseTouchControls ? "按返回键回到中央大厅" : "Esc 返回中央大厅", 13,
                new Color(0.65f, 0.76f, 0.76f, .72f), TextAnchor.MiddleCenter,
                new Vector2(0f, -184f), new Vector2(680f, 24f));

            root.gameObject.SetActive(false);
        }
    }
}
