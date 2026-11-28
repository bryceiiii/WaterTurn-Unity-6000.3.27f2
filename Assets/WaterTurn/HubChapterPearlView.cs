using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace WaterTurn
{
    /// <summary>
    /// The chapter pearl shown after a hub room is solved. It deliberately
    /// borrows the pearl, beam and four-pip language used by JellyRun without
    /// depending on that scene's platforming controller.
    /// </summary>
    public sealed class HubChapterPearlView : MonoBehaviour
    {
        RectTransform root;
        CanvasGroup group;
        Image glow, ring, pearl;
        Image[] pips = new Image[4];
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
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) StartChapter();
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
            title.text = "第" + (chapter + 1) + "章 · " + Campaign.Chapters[chapter].Split('/')[1].Trim();
            range.text = "关卡 " + (chapter * 4 + 1).ToString("00") + "–" +
                         (chapter * 4 + 4).ToString("00") + "   ·   " + cleared + " / 4";
            for (int i = 0; i < pips.Length; i++)
            {
                pips[i].color = i < cleared
                    ? new Color32(120, 239, 234, 255)
                    : new Color(1f, 1f, 1f, .18f);
            }
            prompt.text = cleared >= 4 ? "E / Enter   重玩本章" : "E / Enter   继续本章";
        }

        void EnsureVisuals()
        {
            if (root != null) return;
            Transform parent = owner != null && owner.hud != null ? owner.hud.transform : transform;
            root = JellyRunUi.NewRect(parent, "ChapterPearlOverlay", Vector2.zero, new Vector2(1280f, 800f));
            root.SetAsLastSibling();
            group = root.gameObject.AddComponent<CanvasGroup>();

            var dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.035f, 0.045f, .72f);
            dim.raycastTarget = false;

            var panel = JellyRunUi.NewImage(root, "Panel", new Vector2(0f, -18f), new Vector2(760f, 430f),
                null, new Color32(10, 34, 40, 246));
            JellyRunUi.NewImage(panel.transform, "TopLine", new Vector2(0f, 198f), new Vector2(680f, 2f),
                null, new Color(120 / 255f, 239 / 255f, 234 / 255f, .35f));

            glow = JellyRunUi.NewImage(panel.transform, "Glow", new Vector2(0f, 18f), new Vector2(250f, 250f),
                JellyRunArt.Glow, new Color(1f, 1f, 1f, .25f));
            ring = JellyRunUi.NewImage(panel.transform, "Ring", new Vector2(0f, 18f), new Vector2(104f, 104f),
                JellyRunArt.Ring, new Color(120 / 255f, 239 / 255f, 234 / 255f, .92f));
            pearl = JellyRunUi.NewImage(panel.transform, "Pearl", new Vector2(0f, 18f), new Vector2(48f, 48f),
                JellyRunArt.Pearl, Color.white);
            pearl.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            title = JellyRunUi.NewText(panel.transform, "Title", "", 30,
                new Color32(236, 255, 251, 255), TextAnchor.MiddleCenter,
                new Vector2(0f, 138f), new Vector2(690f, 42f));
            title.fontStyle = FontStyle.Bold;
            range = JellyRunUi.NewText(panel.transform, "Range", "", 17,
                new Color(0.72f, 0.9f, 0.9f, .92f), TextAnchor.MiddleCenter,
                new Vector2(0f, 100f), new Vector2(680f, 28f));

            for (int i = 0; i < pips.Length; i++)
            {
                pips[i] = JellyRunUi.NewImage(panel.transform, "Pip " + i,
                    new Vector2(-48f + i * 32f, -78f), new Vector2(14f, 14f),
                    JellyRunArt.Circle, new Color(1f, 1f, 1f, .18f));
            }

            prompt = JellyRunUi.NewText(panel.transform, "Prompt", "", 18,
                new Color32(255, 208, 132, 255), TextAnchor.MiddleCenter,
                new Vector2(0f, -150f), new Vector2(680f, 32f));
            prompt.fontStyle = FontStyle.Bold;
            JellyRunUi.NewText(panel.transform, "Back", "Esc 返回中央大厅", 13,
                new Color(0.65f, 0.76f, 0.76f, .72f), TextAnchor.MiddleCenter,
                new Vector2(0f, -184f), new Vector2(680f, 24f));

            root.gameObject.SetActive(false);
        }
    }
}
