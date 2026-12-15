using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace WaterTurn
{
    // Reuse the keyboard path so holds, undo timing and tutorial progress stay in sync.
    internal sealed class MobileControls
    {
        public static bool Tapped => Touchscreen.current?.primaryTouch.press.wasPressedThisFrame == true;
        public static bool Held => Touchscreen.current?.primaryTouch.press.isPressed == true;

        readonly RectTransform root;
        readonly GameObject turns, enter;
        readonly Sprite plate = Resources.Load<Sprite>("Art/Pause/RoundedPauseButton");

        public MobileControls(Transform canvas, bool hall)
        {
            root = HubUi.NewRect(canvas, "Touch controls", Vector2.zero, Vector2.zero);
            root.gameObject.SetActive(false);
            // Keep the centre of the board clear even on a 16:9 display.
            Arrow("w", 0, 166, 248);
            Arrow("d", 1, 258, 156);
            Arrow("s", 2, 166, 64);
            Arrow("a", 3, 74, 156);

            var pair = HubUi.NewRect(root, "Rotation", Vector2.zero, Vector2.zero);
            pair.anchorMin = pair.anchorMax = Vector2.right;
            turns = pair.gameObject;
            KeyButton(pair, "q", "Q  左转", -246, 88, 140, 100);
            KeyButton(pair, "e", "E  右转", -94, 88, 140, 100);
            if (!hall) return;

            enter = KeyButton(root, "f", "F  进入", -126, 204, 204, 88).gameObject;
            int topRightShift = WebRuntimeBridge.IsWeChatMiniGame ? -168 : 0;
            KeyButton(root, "z", "撤销", -308 + topRightShift, -58, 104, 68);
            KeyButton(root, "r", "重置", -194 + topRightShift, -58, 104, 68);
            KeyButton(root, "h", "提示", -80 + topRightShift, -58, 104, 68);
        }

        void Arrow(string key, int index, int x, int y)
        {
            var button = KeyButton(root, key, null, x, y, 92, 92);
            TutorialKeycaps.CreateArrow(button, "Arrow", Vector2.zero, 66, index, TutorialKeycaps.ArrowTexture);
        }

        RectTransform KeyButton(RectTransform parent, string key, string label, int x, int y, int w, int h)
        {
            var image = HubUi.NewImage(parent, key, new Vector2(x, y), new Vector2(w, h),
                plate, new Color32(35, 79, 96, 216));
            var rect = image.rectTransform;
            if (parent == root)
                rect.anchorMin = rect.anchorMax = new Vector2(x < 0 ? 1 : 0, y < 0 ? 1 : 0);
            image.type = Image.Type.Sliced;
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.pressedColor = new Color(.45f, .85f, .85f);
            colors.fadeDuration = .04f;
            button.colors = colors;
            image.gameObject.AddComponent<OnScreenButton>().controlPath = "<Keyboard>/" + key;
            if (label != null)
                HubUi.NewText(rect, "Label", label, 24, new Color32(204, 255, 244, 255),
                    TextAnchor.MiddleCenter, Vector2.zero, rect.sizeDelta);
            return rect;
        }

        public static void FitSafeArea(RectTransform rect)
        {
            var safe = Screen.safeArea;
            if (safe.width <= 0 || safe.height <= 0) return;
            var size = new Vector2(Screen.width, Screen.height);
            rect.anchorMin = safe.min / size;
            rect.anchorMax = safe.max / size;
        }

        public void Show(bool visible, bool rotation = true, bool atDoor = false)
        {
            if (visible)
            {
                FitSafeArea(root);
                turns.SetActive(rotation);
                if (enter != null) enter.SetActive(atDoor);
            }
            root.gameObject.SetActive(visible);
        }
    }
}
