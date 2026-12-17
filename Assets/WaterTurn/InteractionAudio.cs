using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WaterTurn
{
    internal sealed class InteractionAudio
    {
        internal const float RoomRotateVolume = .14f;
        internal const float ButtonHoverVolume = .16f;
        internal const float ButtonClickVolume = .30f;
        internal const float LevelClearVolume = .38f;

        internal const double RoomRotateCooldown = .15d;
        internal const double ButtonHoverCooldown = .12d;
        internal const double ButtonClickCooldown = .09d;
        internal const double LevelClearCooldown = 1.0d;

        static InteractionAudio current;

        readonly AudioSource source;
        readonly AudioSource dynamicSource;
        readonly AudioClip sponge, gateOpen, gateClose, crate, portal, portalLegacy, death;
        readonly AudioClip roomRotate, buttonHover, buttonClick, levelClear, threeStarClear;
        readonly AudioClip sensorPress, waterBridge, palaceLit;
        readonly AudioClip heavyPlatePress, valveReverse;

        double lastRoomRotateAt = double.NegativeInfinity;
        double lastButtonHoverAt = double.NegativeInfinity;
        double lastButtonClickAt = double.NegativeInfinity;
        double lastLevelClearAt = double.NegativeInfinity;

        internal bool HasRoomRotateClip => roomRotate != null;
        internal int RoomRotatePlayCount { get; private set; }
        internal int ButtonHoverPlayCount { get; private set; }
        internal int ButtonClickPlayCount { get; private set; }
        internal int LevelClearPlayCount { get; private set; }

        public InteractionAudio(GameObject owner, AudioSource sharedDynamicSource = null)
        {
            // Some authored levels use a screen-space canvas and have no listener.
            if (UnityEngine.Object.FindFirstObjectByType<AudioListener>() == null)
                owner.AddComponent<AudioListener>();

            AudioSource existing = null;
            foreach (var candidate in owner.GetComponents<AudioSource>())
            {
                if (candidate != sharedDynamicSource)
                {
                    existing = candidate;
                    break;
                }
            }

            source = existing != null ? existing : owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.pitch = 1f;

            dynamicSource = sharedDynamicSource != null ? sharedDynamicSource : source;

            sponge = Resources.Load<AudioClip>("Audio/BubblePop");
            gateOpen = Resources.Load<AudioClip>("Audio/GateOpen");
            gateClose = Resources.Load<AudioClip>("Audio/GateClose");
            crate = Resources.Load<AudioClip>("Audio/CratePush");
            portal = Resources.Load<AudioClip>("Audio/WaterDrop");
            portalLegacy = Resources.Load<AudioClip>("Audio/PortalTransit");
            death = Resources.Load<AudioClip>("Audio/FishDeath");

            roomRotate = Resources.Load<AudioClip>("Audio/WaterSwish");
            buttonHover = Resources.Load<AudioClip>("Audio/ButtonHover");
            buttonClick = Resources.Load<AudioClip>("Audio/ButtonClick");
            levelClear = Resources.Load<AudioClip>("Audio/LevelClear");
            threeStarClear = Resources.Load<AudioClip>("Audio/ThreeStarClear");
            sensorPress = Resources.Load<AudioClip>("Audio/SensorPress");
            waterBridge = Resources.Load<AudioClip>("Audio/WaterBridge");
            palaceLit = Resources.Load<AudioClip>("Audio/PalaceLit");
            heavyPlatePress = Resources.Load<AudioClip>("Audio/HeavyPlatePress");
            valveReverse = Resources.Load<AudioClip>("Audio/ValveReverse");

            current = this;
        }

        public void PlaySponge() => PlaySteadyOneShot(sponge, MixOr(m => m.sponge, .045f));
        public void PlayPortal()
        {
            var mix = AudioMixConfig.Current;
            bool useLegacy = mix != null && mix.portalVariant == PortalSoundVariant.PortalTransit && portalLegacy != null;
            AudioClip clip = useLegacy ? portalLegacy : portal;
            float volume = useLegacy ? mix.portalTransit : MixOr(m => m.portal, .085f);
            PlaySteadyOneShot(clip, volume);
        }
        public void PlayDeath() => PlaySteadyOneShot(death, MixOr(m => m.death, .18f));
        public void PlaySensorPress() => PlaySteadyOneShot(sensorPress, MixOr(m => m.sensorPress, AudioMixConfig.DefaultSensorPress));
        public void PlayWaterBridge() => PlaySteadyOneShot(waterBridge, MixOr(m => m.waterBridge, AudioMixConfig.DefaultWaterBridge));
        public void PlayPalaceLit() => PlaySteadyOneShot(palaceLit, MixOr(m => m.palaceLit, AudioMixConfig.DefaultPalaceLit));

        public void PlayRatingBead(int beadIndex)
        {
            if (beadIndex >= 2)
            {
                AudioClip starClip = threeStarClear ?? levelClear;
                if (starClip != null)
                    PlaySteadyOneShot(starClip, MixOr(m => m.threeStarClear, AudioMixConfig.DefaultThreeStarClear));
                return;
            }
            AudioClip clip = sensorPress ?? buttonClick;
            if (clip == null) return;
            AudioSource target = dynamicSource != null ? dynamicSource : source;
            if (target == null) return;
            if (target == dynamicSource)
                target.pitch = 1f + Mathf.Clamp(beadIndex, 0, 2) * .09f;
            float baseVol = MixOr(m => m.ratingBead, AudioMixConfig.DefaultRatingBead);
            target.PlayOneShot(clip, AudioMixConfig.Scale(baseVol));
        }

        public bool PlayRoomRotate(bool stopPrevious = true)
        {
            if (roomRotate == null || dynamicSource == null) return false;
            double now = Time.unscaledTimeAsDouble;
            if (now - lastRoomRotateAt < RoomRotateCooldown) return false;
            lastRoomRotateAt = now;

            if (stopPrevious && dynamicSource != source)
                dynamicSource.Stop();
            if (dynamicSource != source)
                dynamicSource.pitch = UnityEngine.Random.Range(.97f, 1.03f);

            dynamicSource.PlayOneShot(roomRotate, AudioMixConfig.Scale(MixOr(m => m.roomRotate, RoomRotateVolume)));
            RoomRotatePlayCount++;
            return true;
        }

        public bool PlayButtonHover()
        {
            if (buttonHover == null || source == null) return false;
            double now = Time.unscaledTimeAsDouble;
            if (now - lastButtonHoverAt < ButtonHoverCooldown) return false;
            if (now - lastButtonClickAt < ButtonHoverCooldown) return false;
            lastButtonHoverAt = now;

            PlaySteadyOneShot(buttonHover, MixOr(m => m.buttonHover, ButtonHoverVolume));
            ButtonHoverPlayCount++;
            return true;
        }

        public bool PlayButtonClick()
        {
            if (buttonClick == null || source == null) return false;
            double now = Time.unscaledTimeAsDouble;
            if (now - lastButtonClickAt < ButtonClickCooldown) return false;
            lastButtonClickAt = now;

            PlaySteadyOneShot(buttonClick, MixOr(m => m.buttonClick, ButtonClickVolume));
            ButtonClickPlayCount++;
            return true;
        }

        public bool PlayLevelClear()
        {
            if (levelClear == null || source == null) return false;
            double now = Time.unscaledTimeAsDouble;
            if (now - lastLevelClearAt < LevelClearCooldown) return false;
            lastLevelClearAt = now;

            PlaySteadyOneShot(levelClear, MixOr(m => m.levelClear, LevelClearVolume));
            LevelClearPlayCount++;
            return true;
        }

        public void BindButtons(Transform root)
        {
            if (root == null) return;
            foreach (var button in root.GetComponentsInChildren<Button>(true))
                BindButton(button);
        }

        public static void BindButton(Button button)
        {
            if (button == null || button.TryGetComponent<MobileControls.TouchPressFeedback>(out _)) return;
            var hook = button.GetComponent<UiButtonAudio>();
            if (hook == null)
                hook = button.gameObject.AddComponent<UiButtonAudio>();
            hook.Bind(button);
        }

        internal static bool PlayCurrentButtonHover()
        {
            return current != null && current.source != null && current.PlayButtonHover();
        }

        internal static bool PlayCurrentButtonClick()
        {
            return current != null && current.source != null && current.PlayButtonClick();
        }

        static float MixOr(Func<AudioMixConfig, float> selector, float fallback)
        {
            var mix = AudioMixConfig.Current;
            return mix != null ? selector(mix) : fallback;
        }

        void PlaySteadyOneShot(AudioClip clip, float volumeScale = 1f)
        {
            if (clip == null || source == null) return;
            if (!Mathf.Approximately(source.pitch, 1f))
                source.pitch = 1f;
            source.PlayOneShot(clip, AudioMixConfig.Scale(volumeScale));
        }

        public void PlayCrateMovement(Position before, Position after)
        {
            for (int i = 0; i < before.Boxes.Length; i++)
            {
                if (before.Boxes[i] == after.Boxes[i]) continue;
                PlaySteadyOneShot(crate, MixOr(m => m.crate, 1f));
                break;
            }
        }

        public void PlayMechanismChanges(Level level, Position before, Position after)
        {
            foreach (int plate in level.Plates)
            {
                if (before.HasBox(plate) || !after.HasBox(plate)) continue;
                PlaySteadyOneShot(heavyPlatePress, MixOr(m => m.heavyPlatePress, AudioMixConfig.DefaultHeavyPlatePress));
                break;
            }

            if (Puzzle.Reversed(level, before) != Puzzle.Reversed(level, after))
                PlaySteadyOneShot(valveReverse, MixOr(m => m.valveReverse, AudioMixConfig.DefaultValveReverse));
        }

        public void PlayGateChanges(Level level, Position before, Position after)
        {
            bool mainChanged = before.Gate != after.Gate && level.Tiles.IndexOf('D') >= 0;
            bool plateChanged = level.HasPlateGate && before.PlateGate != after.PlateGate;
            if ((mainChanged && after.Gate) || (plateChanged && after.PlateGate))
                PlaySteadyOneShot(gateOpen, MixOr(m => m.gateOpen, 1f));
            if ((mainChanged && !after.Gate) || (plateChanged && !after.PlateGate))
                PlaySteadyOneShot(gateClose, MixOr(m => m.gateClose, 1f));
        }

        public static Queue<float> PortalCueTimes(List<PortalTransit>[] paths, bool boxTransits)
        {
            if (paths == null && !boxTransits) return null;

            // Match the entrance phase in the board animation. Water and boxes
            // that enter on the same beat share one sound.
            var times = new SortedSet<float>();
            if (boxTransits) times.Add(.25f);
            if (paths != null)
                foreach (var path in paths)
                    if (path != null)
                        for (int hop = 0; hop < path.Count; hop++)
                            times.Add((3f * hop + 1f) / (3f * path.Count + 1f));

            return new Queue<float>(times);
        }

        public void PlayPortalCues(Queue<float> times, float progress)
        {
            while (times != null && times.Count > 0 && times.Peek() <= progress)
            {
                times.Dequeue();
                PlayPortal();
            }
        }
    }

    internal sealed class UiButtonAudio : MonoBehaviour, IPointerEnterHandler
    {
        Button boundButton;

        public void Bind(Button button)
        {
            if (button == null || boundButton == button) return;
            boundButton = button;
            button.onClick.AddListener(HandleClick);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (boundButton == null || !boundButton.IsInteractable()) return;
            InteractionAudio.PlayCurrentButtonHover();
        }

        void HandleClick()
        {
            if (boundButton == null || !boundButton.IsInteractable()) return;
            InteractionAudio.PlayCurrentButtonClick();
        }
    }
}
