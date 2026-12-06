Shader "WaterTurn/Seaweed Current"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _PlantColumns ("Plant Columns", Vector) = (0.06, 0.24, 0.68, 0.88)
        _Current ("Root Height, Amplitude, Speed, Phase", Vector) = (0.17, 2, 1.2, 0)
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
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _PlantColumns;
                float4 _Current;
            CBUFFER_END
            float4 _MainTex_TexelSize;

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);
                Varyings output = CommonUnlitVertex(input);
                output.color = input.color * unity_SpriteColor;
                return output;
            }

            float ColumnMask(float x, float left, float right)
            {
                return smoothstep(left, left + 0.02, x) * (1.0 - smoothstep(right - 0.02, right, x));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float columns = max(ColumnMask(uv.x, _PlantColumns.x, _PlantColumns.y),
                    ColumnMask(uv.x, _PlantColumns.z, _PlantColumns.w));
                float bend = smoothstep(_Current.x, _Current.x + 0.34, uv.y);
                float motion = sin(_Time.y * _Current.z + _Current.w + uv.x * 8.0 - uv.y * 3.0);
                uv.x += round(motion * bend * columns * _Current.y) * _MainTex_TexelSize.x;
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv) * input.color;
            }
            ENDHLSL
        }
    }
}
