using System;
using System.Collections.Generic;
using UnityEngine;

namespace WaterTurn
{
    internal sealed class InteractionAudio
    {
        readonly AudioSource source;
        readonly AudioClip sponge, gateOpen, gateClose, crate, portal, death;

        public InteractionAudio(GameObject owner)
        {
            // Some authored levels use a screen-space canvas and have no listener.
            if (UnityEngine.Object.FindFirstObjectByType<AudioListener>() == null)
                owner.AddComponent<AudioListener>();

            source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            sponge = Resources.Load<AudioClip>("Audio/SpongeAbsorb");
            gateOpen = Resources.Load<AudioClip>("Audio/GateOpen");
            gateClose = Resources.Load<AudioClip>("Audio/GateClose");
            crate = Resources.Load<AudioClip>("Audio/CratePush");
            portal = Resources.Load<AudioClip>("Audio/PortalTransit");
            death = Resources.Load<AudioClip>("Audio/FishDeath");
        }

        public void PlaySponge() => source.PlayOneShot(sponge);
        public void PlayPortal() => source.PlayOneShot(portal);
        public void PlayDeath() => source.PlayOneShot(death);

        public void PlayCrateMovement(Position before, Position after)
        {
            for (int i = 0; i < before.Boxes.Length; i++)
            {
                if (before.Boxes[i] == after.Boxes[i]) continue;
                source.PlayOneShot(crate);
                break;
            }
        }

        public void PlayGateChanges(Level level, Position before, Position after)
        {
            bool mainChanged = before.Gate != after.Gate &&
                (level.Tiles.IndexOf('D') >= 0 || level.HasInvertedGate);
            bool plateChanged = level.HasPlateGate && before.PlateGate != after.PlateGate;
            if ((mainChanged && after.Gate) || (plateChanged && after.PlateGate))
                source.PlayOneShot(gateOpen);
            if ((mainChanged && !after.Gate) || (plateChanged && !after.PlateGate))
                source.PlayOneShot(gateClose);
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
}
