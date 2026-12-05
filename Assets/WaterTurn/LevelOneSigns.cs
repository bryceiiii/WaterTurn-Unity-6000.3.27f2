using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace WaterTurn
{
    internal sealed class LevelOneSigns
    {
        readonly KeySign left;
        readonly KeySign right;
        readonly KeySign undo;
        enum RotationPrompt { Q, E, Complete }

        RotationPrompt rotationPrompt;
        bool firstMove;
        bool undid;

        public LevelOneSigns(RectTransform boardFrame, Sprite rounded)
        {
            var texture = TutorialKeycaps.Texture;
            var parent = HubUi.NewRect(boardFrame, "Level One Teaching Signs", Vector2.zero, Vector2.zero);
            left = new KeySign(parent, "Q", "↺", "逆时针", new Vector2(-416, 33), 0, texture, rounded);
            right = new KeySign(parent, "E", "↻", "顺时针", new Vector2(416, 33), 1, texture, rounded);
            undo = new KeySign(parent, "Z", "", "撤销", new Vector2(416, -95), 2, texture, rounded);
            Reset();
        }

        public void Reset()
        {
            rotationPrompt = RotationPrompt.Q;
            firstMove = undid = false;
            left.Alpha = 1;
            right.Alpha = undo.Alpha = 0;
        }

        public void AcceptRotation(Key key)
        {
            if (rotationPrompt == RotationPrompt.Q && key == Key.Q)
                rotationPrompt = RotationPrompt.E;
            else if (rotationPrompt == RotationPrompt.E && key == Key.E)
                rotationPrompt = RotationPrompt.Complete;
        }

        public void Moved() => firstMove = true;

        public void Undid() => undid = true;

        public void Update(Keyboard keyboard)
        {
            float fade = Time.unscaledDeltaTime * 6f;
            left.Alpha = Mathf.MoveTowards(left.Alpha, rotationPrompt == RotationPrompt.Q ? 1f : 0f, fade);
            bool showE = rotationPrompt == RotationPrompt.E && left.Alpha == 0;
            right.Alpha = Mathf.MoveTowards(right.Alpha, showE ? 1f : 0f, fade);
            undo.Alpha = Mathf.MoveTowards(undo.Alpha, firstMove && !undid ? 1f : 0f, fade);

            float pulse = (1f + Mathf.Sin(Time.unscaledTime * 2f)) * .5f;
            left.Paint(keyboard?.qKey.isPressed == true, pulse);
            right.Paint(keyboard?.eKey.isPressed == true, pulse);
            undo.Paint(keyboard?.zKey.isPressed == true, 0);
        }

        sealed class KeySign
        {
            readonly CanvasGroup group;
            readonly RawImage cap;
            readonly Outline glow;
            readonly int keyIndex;

            public float Alpha
            {
                get => group.alpha;
                set => group.alpha = value;
            }

            public KeySign(RectTransform parent, string key, string arrow, string label, Vector2 position,
                int row, Texture2D texture, Sprite rounded)
            {
                bool small = row == 2;
                var plaque = HubUi.NewImage(parent, key + " Sign", position,
                    small ? new Vector2(178, 78) : new Vector2(256, 112), rounded,
                    new Color32(14, 33, 44, 225));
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
                cap.uvRect = TutorialKeycaps.Frame(keyIndex, pressed);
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
    }
}
