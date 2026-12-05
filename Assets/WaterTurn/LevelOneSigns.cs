using System.Collections.Generic;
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

        bool usedQ;
        bool usedE;
        bool firstMove;
        bool undid;
        bool swam;

        public LevelOneSigns(RectTransform boardFrame, Sprite rounded)
        {
            var texture = TutorialKeycaps.Texture;
            var parent = HubUi.NewRect(boardFrame, "Level One Teaching Signs", Vector2.zero, Vector2.zero);
            left = new KeySign(parent, "Q", "↺", "逆时针", new Vector2(-440, 26), 0, texture, rounded);
            right = new KeySign(parent, "E", "↻", "顺时针", new Vector2(440, 26), 1, texture, rounded);
            undo = new KeySign(parent, "Z", "", "撤销", new Vector2(440, -96), 2, texture, rounded);
            swim = new KeySign(parent, "W", "↑", "向上游", new Vector2(-440, -120), 3, texture, rounded);
            Reset();
        }

        public void SetHorizontalOffset(float offsetX)
        {
            float clamped = Mathf.Max(310f, offsetX);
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
            float scale = dimmed ? 0.25f : 1f;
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
            readonly RawImage cap;
            readonly Outline glow;
            readonly int keyIndex;

            public float Alpha
            {
                get => group.alpha;
                set => group.alpha = value;
            }

            public void SetPosition(Vector2 position)
            {
                if (rect != null) rect.anchoredPosition = position;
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

    /// <summary>
    /// 教程 2–5 盘面左右两侧的悬浮机制教学牌：复用第 1 关玻璃牌样式与游戏内真实机关图标。
    /// </summary>
    internal sealed class TutorialMechanismSigns : ITutorialSigns
    {
        readonly List<MechanismPlaque> plaques = new List<MechanismPlaque>();

        public TutorialMechanismSigns(RectTransform boardFrame, Sprite rounded, int tutorialStep, LevelBoard board)
        {
            var parent = HubUi.NewRect(boardFrame, "Tutorial Mechanism Signs", Vector2.zero, Vector2.zero);
            switch (tutorialStep)
            {
                case 1:
                    Add(parent, rounded, board, true, 0f, MechanismKind.Spike, "地刺",
                        "空水可停在上面挡位\n小鱼碰上会失败");
                    Add(parent, rounded, board, false, 0f, MechanismKind.Sponge, "海绵",
                        "吸干流进来的整格水\n吸掉后不会再回来");
                    break;
                case 2:
                    Add(parent, rounded, board, true, 0f, MechanismKind.TimedSensor, "时效按钮",
                        "有水压住时开启石闸\n水一离开立刻关闭");
                    Add(parent, rounded, board, false, 0f, MechanismKind.Gate, "石闸门",
                        "水能穿过关闭的石闸\n小鱼穿过必须先开闸");
                    break;
                case 3:
                    Add(parent, rounded, board, true, 0f, MechanismKind.Portal, "传送门",
                        "两门对称互通\n从另一门按重力流出");
                    Add(parent, rounded, board, false, 0f, MechanismKind.Valve, "单向阀",
                        "只放顺箭头的水与鱼\n转动对齐下落方向");
                    break;
                case 4:
                    Add(parent, rounded, board, true, 0f, MechanismKind.Spring, "泉眼",
                        "固定不动的水格\n旋转房间也不会滑走");
                    Add(parent, rounded, board, false, 66f, MechanismKind.Crate, "木箱",
                        "不随重力下落\n箱底有水时才可推动");
                    Add(parent, rounded, board, false, -66f, MechanismKind.PressurePlate, "重压板",
                        "只认木箱\n压住后永久开启石闸");
                    break;
            }
            Reset();
        }

        void Add(RectTransform parent, Sprite rounded, LevelBoard board, bool isLeft, float y,
            MechanismKind kind, string title, string description)
        {
            plaques.Add(new MechanismPlaque(parent, rounded, board, isLeft, y, kind, title, description));
        }

        public void SetHorizontalOffset(float offsetX)
        {
            float clamped = Mathf.Max(310f, offsetX);
            for (int i = 0; i < plaques.Count; i++)
                plaques[i].SetHorizontalOffset(clamped);
        }

        public void Reset()
        {
            for (int i = 0; i < plaques.Count; i++)
                plaques[i].Alpha = 1f;
        }

        public void AcceptRotation(Key key) { }
        public void Moved(bool didSwim) { }
        public void Undid() { }

        public void Update(Keyboard keyboard, bool dimmed = false)
        {
            float fade = Time.unscaledDeltaTime * 6f;
            float targetAlpha = dimmed ? 0.25f : 1f;
            float pulse = (1f + Mathf.Sin(Time.unscaledTime * 2f)) * .5f;
            for (int i = 0; i < plaques.Count; i++)
            {
                plaques[i].Alpha = Mathf.MoveTowards(plaques[i].Alpha, targetAlpha, fade);
                plaques[i].PaintGlow(dimmed ? 0f : pulse);
            }
        }

        sealed class MechanismPlaque
        {
            readonly RectTransform rect;
            readonly CanvasGroup group;
            readonly Outline iconGlow;
            readonly bool isLeft;
            readonly float baseY;

            public float Alpha
            {
                get => group.alpha;
                set => group.alpha = value;
            }

            public MechanismPlaque(RectTransform parent, Sprite rounded, LevelBoard board,
                bool isLeft, float y, MechanismKind kind, string title, string description)
            {
                this.isLeft = isLeft;
                baseY = y;
                var plaque = HubUi.NewImage(parent, "Sign_" + kind,
                    new Vector2(isLeft ? -440f : 440f, y), new Vector2(268f, 112f),
                    rounded, new Color32(14, 33, 44, 225));
                rect = plaque.rectTransform;
                plaque.type = Image.Type.Sliced;
                var edge = plaque.gameObject.AddComponent<Outline>();
                edge.effectColor = new Color32(53, 89, 101, 235);
                edge.effectDistance = new Vector2(1.5f, 1.5f);
                group = plaque.gameObject.AddComponent<CanvasGroup>();
                group.interactable = false;
                group.blocksRaycasts = false;

                var icon = LevelHints.CreateMechanismIcon(plaque.rectTransform, kind, 64f, board, rounded);
                icon.anchoredPosition = new Vector2(-88f, 0f);
                iconGlow = icon.gameObject.AddComponent<Outline>();
                iconGlow.effectDistance = new Vector2(2f, 2f);
                iconGlow.effectColor = new Color(.36f, .85f, 1f, 0f);

                var titleText = HubUi.NewText(plaque.rectTransform, "Title", title, 23,
                    new Color32(126, 238, 232, 255), TextAnchor.MiddleLeft,
                    new Vector2(36f, 26f), new Vector2(172f, 30f));
                titleText.fontStyle = FontStyle.Bold;
                AddShadow(titleText);

                var descText = HubUi.NewText(plaque.rectTransform, "Desc", description, 15,
                    new Color32(235, 247, 249, 255), TextAnchor.UpperLeft,
                    new Vector2(36f, -15f), new Vector2(172f, 52f));
                descText.horizontalOverflow = HorizontalWrapMode.Wrap;
                descText.verticalOverflow = VerticalWrapMode.Overflow;
                descText.lineSpacing = 1.15f;
                AddShadow(descText);
            }

            public void SetHorizontalOffset(float offsetX)
            {
                if (rect != null) rect.anchoredPosition = new Vector2(isLeft ? -offsetX : offsetX, baseY);
            }

            public void PaintGlow(float pulse)
            {
                if (iconGlow != null)
                    iconGlow.effectColor = new Color(.36f, .85f, 1f, pulse * .34f);
            }

            static void AddShadow(Text text)
            {
                var outline = text.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color32(3, 12, 18, 255);
                outline.effectDistance = new Vector2(2f, -2f);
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
