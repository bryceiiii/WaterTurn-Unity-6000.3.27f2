Shader "WaterTurn/Fish Underwater Sprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _MaskTex ("Lighting Mask", 2D) = "white" {}
        _NormalMap ("Normal Map", 2D) = "bump" {}
        _Submerge ("Submerge", Range(0, 1)) = 1.0
        _WaterTint ("Water Tint", Color) = (0.20, 0.72, 0.86, 1.0)
        _TintStrength ("Tint Strength", Range(0, 1)) = 0.09
        _DepthTint ("Depth Tint", Color) = (0.04, 0.24, 0.38, 1.0)
        _DepthStrength ("Depth Strength", Range(0, 1)) = 0.11
        _CausticColor ("Caustic Color", Color) = (0.88, 0.99, 1.0, 1.0)
        _CausticStrength ("Caustic Strength", Range(0, 1)) = 0.22
        _RimColor ("Surface Rim Color", Color) = (0.86, 0.99, 1.0, 1.0)
        _RimStrength ("Surface Rim Strength", Range(0, 1)) = 0.22
        _RefractPixels ("Refract Pixels", Range(0, 2)) = 0.48
        _SubmergeAlpha ("Submerge Alpha", Range(0.5, 1)) = 1.0
        _FishTime ("Fish Time", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            float4 _MainTex_TexelSize;
            float _Submerge;
            half4 _WaterTint;
            float _TintStrength;
            half4 _DepthTint;
            float _DepthStrength;
            half4 _CausticColor;
            float _CausticStrength;
            half4 _RimColor;
            float _RimStrength;
            float _RefractPixels;
            float _SubmergeAlpha;
            float _FishTime;

            Varyings vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings output = CommonLitVertex(input);
                output.color = input.color * unity_SpriteColor;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float sub = saturate(_Submerge);
                float2 uv = input.uv;

                // Pixel-quantized horizontal refraction ripple so 48x48 pixel edges stay sharp.
                float wave = sin(uv.y * 16.0 - _FishTime * 2.3) * 0.65
                           + sin(uv.y * 28.0 + _FishTime * 1.45) * 0.35;
                float pxShift = round(wave * _RefractPixels * sub);
                float2 sampleUv = saturate(uv + float2(pxShift * _MainTex_TexelSize.x, 0.0));

                half4 main = input.color * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, sampleUv);
                const half4 mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, sampleUv);
                const half3 normalTS = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, sampleUv));

                // Protect dark pixel outlines from washing out into the water color.
                float luma = dot(main.rgb, half3(0.299, 0.587, 0.114));
                float bodyMask = smoothstep(0.14, 0.38, luma);

                // Subtle underwater tint + lower-belly depth shading only on lower 45%.
                float depth = smoothstep(0.45, 0.0, uv.y);
                main.rgb = lerp(main.rgb, _WaterTint.rgb, (half)(_TintStrength * bodyMask * sub));
                main.rgb = lerp(main.rgb, _DepthTint.rgb, (half)(depth * _DepthStrength * bodyMask * sub));

                // Gentle sunlit top-edge rim right under the water surface so the fish pops.
                half alphaAbove = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(sampleUv + float2(0.0, _MainTex_TexelSize.y))).a;
                float topRim = saturate(1.0 - alphaAbove) * smoothstep(0.35, 0.75, uv.y);
                main.rgb = lerp(main.rgb, _RimColor.rgb, (half)(topRim * _RimStrength * sub));

                // Pixel-snapped drifting caustic shimmer across the upper body.
                float2 qUv = floor(uv * 48.0) / 48.0;
                float c1 = sin((qUv.x * 1.15 + qUv.y * 0.85) * 18.0 - _FishTime * 1.85);
                float c2 = sin((qUv.x * 0.75 - qUv.y * 1.25) * 14.0 + _FishTime * 1.25);
                float caustic = step(0.62, (c1 + c2) * 0.5);
                float surfaceMask = smoothstep(0.28, 0.88, uv.y) * bodyMask;
                main.rgb = lerp(main.rgb, _CausticColor.rgb, (half)(caustic * surfaceMask * _CausticStrength * sub));

                main.a *= (half)lerp(1.0, _SubmergeAlpha, sub);

                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(main.rgb, main.a, mask, normalTS, surfaceData);
                InitializeInputData(sampleUv, input.lightingUV, inputData);

                #if defined(DEBUG_DISPLAY)
                SETUP_DEBUG_TEXTURE_DATA_2D_NO_TS(inputData, input.positionWS, input.positionCS, _MainTex);
                surfaceData.normalWS = input.normalWS;
                #endif

                return CombinedShapeLightShared(surfaceData, inputData);
            }
            ENDHLSL
        }
    }
}
