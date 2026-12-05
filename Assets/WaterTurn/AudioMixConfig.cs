using UnityEngine;

namespace WaterTurn
{
    [CreateAssetMenu(fileName = "AudioMixConfig", menuName = "WaterTurn/Audio Mix Config")]
    public sealed class AudioMixConfig : ScriptableObject
    {
        const string ResourcePath = "Audio/AudioMixConfig";
        const string MusicVolumeKey = "WaterTurn.MusicVolume";
        const string EffectsVolumeKey = "WaterTurn.EffectsVolume";

        internal static float MusicVolume { get; private set; }
        internal static float EffectsVolume { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void LoadVolumes()
        {
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, 1f));
            EffectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsVolumeKey, 1f));
        }

        internal static void SetVolume(bool music, float value)
        {
            if (music) MusicVolume = value;
            else EffectsVolume = value;
            PlayerPrefs.SetFloat(music ? MusicVolumeKey : EffectsVolumeKey, value);
        }

        static AudioMixConfig cached;

        public static AudioMixConfig Current
        {
            get
            {
                if (cached == null)
                    cached = Resources.Load<AudioMixConfig>(ResourcePath);
                return cached;
            }
        }

        [Header("主音量")]
        [Range(0f, 1.5f)] public float masterSfx = 1f;

        internal const float DefaultLevelMusicVolume = .045f;
        internal const float DefaultHubMusicVolume = .035f;
        [Header("背景音乐")]
        [Range(0f, 1f)] public float levelMusic = DefaultLevelMusicVolume;
        [Range(0f, 1f)] public float hubMusic = DefaultHubMusicVolume;

        [Header("关卡过渡")]
        [Range(0f, 1.5f)] public float irisTransition = .075f;
        [Range(0f, 1f)] public float irisRestartScale = .50f;
        [Range(0f, 1.5f), Tooltip("死亡泡泡过渡音效（BubbleTransition）")] public float bubbleTransition = .55f;

        [Header("核心交互")]
        [Range(0f, 1.5f)] public float portal = .085f;
        [Range(0f, 1.5f), Tooltip("水块落水声（splash1 / splash2）")] public float splash = .55f;
        [Range(0f, 1.5f)] public float roomRotate = .085f;
        [Range(0f, 1.5f)] public float sponge = .045f;
        [Range(0f, 1.5f)] public float crate = 1f;
        [Range(0f, 1.5f)] public float gateOpen = .065f;
        [Range(0f, 1.5f)] public float gateClose = .045f;
        [Range(0f, 1.5f)] public float death = 1f;
        internal const float DefaultSensorPress = .08f;
        internal const float DefaultWaterBridge = .64f;
        [Range(0f, 1.5f)] public float sensorPress = DefaultSensorPress;
        [Range(0f, 1.5f)] public float waterBridge = DefaultWaterBridge;

        [Header("UI 与通关")]
        [Range(0f, 1.5f)] public float buttonHover = .16f;
        [Range(0f, 1.5f)] public float buttonClick = .30f;
        [Range(0f, 1.5f)] public float levelClear = .095f;
        internal const float DefaultPalaceLit = .075f;
        [Range(0f, 1.5f)] public float palaceLit = DefaultPalaceLit;

        internal static float Scale(float clipVolume)
        {
            var mix = Current;
            return clipVolume * EffectsVolume * (mix != null ? mix.masterSfx : 1f);
        }
    }
}
