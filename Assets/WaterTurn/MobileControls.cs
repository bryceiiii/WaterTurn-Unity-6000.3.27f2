using System;
using UnityEngine;
using UnityEngine.EventSystems;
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

        const string ScalePresetKey = "WaterTurn.Touch.ScalePreset";
        const string OpacityKey = "WaterTurn.Touch.Opacity";
        const float MinOpacity = 0.30f;
        const float MaxOpacity = 1.00f;
        const float DefaultOpacity = 0.85f;

        public static readonly Vector2 DirectionSize = new Vector2(100f, 100f);
        public static readonly Vector2 TurnSize = new Vector2(168f, 126f);
        public static readonly Vector2 UndoSize = new Vector2(168f, 96f);
        public static readonly Vector2 UndoPosition = new Vector2(-104f, 218f);
        public static readonly Vector2 EnterPosition = new Vector2(-286f, 218f);

        static readonly Color32 PlateColor = new Color32(35, 79, 96, 224);
        static readonly Color32 LabelColor = new Color32(214, 255, 246, 255);
        static readonly Color32 OutlineColor = new Color32(4, 16, 24, 220);

        static int scalePreset = -1;
        static float opacity = -1f;

        public static event Action PreferencesChanged;

        public static int ScalePreset
        {
            get
            {
                if (scalePreset < 0)
                    scalePreset = Mathf.Clamp(PlayerPrefs.GetInt(ScalePresetKey, 1), 0, 2);
                return scalePreset;
            }
        }

        public static float ScaleFactor => ScalePreset == 0 ? 0.85f : (ScalePreset == 2 ? 1.18f : 1.0f);

        public static float Opacity
        {
            get
            {
                if (opacity < 0f)
                    opacity = Mathf.Clamp(PlayerPrefs.GetFloat(OpacityKey, DefaultOpacity), MinOpacity, MaxOpacity);
                return opacity;
            }
        }

        public static void SetScalePreset(int preset)
        {
            int clamped = Mathf.Clamp(preset, 0, 2);
            if (ScalePreset == clamped) return;
            scalePreset = clamped;
            PlayerPrefs.SetInt(ScalePresetKey, scalePreset);
            PlayerPrefs.Save();
            PreferencesChanged?.Invoke();
        }

        public static void SetOpacity(float value)
        {
            float clamped = Mathf.Clamp(value, MinOpacity, MaxOpacity);
            if (Mathf.Approximately(Opacity, clamped)) return;
            opacity = clamped;
            PlayerPrefs.SetFloat(OpacityKey, opacity);
            PlayerPrefs.Save();
            PreferencesChanged?.Invoke();
        }

        public static float ReferenceScale(Transform canvas)
        {
            var scaler = canvas != null ? canvas.GetComponentInParent<CanvasScaler>() : null;
            if (scaler != null && scaler.referenceResolution.y > 0f)
                return scaler.referenceResolution.y / 720f;
            return 1f;
        }

        public static float EffectiveClusterScale(Transform canvas) => ReferenceScale(canvas) * ScaleFactor;

        public static float RightThumbReservedTop(Transform canvas) =>
            (UndoPosition.y + UndoSize.y * 0.5f) * EffectiveClusterScale(canvas);

        public static float LeftThumbReservedTop(Transform canvas) =>
            (274f + DirectionSize.y * 0.5f) * EffectiveClusterScale(canvas);

        public static float WeChatCapsuleRightInset() => WebRuntimeBridge.IsWeChatMiniGame ? 186f : 0f;

        readonly Transform canvas;
        readonly RectTransform root;
        readonly RectTransform leftCluster;
        readonly RectTransform rightCluster;
        readonly CanvasGroup rootGroup;
        readonly GameObject turns;
        readonly GameObject enter;

        public static Image ActionPlate(RectTransform parent, string name, string label, Vector2 position, Vector2 size,
            int? customFontSize = null)
        {
            var image = HubUi.NewImage(parent, name, position, size,
                Resources.Load<Sprite>("Art/Pause/RoundedPauseButton"), PlateColor);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 5f;
            image.raycastTarget = false;
            if (label != null)
            {
                int fontSize = customFontSize ?? (size.y >= 115f ? 32 : 25);
                var text = HubUi.NewText(image.rectTransform, "Label", label, fontSize,
                    LabelColor, TextAnchor.MiddleCenter, Vector2.zero, size);
                text.fontStyle = FontStyle.Bold;
                text.raycastTarget = false;
                var outline = text.gameObject.AddComponent<Outline>();
                outline.effectColor = OutlineColor;
                outline.effectDistance = new Vector2(1.4f, -1.4f);
            }
            return image;
        }

        public static Button TouchButton(Image image)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            colors.pressedColor = new Color(0.56f, 0.94f, 0.94f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.65f);
            colors.fadeDuration = 0.04f;
            button.colors = colors;
            if (image.GetComponent<TouchPressFeedback>() == null)
                image.gameObject.AddComponent<TouchPressFeedback>();
            return button;
        }

        public MobileControls(Transform canvas, bool hall)
        {
            this.canvas = canvas;
            root = HubUi.NewRect(canvas, "Touch controls", Vector2.zero, Vector2.zero);
            rootGroup = root.gameObject.AddComponent<CanvasGroup>();
            root.gameObject.SetActive(false);

            leftCluster = HubUi.NewRect(root, "Direction Pad", Vector2.zero, Vector2.zero);
            leftCluster.anchorMin = leftCluster.anchorMax = leftCluster.pivot = Vector2.zero;
            Arrow(leftCluster, "w", 0, 176f, 274f);
            Arrow(leftCluster, "d", 1, 278f, 172f);
            Arrow(leftCluster, "s", 2, 176f, 70f);
            Arrow(leftCluster, "a", 3, 74f, 172f);

            rightCluster = HubUi.NewRect(root, "Right Actions", Vector2.zero, Vector2.zero);
            rightCluster.anchorMin = rightCluster.anchorMax = rightCluster.pivot = Vector2.right;

            var pair = HubUi.NewRect(rightCluster, "Rotation", Vector2.zero, Vector2.zero);
            pair.anchorMin = pair.anchorMax = pair.pivot = Vector2.right;
            turns = pair.gameObject;
            KeyButton(pair, "q", "左转", new Vector2(-286f, 92f), TurnSize);
            KeyButton(pair, "e", "右转", new Vector2(-104f, 92f), TurnSize);

            if (hall)
            {
                enter = KeyButton(rightCluster, "f", "进入", EnterPosition, UndoSize).gameObject;
                KeyButton(rightCluster, "z", "撤销", UndoPosition, UndoSize);
            }

            ApplyPreferences();
            PreferencesChanged += ApplyPreferences;
        }

        public void Dispose()
        {
            PreferencesChanged -= ApplyPreferences;
        }

        void ApplyPreferences()
        {
            if (root == null) return;
            float scale = EffectiveClusterScale(canvas);
            if (leftCluster != null && leftCluster.localScale.x != scale) leftCluster.localScale = Vector3.one * scale;
            if (rightCluster != null && rightCluster.localScale.x != scale) rightCluster.localScale = Vector3.one * scale;
            if (rootGroup != null && rootGroup.alpha != Opacity) rootGroup.alpha = Opacity;
        }

        void Arrow(RectTransform parent, string key, int index, float x, float y)
        {
            var button = KeyButton(parent, key, null, new Vector2(x, y), DirectionSize);
            TutorialKeycaps.CreateArrow(button, "Arrow", Vector2.zero, 70f, index, TutorialKeycaps.ArrowTexture);
        }

        RectTransform KeyButton(RectTransform parent, string key, string label, Vector2 position, Vector2 size)
        {
            var image = ActionPlate(parent, key, label, position, size);
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = parent.pivot;
            TouchButton(image);
            image.gameObject.AddComponent<OnScreenButton>().controlPath = "<Keyboard>/" + key;
            return rect;
        }

        public static void FitSafeArea(RectTransform rect)
        {
            if (rect == null) return;
            var safe = Screen.safeArea;
            if (safe.width <= 0f || safe.height <= 0f) return;
            var size = new Vector2(Screen.width, Screen.height);
            if (rect.anchorMin == safe.min / size && rect.anchorMax == safe.max / size &&
                rect.offsetMin == Vector2.zero && rect.offsetMax == Vector2.zero) return;
            rect.anchorMin = safe.min / size;
            rect.anchorMax = safe.max / size;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public void Show(bool visible, bool rotation = true, bool atDoor = false)
        {
            if (root == null) return;
            if (visible)
            {
                FitSafeArea(root);
                ApplyPreferences();
                turns.SetActive(rotation);
                if (enter != null) enter.SetActive(atDoor);
            }
            root.gameObject.SetActive(visible);
        }

        internal sealed class TouchPressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
        {
            const float PressedScale = 0.93f;
            float targetScale = 1f;

            public void OnPointerDown(PointerEventData eventData) => targetScale = PressedScale;
            public void OnPointerUp(PointerEventData eventData) => targetScale = 1f;
            public void OnPointerExit(PointerEventData eventData) => targetScale = 1f;
            void OnDisable()
            {
                targetScale = 1f;
                transform.localScale = Vector3.one;
            }

            void Update()
            {
                float current = transform.localScale.x;
                if (Mathf.Abs(current - targetScale) < 0.002f)
                {
                    if (current != targetScale) transform.localScale = Vector3.one * targetScale;
                    return;
                }
                float next = Mathf.Lerp(current, targetScale, 1f - Mathf.Exp(-26f * Time.unscaledDeltaTime));
                transform.localScale = Vector3.one * next;
            }
        }
    }
}
