using UnityEngine;
using UnityEngine.UI;

namespace WaterTurn
{
    /// <summary>
    /// Binds one authored hub room to the shared turn-puzzle runtime. The room
    /// owns no game rules of its own; it turns a focused tideheart into an
    /// explicit E / Enter interaction.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class HubRoomView : MonoBehaviour
    {
        public string roomId = "central";
        public WaterGame game;
        public LevelDefinition definition;
        public LevelBoard board;
        public GameHud hud;
        public HubChapterPearlView pearl;

        HubWorldController controller;
        HubRoomSpec spec;
        int spawnCell = -1;
        Text[] doorLabels = new Text[0];
        HubHeartView[] hearts = new HubHeartView[0];
        RectTransform promptRoot;
        Image promptGlow;
        Text promptText;
        HubDoorSpec focusedDoor;
        float promptClock;

        public HubRoomSpec Spec => spec;

        void Awake()
        {
            ResolveSpec();
            WireGame();
        }

        void OnEnable()
        {
            ResolveSpec();
            WireGame();
            if (spec == null) return;
            if (pearl != null) pearl.Hide();
            if (game != null) game.SetInputLocked(false);
            EnsureHeartViews();
            EnsureDoorLabels();
            RefreshDoorLabels();
            EnsurePrompt();
            HandleFocusChanged(-1);
        }

        void OnDisable()
        {
            if (promptRoot != null) promptRoot.gameObject.SetActive(false);
            focusedDoor = null;
        }

        void OnDestroy()
        {
            if (game == null) return;
            game.HubFocusChanged -= HandleFocusChanged;
            game.HubInteractionRequested -= HandleInteractionRequested;
            game.HubExitRequested -= HandleExitRequested;
        }

        public void Prepare(HubWorldController owner, int preferredSpawn = -1)
        {
            controller = owner;
            ResolveSpec();
            spawnCell = preferredSpawn;
            WireGame();
            ConfigureGame();
        }

        void ResolveSpec()
        {
            if (spec != null && spec.Id == roomId) return;
            spec = HubRooms.Find(roomId);
        }

        void WireGame()
        {
            if (game == null) return;
            game.HubFocusChanged -= HandleFocusChanged;
            game.HubFocusChanged += HandleFocusChanged;
            game.HubInteractionRequested -= HandleInteractionRequested;
            game.HubInteractionRequested += HandleInteractionRequested;
            game.HubExitRequested -= HandleExitRequested;
            game.HubExitRequested += HandleExitRequested;
            ConfigureGame();
        }

        void ConfigureGame()
        {
            if (game == null || spec == null) return;
            var triggers = new int[spec.Doors.Length];
            for (int i = 0; i < triggers.Length; i++) triggers[i] = spec.Doors[i].triggerCell;
            game.ConfigureHub(
                triggers,
                spawnCell,
                spec.Title,
                spec.Hint,
                spec.Mechanism);
        }

        void HandleFocusChanged(int triggerCell)
        {
            focusedDoor = FindDoor(triggerCell);
            int focusedIndex = focusedDoor == null ? -1 : System.Array.IndexOf(spec.Doors, focusedDoor);
            for (int i = 0; i < hearts.Length; i++)
            {
                var door = i < spec.Doors.Length ? spec.Doors[i] : null;
                if (hearts[i] != null)
                    hearts[i].SetFocus(i == focusedIndex, door != null && IsDoorAvailable(door));
            }

            if (focusedDoor == null)
            {
                HidePrompt();
                return;
            }

            bool available = IsDoorAvailable(focusedDoor);
            ShowPrompt(PromptFor(focusedDoor, available), available);
            if (available)
                SetStatus(StatusFor(focusedDoor));
            else
                SetStatus(LockedReason(focusedDoor));
        }

        void HandleInteractionRequested(int triggerCell)
        {
            var door = FindDoor(triggerCell);
            if (door == null) return;
            if (!IsDoorAvailable(door))
            {
                SetStatus(LockedReason(door));
                return;
            }

            HidePrompt();
            if (door.action == HubDoorAction.Pearl)
            {
                HubProgress.MarkRoomSolved(door.chapter);
                StartChapter();
                return;
            }
            if (controller != null) controller.HandleDoor(this, door);
        }

        HubDoorSpec FindDoor(int triggerCell)
        {
            if (spec == null) return null;
            foreach (var door in spec.Doors)
                if (door.triggerCell == triggerCell) return door;
            return null;
        }

        bool IsDoorAvailable(HubDoorSpec door)
        {
            if (door == null) return false;
            if (door.action == HubDoorAction.Hidden) return GameSession.HiddenUnlocked;
            if (door.action == HubDoorAction.Pearl) return spec != null && spec.Chapter >= 0;
            return HubProgress.ChapterDoorUnlocked(door.chapter);
        }

        string PromptFor(HubDoorSpec door, bool available)
        {
            if (door.action == HubDoorAction.Hidden)
                return available ? "E / Enter   进入隐藏水道" : "潮心沉寂 · 完成第 01 关后开启";
            if (door.action == HubDoorAction.Pearl)
            {
                bool cleared = HubProgress.RoomSolved(door.chapter);
                return "E / Enter   " + (cleared ? "重玩第" : "共鸣并开始第")
                    + (door.chapter + 1) + "章";
            }
            return available
                ? "E / Enter   进入第" + (door.chapter + 1) + "章"
                : "潮心沉寂 · 先完成第" + door.chapter + "章";
        }

        string StatusFor(HubDoorSpec door)
        {
            if (door.action == HubDoorAction.Hidden) return "隐藏潮心正在低声回响。";
            if (door.action == HubDoorAction.Pearl) return "潮心与你共鸣。";
            return "第" + (door.chapter + 1) + "章的潮心已经苏醒。";
        }

        string LockedReason(HubDoorSpec door)
        {
            if (door == null) return "这道潮心还没有回应。";
            if (door.action == HubDoorAction.Hidden) return "隐藏潮心仍在沉睡：先完成全部二十五关。";
            if (door.chapter <= 0) return "这道潮心还没有回应。";
            return "潮心沉寂：先完成第" + door.chapter + "章的四关。";
        }

        void HandleExitRequested()
        {
            if (spec == null) return;
            if (spec.Chapter >= 0) ExitToCentral();
            else SetStatus("已经在潮汐大厅。");
        }

        public void ShowPearl(int chapter)
        {
            if (pearl == null)
            {
                pearl = gameObject.GetComponent<HubChapterPearlView>();
                if (pearl == null) pearl = gameObject.AddComponent<HubChapterPearlView>();
            }
            if (game != null) game.SetInputLocked(true);
            pearl.Show(this, chapter);
            SetStatus("潮心已唤醒。");
        }

        public void StartChapter()
        {
            if (controller != null && spec != null && spec.Chapter >= 0)
                controller.StartChapter(spec.Chapter);
        }

        public void ExitToCentral()
        {
            if (controller != null) controller.ReturnToCentral();
        }

        public void SetStatus(string message)
        {
            if (game != null) game.SetHubStatus(message);
        }

        System.Collections.IEnumerator OpenSolvedPearl()
        {
            // Let WaterGame finish its first Load before locking input and
            // placing the pearl overlay above the board.
            yield return null;
            if (!isActiveAndEnabled) yield break;
            ShowPearl(spec.Chapter);
        }

        public void DebugMarkSolved()
        {
            if (spec == null || spec.Chapter < 0) return;
            HubProgress.MarkRoomSolved(spec.Chapter);
            ShowPearl(spec.Chapter);
        }

        void Update()
        {
            if (promptRoot == null || !promptRoot.gameObject.activeSelf || promptGlow == null) return;
            promptClock += Time.unscaledDeltaTime;
            float pulse = 1f + Mathf.Sin(promptClock * 3.4f) * .035f;
            promptRoot.localScale = Vector3.one * pulse;
            promptGlow.color = new Color(0.30f, 0.95f, 0.91f,
                .12f + Mathf.Sin(promptClock * 2.7f) * .035f);
        }

        void EnsureHeartViews()
        {
            if (spec == null || board == null || board.room == null) return;
            if (hearts.Length == spec.Doors.Length) return;
            hearts = new HubHeartView[spec.Doors.Length];
            int width = definition != null && definition.rows != null && definition.rows.Length > 0
                ? definition.rows[0].Length
                : 13;
            int height = definition != null && definition.rows != null ? definition.rows.Length : 1;
            for (int i = 0; i < spec.Doors.Length; i++)
            {
                var door = spec.Doors[i];
                int x = door.doorCell % width;
                int y = door.doorCell / width;
                var doorPosition = new Vector2(
                    (x - (width - 1) * .5f) * board.cell,
                    ((height - 1) * .5f - y) * board.cell);
                int tx = door.triggerCell % width;
                int ty = door.triggerCell / width;
                var triggerPosition = new Vector2(
                    (tx - (width - 1) * .5f) * board.cell,
                    ((height - 1) * .5f - ty) * board.cell);
                var position = Vector2.Lerp(triggerPosition, doorPosition, .56f);
                var go = new GameObject("TideHeart " + i);
                go.transform.SetParent(board.room, false);
                var heart = go.AddComponent<HubHeartView>();
                heart.Build(go.transform, position, board.cell,
                    spec.IsCentral ? "" : "潮心");
                hearts[i] = heart;
            }
        }

        void EnsurePrompt()
        {
            if (promptRoot != null || hud == null) return;
            promptRoot = HubUi.NewRect(hud.transform, "HubHeartPrompt",
                new Vector2(-220f, -280f), new Vector2(540f, 58f));
            promptRoot.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;

            promptGlow = HubUi.NewImage(promptRoot, "PromptGlow", Vector2.zero,
                new Vector2(600f, 110f), HubArt.Glow,
                new Color(0.30f, 0.95f, 0.91f, .12f));
            promptGlow.transform.SetAsFirstSibling();

            var panel = promptRoot.gameObject.AddComponent<Image>();
            panel.color = new Color(0.035f, 0.12f, 0.14f, .96f);
            panel.raycastTarget = false;

            var key = HubUi.NewImage(promptRoot, "Keycap", new Vector2(-218f, 0f),
                new Vector2(42f, 42f), null, new Color32(120, 239, 234, 255));
            HubUi.NewText(key.transform, "Letter", "E", 20,
                new Color32(6, 32, 36, 255), TextAnchor.MiddleCenter,
                Vector2.zero, new Vector2(42f, 42f)).fontStyle = FontStyle.Bold;

            promptText = HubUi.NewText(promptRoot, "Prompt", "", 17,
                new Color32(220, 255, 250, 255), TextAnchor.MiddleLeft,
                new Vector2(34f, 0f), new Vector2(440f, 44f));
            promptText.fontStyle = FontStyle.Bold;
            promptRoot.gameObject.SetActive(false);
        }

        void ShowPrompt(string message, bool available)
        {
            EnsurePrompt();
            if (promptRoot == null) return;
            LocalizedLabel.Set(promptText, message);
            promptText.color = available
                ? new Color32(220, 255, 250, 255)
                : new Color32(156, 174, 175, 235);
            promptGlow.color = available
                ? new Color(0.30f, 0.95f, 0.91f, .12f)
                : new Color(0.30f, 0.40f, 0.40f, .07f);
            promptRoot.gameObject.SetActive(true);
            promptClock = 0f;
        }

        void HidePrompt()
        {
            if (promptRoot != null) promptRoot.gameObject.SetActive(false);
        }

        void EnsureDoorLabels()
        {
            if (spec == null || board == null || board.room == null || spec.IsCentral == false) return;
            if (doorLabels.Length == spec.Doors.Length) return;
            doorLabels = new Text[spec.Doors.Length];
            int width = 0;
            if (definition != null && definition.rows != null && definition.rows.Length > 0)
                width = definition.rows[0].Length;
            if (width <= 0) width = 13;
            int height = definition != null && definition.rows != null ? definition.rows.Length : 1;
            for (int i = 0; i < spec.Doors.Length; i++)
            {
                var door = spec.Doors[i];
                int x = door.doorCell % width;
                int y = door.doorCell / width;
                float labelOffset = y >= height - 2 ? board.cell * .58f : -board.cell * .58f;
                var position = new Vector2(
                    (x - (width - 1) * .5f) * board.cell,
                    ((height - 1) * .5f - y) * board.cell + labelOffset);
                doorLabels[i] = HubUi.NewText(board.room, "HubDoorLabel " + i, "", 14,
                    Color.white, TextAnchor.MiddleCenter, position, new Vector2(board.cell * 1.35f, 24f));
                doorLabels[i].fontStyle = FontStyle.Bold;
            }
        }

        void RefreshDoorLabels()
        {
            if (spec == null || doorLabels == null) return;
            for (int i = 0; i < doorLabels.Length && i < spec.Doors.Length; i++)
            {
                var door = spec.Doors[i];
                var label = doorLabels[i];
                if (label == null) continue;
                if (door.action == HubDoorAction.Hidden)
                {
                    bool open = GameSession.HiddenUnlocked;
                    LocalizedLabel.Set(label, open ? "隐藏" : "隐藏 · 锁");
                    label.color = open
                        ? new Color32(255, 214, 140, 255)
                        : new Color32(128, 142, 144, 190);
                }
                else
                {
                    bool open = HubProgress.ChapterDoorUnlocked(door.chapter);
                    LocalizedLabel.Set(label, "第" + (door.chapter + 1) + "章" + (open ? "" : " · 锁"));
                    label.color = open
                        ? new Color32(120, 239, 234, 255)
                        : new Color32(128, 142, 144, 190);
                }
            }
        }
    }
}
