using System.Collections;
using UnityEngine;

namespace WaterTurn
{
    /// <summary>
    /// Owns the in-scene room graph for WaterTurnHub. Campaign levels still load
    /// as scenes; moving between the central hall and chapter rooms swaps board
    /// roots inside this scene.
    /// </summary>
    [DefaultExecutionOrder(-300)]
    public sealed class HubWorldController : MonoBehaviour
    {
        public static HubWorldController Instance { get; private set; }

        public HubRoomView[] rooms = new HubRoomView[0];
        public string centralRoomId = "central";

        HubRoomView current;
        bool transitioning;

        void Awake()
        {
            Instance = this;
            HubProgress.EnsureMigrated();
            if (rooms == null || rooms.Length == 0)
                rooms = GetComponentsInChildren<HubRoomView>(true);

            int returnChapter = GameSession.ConsumeReturnChapter();
            int spawn = -1;
            if (returnChapter >= 0 && HubRooms.TryGetCentralDoor(returnChapter, out var door))
                spawn = door.spawnCell;
            ActivateRoomImmediate(Find(centralRoomId), spawn);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public HubRoomView Find(string id)
        {
            foreach (var room in rooms)
                if (room != null && room.roomId == id) return room;
            return null;
        }

        public void HandleDoor(HubRoomView from, HubDoorSpec door)
        {
            if (transitioning || door == null) return;
            if (door.action == HubDoorAction.Chapter)
            {
                if (!HubProgress.ChapterDoorUnlocked(door.chapter))
                {
                    from.SetStatus("先完成前一章的四个关卡，这道门才会回应。");
                    return;
                }
                HubProgress.MarkPrologueDone();
                EnterRoom(HubRooms.Chapter(door.chapter).Id);
                return;
            }

            if (door.action == HubDoorAction.Hidden)
            {
                if (!GameSession.HiddenUnlocked)
                {
                    from.SetStatus("隐藏水道还没有苏醒。");
                    return;
                }
                WaterFx.GoToLevel(Campaign.VisibleLevels);
            }
        }

        public void StartChapter(int chapter)
        {
            if (transitioning) return;
            int start = GameSession.BeginChapterRun(chapter);
            WaterFx.GoToLevel(start);
        }

        public void ReturnToCentral()
        {
            if (transitioning) return;
            int chapter = current != null && current.Spec != null ? current.Spec.Chapter : -1;
            int spawn = -1;
            if (chapter >= 0 && HubRooms.TryGetCentralDoor(chapter, out var door))
                spawn = door.spawnCell;
            EnterRoom(centralRoomId, spawn);
        }

        public void EnterRoom(string roomId, int spawn = -1)
        {
            var target = Find(roomId);
            if (target == null || target == current || transitioning) return;
            StartCoroutine(EnterRoomRoutine(target, spawn));
        }

        IEnumerator EnterRoomRoutine(HubRoomView target, int spawn)
        {
            transitioning = true;
            yield return WaterFx.Close();
            ActivateRoomImmediate(target, spawn);
            yield return new WaitForSecondsRealtime(WaterFx.BlackHoldSeconds);
            yield return WaterFx.Open();
            transitioning = false;
        }

        void ActivateRoomImmediate(HubRoomView target, int spawn)
        {
            if (target == null) return;
            if (current != null && current != target) current.gameObject.SetActive(false);
            current = target;
            current.Prepare(this, spawn);
            current.gameObject.SetActive(true);
        }

#if UNITY_EDITOR
        public void DebugReturnToCentral() => ReturnToCentral();

        public void DebugEnterChapter(int chapter)
        {
            var room = HubRooms.Chapter(chapter);
            if (room != null) EnterRoom(room.Id);
        }

        public HubRoomView DebugCurrentRoom => current;
#endif
    }
}
