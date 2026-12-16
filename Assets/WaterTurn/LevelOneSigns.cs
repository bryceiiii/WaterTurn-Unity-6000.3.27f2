using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace WaterTurn
{
    internal interface ITutorialSigns
    {
        void SetHorizontalOffset(float offsetX);
        void Reset();
        void Update(Keyboard keyboard, bool dimmed = false);
        void AcceptRotation(Key key);
        void Moved(bool didSwim);
        void Undid();
    }

    internal sealed class LevelOneSigns : ITutorialSigns
    {
        readonly KeySign left;
        readonly KeySign right;
        readonly KeySign undo;
        readonly KeySign swim;
        readonly bool isTouch;

        bool usedQ;
        bool usedE;
        bool firstMove;
        bool undid;
        bool swam;

        public LevelOneSigns(RectTransform boardFrame, Sprite rounded)
        {
            isTouch = WebRuntimeBridge.UseTouchControls;
            var texture = TutorialKeycaps.Texture;
            var parent = HubUi.NewRect(boardFrame, "Level One Teaching Signs", Vector2.zero, Vector2.zero);
            if (isTouch)
            {
                left = new KeySign(parent, 0, rounded);
                right = new KeySign(parent, 1, rounded);
                undo = new KeySign(parent, 2, rounded);
                swim = new KeySign(parent, 3, rounded);
            }
            else
            {
                left = new KeySign(parent, "Q", "↺", "逆时针", new Vector2(-440, 26), 0, texture, rounded);
                right = new KeySign(parent, "E", "↻", "顺时针", new Vector2(440, 26), 1, texture, rounded);
                undo = new KeySign(parent, "Z", "", "撤销", new Vector2(440, -96), 2, texture, rounded);
                swim = new KeySign(parent, "W", "↑", "向上游", new Vector2(-440, -120), 3, texture, rounded);
            }
            SetHorizontalOffset(440f);
            Reset();
        }

        public void SetHorizontalOffset(float offsetX)
        {
            float clamped = Mathf.Max(310f, offsetX);
            if (isTouch)
            {
                // Keep tutorial plaques in the upper flanks above the bottom D-Pad and right-thumb Turn/Undo controls.
                left.SetPosition(new Vector2(-clamped, 165f));
                right.SetPosition(new Vector2(clamped, 165f));
                undo.SetPosition(new Vector2(clamped, 55f));
                swim.SetPosition(new Vector2(-clamped, 55f));
                return;
            }
            left.SetPosition(new Vector2(-clamped, 26f));
            right.SetPosition(new Vector2(clamped, 26f));
            undo.SetPosition(new Vector2(clamped, -96f));
            swim.SetPosition(new Vector2(-clamped, -120f));
        }

        public void Reset()
        {
            usedQ = usedE = false;
            firstMove = undid = swam = false;
            left.Alpha = 1f;
            right.Alpha = 1f;
            undo.Alpha = 0f;
            swim.Alpha = 1f;
        }

        public void AcceptRotation(Key key)
        {
            if (key == Key.Q) usedQ = true;
            else if (key == Key.E) usedE = true;
        }

        public void Moved(bool didSwim)
        {
            firstMove = true;
            swam |= didSwim;
        }

        public void Undid() => undid = true;

        public void Update(Keyboard keyboard, bool dimmed = false)
        {
            float fade = Time.unscaledDeltaTime * 6f;
            float scale = dimmed ? (isTouch ? 0f : 0.25f) : 1f;
            if (isTouch && dimmed) fade = 1f;
            left.Alpha = Mathf.MoveTowards(left.Alpha, usedQ ? 0f : scale, fade);
            right.Alpha = Mathf.MoveTowards(right.Alpha, usedE ? 0f : scale, fade);
            undo.Alpha = Mathf.MoveTowards(undo.Alpha, firstMove && !undid ? scale : 0f, fade);
            swim.Alpha = Mathf.MoveTowards(swim.Alpha, swam ? 0f : scale, fade);

            float pulse = (1f + Mathf.Sin(Time.unscaledTime * 2f)) * .5f;
            left.Paint(!dimmed && keyboard?.qKey.isPressed == true, pulse);
            right.Paint(!dimmed && keyboard?.eKey.isPressed == true, pulse);
            undo.Paint(!dimmed && keyboard?.zKey.isPressed == true, 0);
            swim.Paint(!dimmed && (keyboard?.wKey.isPressed == true || keyboard?.upArrowKey.isPressed == true), pulse);
        }

        sealed class KeySign
        {
            readonly RectTransform rect;
            readonly CanvasGroup group;
            readonly MaskableGraphic cap;
            readonly Outline glow;
            readonly int keyIndex;
            readonly bool touchPlate;

            public float Alpha
            {
                get => group.alpha;
                set => group.alpha = value;
            }

            public void SetPosition(Vector2 position)
            {
                if (rect != null) rect.anchoredPosition = position;
            }

            public KeySign(RectTransform parent, int row, Sprite rounded)
            {
                keyIndex = row;
                touchPlate = true;
                if (row == 3)
                {
                    var plaque = HubUi.NewImage(parent, "Swim Sign", Vector2.zero,
                        new Vector2(214, 88), rounded, new Color32(14, 33, 44, 225));
                    rect = plaque.rectTransform;
                    plaque.type = Image.Type.Sliced;
                    cap = TutorialKeycaps.CreateArrow(rect, "SwimArrow", new Vector2(-58, 0), 72,
                        0, TutorialKeycaps.ArrowTexture);
                    Label(rect, "Caption", "向上游", 30, new Vector2(38, 0), new Vector2(124, 78)).fontStyle = FontStyle.Bold;
                }
                else
                {
                    string caption = row == 0 ? "↺ 左转" : (row == 1 ? "↻ 右转" : "撤销");
                    Vector2 size = row == 2 ? new Vector2(156, 76) : new Vector2(188, 88);
                    var plate = MobileControls.ActionPlate(parent, "Touch Sign " + row, caption, Vector2.zero, size,
                        row == 2 ? 26 : 30);
                    cap = plate;
                    rect = plate.rectTransform;
                }
                group = rect.gameObject.AddComponent<CanvasGroup>();
                group.interactable = group.blocksRaycasts = false;
                glow = cap.gameObject.AddComponent<Outline>();
                glow.effectDistance = new Vector2(2, 2);
                Paint(false, 0);
            }

            public KeySign(RectTransform parent, string key, string arrow, string label, Vector2 position,
                int row, Texture2D texture, Sprite rounded)
            {
                bool small = row == 2;
                var plaque = HubUi.NewImage(parent, key + " Sign", position,
                    small ? new Vector2(178, 78) : new Vector2(256, 112), rounded,
                    new Color32(14, 33, 44, 225));
                rect = plaque.rectTransform;
                plaque.type = Image.Type.Sliced;
                var edge = plaque.gameObject.AddComponent<Outline>();
                edge.effectColor = new Color32(53, 89, 101, 235);
                edge.effectDistance = new Vector2(1.5f, 1.5f);
                group = plaque.gameObject.AddComponent<CanvasGroup>();
                group.interactable = false;
                group.blocksRaycasts = false;

                float capSize = small ? 72 : 110;
                cap = TutorialKeycaps.Create(plaque.rectTransform, "Keycap",
                    new Vector2(small ? -48 : -74, 1), capSize, row, texture);
                glow = cap.gameObject.AddComponent<Outline>();
                glow.effectDistance = new Vector2(2, 2);
                keyIndex = row;
                touchPlate = false;

                var text = Label(plaque.rectTransform, "Caption", label, small ? 29 : 40,
                    new Vector2(small ? 32 : 63, 0), new Vector2(small ? 98 : 132, capSize));
                text.fontStyle = FontStyle.Bold;
                if (!small)
                {
                    var symbol = Label(plaque.rectTransform, "Direction", arrow, 29,
                        new Vector2(-14, 0), new Vector2(34, capSize));
                    if (!symbol.font.HasCharacter(arrow[0]))
                        symbol.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }

                Paint(false, 0);
            }

            public void Paint(bool pressed, float pulse)
            {
                if (touchPlate)
                {
                    if (keyIndex == 3 && cap is RawImage arrowRaw)
                    {
                        arrowRaw.uvRect = TutorialKeycaps.ArrowFrame(0, pressed);
                        arrowRaw.color = Color.Lerp(new Color(.82f, .92f, .96f), Color.white, pressed ? 1f : pulse * .55f);
                    }
                    else
                    {
                        cap.color = pressed ? new Color32(46, 126, 138, 245) : new Color32(35, 79, 96, 224);
                    }
                    glow.effectColor = new Color(.36f, .85f, 1f, pressed ? .85f : pulse * .35f);
                    return;
                }
                if (cap is RawImage raw)
                    raw.uvRect = TutorialKeycaps.Frame(keyIndex, pressed);
                cap.color = Color.Lerp(new Color(.76f, .87f, .94f), Color.white, pressed ? 1f : pulse * .60f);
                glow.effectColor = new Color(.36f, .85f, 1f, pressed ? .85f : pulse * .32f);
            }

            static Text Label(RectTransform parent, string name, string label, int size, Vector2 position, Vector2 box)
            {
                var text = HubUi.NewText(parent, name, label, size, new Color32(235, 247, 249, 255),
                    TextAnchor.MiddleCenter, position, box);
                var outline = text.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color32(3, 12, 18, 255);
                outline.effectDistance = new Vector2(2, -2);
                return text;
            }
        }
    }

    internal sealed class TutorialPracticeSigns : ITutorialSigns
    {
        static readonly Color32 PausePlate = new Color32(19, 37, 58, 255);
        static readonly Color32 PauseFrameTint = new Color32(189, 208, 235, 255);
        static readonly Color32 PausePaper = new Color32(235, 244, 248, 255);
        readonly CanvasGroup group;

        public TutorialPracticeSigns(RectTransform boardFrame, Sprite rounded, string instruction)
        {
            var frameArt = Resources.Load<Sprite>("Art/Pause/RoundedPausePanel");
            var card = HubUi.NewImage(boardFrame, "Practice Instruction", new Vector2(0f, 52f),
                new Vector2(520f, 52f), rounded, frameArt != null ? PauseFrameTint : PausePlate);
            var rect = card.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 52f);
            card.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            PausePanel.ApplySkin(card, frameArt);
            card.pixelsPerUnitMultiplier = 4f;
            group = card.gameObject.AddComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;
            var text = HubUi.NewText(rect, "Instruction", instruction, 21, PausePaper,
                TextAnchor.MiddleCenter, Vector2.zero, new Vector2(476f, 44f));
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color32(3, 12, 24, 180);
            shadow.effectDistance = new Vector2(1f, -1f);
        }

        public void SetHorizontalOffset(float offsetX) { }
        public void Reset() => group.alpha = 1f;
        public void AcceptRotation(Key key) { }
        public void Moved(bool didSwim) { }
        public void Undid() { }

        public void Update(Keyboard keyboard, bool dimmed = false)
        {
            group.alpha = Mathf.MoveTowards(group.alpha, dimmed ? .25f : 1f, Time.unscaledDeltaTime * 6f);
        }
    }

    internal static class TutorialKeycaps
    {
        // Each key occupies two 16px frames. Q/E/Z/W are on the left, A/S/D/R on the right.
        public static Texture2D Texture => Resources.Load<Texture2D>("Art/Tutorial/LevelOneKeys");

        public static Rect Frame(int index, bool pressed) => new Rect(
            (index / 4) * .5f + (pressed ? .25f : 0f), .75f - (index % 4) * .25f, .25f, .25f);

        public static RawImage Create(RectTransform parent, string name, Vector2 position, float size,
            int index, Texture2D texture)
        {
            var rect = HubUi.NewRect(parent, name, position, Vector2.one * size);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.uvRect = Frame(index, false);
            image.raycastTarget = false;
            return image;
        }

        // Four arrow keys (Up, Right, Down, Left), each with Normal (left) and Pressed (right) 16x16 frames.
        public static Texture2D ArrowTexture => Resources.Load<Texture2D>("Art/Tutorial/ArrowKeys");

        public static Rect ArrowFrame(int index, bool pressed) => new Rect(
            pressed ? .5f : 0f, .75f - (index % 4) * .25f, .5f, .25f);

        public static RawImage CreateArrow(RectTransform parent, string name, Vector2 position, float size,
            int index, Texture2D texture)
        {
            var rect = HubUi.NewRect(parent, name, position, Vector2.one * size);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.uvRect = ArrowFrame(index, false);
            image.raycastTarget = false;
            return image;
        }

        static readonly string[] TouchLabels = { "左转", "右转", "撤销", "↑", "←", "↓", "→", "重开", "进入" };
        static readonly Color TouchPlateTone = new Color32(35, 79, 96, 255);

        public static string TouchCaption(int index) =>
            index >= 0 && index < TouchLabels.Length ? TouchLabels[index] : string.Empty;

        static int DirectionArrowIndex(int keycapIndex) =>
            keycapIndex == 3 ? 0 : keycapIndex == 6 ? 1 : keycapIndex == 5 ? 2 : 3;

        public static MaskableGraphic CreateAdaptive(RectTransform parent, string name, Vector2 position, float size,
            int index, Texture2D keyTexture = null)
        {
            if (!WebRuntimeBridge.UseTouchControls)
            {
                var tex = keyTexture ?? Texture;
                return Create(parent, name, position, size, index, tex);
            }
            if (index >= 3 && index <= 6)
                return CreateArrow(parent, name, position, size, DirectionArrowIndex(index), ArrowTexture);

            var rect = HubUi.NewRect(parent, name, position,
                new Vector2(Mathf.Max(68f, size * 1.45f), Mathf.Max(38f, size * 0.78f)));
            var plate = rect.gameObject.AddComponent<Image>();
            PausePanel.ApplySkin(plate, Resources.Load<Sprite>("Art/Pause/RoundedPauseButton"));
            plate.raycastTarget = false;
            plate.color = TouchPlateTone;
            var label = HubUi.NewText(rect, "TouchAction", TouchCaption(index),
                Mathf.Max(16, Mathf.RoundToInt(size * 0.42f)),
                new Color32(214, 255, 246, 255), TextAnchor.MiddleCenter, Vector2.zero, rect.sizeDelta);
            label.fontStyle = FontStyle.Bold;
            label.raycastTarget = false;
            return plate;
        }

        public static void SetAdaptiveFrame(MaskableGraphic graphic, int index, bool pressed)
        {
            if (graphic == null) return;
            if (!WebRuntimeBridge.UseTouchControls)
            {
                if (graphic is RawImage pcRaw) pcRaw.uvRect = Frame(index, pressed);
                return;
            }
            if (index >= 3 && index <= 6 && graphic is RawImage arrowRaw)
            {
                arrowRaw.uvRect = ArrowFrame(DirectionArrowIndex(index), pressed);
                return;
            }
            if (graphic.transform.childCount > 0)
            {
                var label = graphic.transform.GetChild(0).GetComponent<Text>();
                if (label != null)
                {
                    string expected = LocalizedLabel.Translate(TouchCaption(index));
                    if (label.text != expected) LocalizedLabel.Set(label, TouchCaption(index));
                }
            }
        }

        public static void TintAdaptive(MaskableGraphic graphic, Color tint)
        {
            if (graphic == null) return;
            if (graphic is Image)
            {
                graphic.color = new Color(TouchPlateTone.r * tint.r, TouchPlateTone.g * tint.g,
                    TouchPlateTone.b * tint.b, tint.a);
                if (graphic.transform.childCount > 0)
                {
                    var label = graphic.transform.GetChild(0).GetComponent<Text>();
                    if (label != null)
                        label.color = new Color(214f / 255f, 1f, 246f / 255f, tint.a);
                }
                return;
            }
            graphic.color = tint;
        }
    }
}
