using System.Collections;
using UnityEngine;

namespace WaterTurn
{
    internal sealed class SceneMusic : MonoBehaviour
    {
        AudioSource source;
        Coroutine fade;
        float volumeBeforeSettings;

        void LateUpdate()
        {
            if (source != null)
                source.volume = volumeBeforeSettings * AudioMixConfig.MusicVolume;
        }

        public void Play(string resourcePath, float volume)
        {
            if (source == null)
            {
                var clip = Resources.Load<AudioClip>(resourcePath);
                if (clip == null) return;
                source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.loop = true;
                source.priority = 200;
                source.clip = clip;
            }

            if (!source.isPlaying)
            {
                volumeBeforeSettings = source.volume = 0f;
                source.Play();
            }
            FadeTo(volume, .9f);
        }

        public void FadeOut()
        {
            if (source != null && source.isPlaying)
                FadeTo(0f, .55f);
        }

        void FadeTo(float volume, float seconds)
        {
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(FadeRoutine(volume, seconds));
        }

        IEnumerator FadeRoutine(float volume, float seconds)
        {
            float from = volumeBeforeSettings;
            for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
            {
                volumeBeforeSettings = Mathf.SmoothStep(from, volume, elapsed / seconds);
                yield return null;
            }
            volumeBeforeSettings = volume;
            if (volume <= 0f) source.Stop();
            fade = null;
        }
    }
}
