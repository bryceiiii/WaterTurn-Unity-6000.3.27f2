using System;
using UnityEngine;

namespace WaterTurn
{
    /// <summary>
    /// Shared underwater presentation helpers for the player fish across both
    /// uGUI levels (WaterGame) and the 2D world-space Tidal Hall (HubGame).
    /// </summary>
    internal static class FishUnderwaterFx
    {
        public const string UIShaderPath = "Art/Fish/FishUnderwaterUI";
        public const string SpriteShaderPath = "Art/Fish/FishUnderwaterSprite";

        public static readonly int SubmergeId = Shader.PropertyToID("_Submerge");
        public static readonly int FishTimeId = Shader.PropertyToID("_FishTime");

        /// <summary>Deep teal silhouette tint for the underwater floor shadow.</summary>
        public static readonly Color ShadowColor = new Color(0.01f, 0.13f, 0.22f, 0.44f);

        /// <summary>Subtle pale-aqua tint for surface ripples drawn lightly above the fish.</summary>
        public static readonly Color IdleRippleColor = new Color(0.86f, 0.99f, 1.0f, 0.22f);
        public static readonly Color SwimRippleColor = new Color(0.90f, 1.0f, 1.0f, 0.32f);
        public static readonly Color SplashRippleColor = new Color(0.94f, 1.0f, 1.0f, 0.44f);

        public const float IdleRippleMinInterval = 1.85f;
        public const float IdleRippleMaxInterval = 2.65f;
        public const float SwimRippleCooldown = 0.22f;

        static Sprite[] rippleFrames;
        static bool ripplesLoaded;

        public static Sprite[] RippleFrames()
        {
            if (!ripplesLoaded)
            {
                ripplesLoaded = true;
                var loaded = Resources.LoadAll<Sprite>("Art/Hub/Fx/Ripple");
                if (loaded != null && loaded.Length > 0)
                {
                    Array.Sort(loaded, (a, b) => string.CompareOrdinal(a.name, b.name));
                    rippleFrames = loaded;
                }
                else
                {
                    rippleFrames = Array.Empty<Sprite>();
                }
            }
            return rippleFrames;
        }

        public static Material CreateUIMaterial()
        {
            var shader = Resources.Load<Shader>(UIShaderPath);
            if (shader == null) return null;
            var mat = new Material(shader) { name = "Fish Underwater UI" };
            mat.SetFloat(SubmergeId, 1f);
            mat.SetFloat(FishTimeId, Time.unscaledTime);
            return mat;
        }

        public static Material CreateSpriteMaterial()
        {
            var shader = Resources.Load<Shader>(SpriteShaderPath);
            if (shader == null) return null;
            var mat = new Material(shader) { name = "Fish Underwater Sprite" };
            mat.SetFloat(SubmergeId, 1f);
            mat.SetFloat(FishTimeId, Time.unscaledTime);
            return mat;
        }

        public static void UpdateMaterial(Material mat, float submerge, float time)
        {
            if (mat == null) return;
            mat.SetFloat(SubmergeId, Mathf.Clamp01(submerge));
            mat.SetFloat(FishTimeId, time);
        }

        /// <summary>
        /// Gentle idle hover depth factor in [0, 1] so the silhouette shadow breathes
        /// slightly closer and farther from the fish while idling.
        /// </summary>
        public static float IdleBob(float time) => 0.5f + 0.5f * Mathf.Sin(time * 2.2f);
    }
}
