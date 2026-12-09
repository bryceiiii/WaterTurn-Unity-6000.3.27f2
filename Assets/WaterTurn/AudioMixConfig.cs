using UnityEngine;

namespace WaterTurn
{
    public enum PortalSoundVariant
    {
        WaterDrop = 0,
        PortalTransit = 1,
    }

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
        internal const float DefaultCutsceneVolume = .45f;
        [Header("背景音乐")]
        [Range(0f, 1f)] public float levelMusic = DefaultLevelMusicVolume;
        [Range(0f, 1f)] public float hubMusic = DefaultHubMusicVolume;
        [Range(0f, 1f), Tooltip("开场 / 结局等过场视频基础音量（受音乐音量滑条控制）")]
        public float cutscene = DefaultCutsceneVolume;

        [Header("关卡过渡")]
        [Range(0f, 1.5f)] public float irisTransition = .075f;
        [Range(0f, 1f)] public float irisRestartScale = .50f;
        [Range(0f, 1.5f), Tooltip("死亡泡泡过渡音效（BubbleTransition）")] public float bubbleTransition = .55f;

        [Header("核心交互")]
        [Tooltip("切换对比当前 WaterDrop 与 220210fa8f 的 PortalTransit")]
        public PortalSoundVariant portalVariant = PortalSoundVariant.WaterDrop;
        [Range(0f, 1.5f), Tooltip("WaterDrop 模式下的传送门音量")] public float portal = .085f;
        [Range(0f, 1.5f), Tooltip("PortalTransit（220210fa8f）模式下的传送门音量")] public float portalTransit = 1f;
        [Range(0f, 1.5f), Tooltip("水块落水声（splash1 / splash2）")] public float splash = .55f;
        [Range(0f, 1.5f)] public float roomRotate = InteractionAudio.RoomRotateVolume;
        [Range(0f, 1.5f)] public float sponge = .045f;
        [Range(0f, 1.5f)] public float crate = 1f;
        [Range(0f, 1.5f)] public float gateOpen = 1f;
        [Range(0f, 1.5f)] public float gateClose = 1f;
        [Range(0f, 1.5f)] public float death = 1f;
        internal const float DefaultSensorPress = .58f;
        internal const float DefaultWaterBridge = .64f;
        internal const float DefaultHeavyPlatePress = .65f;
        internal const float DefaultValveReverse = .28f;
        [Range(0f, 1.5f)] public float sensorPress = DefaultSensorPress;
        [Range(0f, 1.5f)] public float waterBridge = DefaultWaterBridge;
        [Range(0f, 1.5f)] public float heavyPlatePress = DefaultHeavyPlatePress;
        [Range(0f, 1.5f)] public float valveReverse = DefaultValveReverse;

        [Header("UI 与通关")]
        [Range(0f, 1.5f)] public float buttonHover = .16f;
        [Range(0f, 1.5f)] public float buttonClick = .30f;
        [Range(0f, 1.5f), Tooltip("小鱼进入出口漩涡时的通关音效（LevelClear）")] public float levelClear = .38f;
        internal const float DefaultRatingBead = .46f;
        [Range(0f, 1.5f), Tooltip("结算卡第 1~2 颗潮珠点亮音效")] public float ratingBead = DefaultRatingBead;
        internal const float DefaultThreeStarClear = .55f;
        [Range(0f, 1.5f), Tooltip("结算卡满 3 珠（三星通关）音效（ThreeStarClear）")] public float threeStarClear = DefaultThreeStarClear;
        internal const float DefaultPalaceLit = .56f;
        [Range(0f, 1.5f)] public float palaceLit = DefaultPalaceLit;

        internal static float Scale(float clipVolume)
        {
            var mix = Current;
            return clipVolume * EffectsVolume * (mix != null ? mix.masterSfx : 1f);
        }
    }
}
