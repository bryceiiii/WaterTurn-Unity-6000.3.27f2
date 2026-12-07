Shader "WaterTurn/Fish Underwater UI"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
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

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;

            float _Submerge;
            fixed4 _WaterTint;
            float _TintStrength;
            fixed4 _DepthTint;
            float _DepthStrength;
            fixed4 _CausticColor;
            float _CausticStrength;
            fixed4 _RimColor;
            float _RimStrength;
            float _RefractPixels;
            float _SubmergeAlpha;
            float _FishTime;

            struct Vertex
            {
                float4 position : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Fragment
            {
                float4 position : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 clipPosition : TEXCOORD1;
            };

            Fragment vert(Vertex input)
            {
                Fragment output;
                output.position = UnityObjectToClipPos(input.position);
                output.color = input.color * _Color;
                output.uv = input.uv;
                output.clipPosition = input.position.xy;
                return output;
            }

            fixed4 frag(Fragment input) : SV_Target
            {
                float sub = saturate(_Submerge);
                float2 uv = input.uv;

                // Pixel-quantized horizontal refraction ripple so 48x48 pixel edges stay sharp.
                float wave = sin(uv.y * 16.0 - _FishTime * 2.3) * 0.65
                           + sin(uv.y * 28.0 + _FishTime * 1.45) * 0.35;
                float pxShift = round(wave * _RefractPixels * sub);
                float2 sampleUv = saturate(uv + float2(pxShift * _MainTex_TexelSize.x, 0.0));

                fixed4 color = (tex2D(_MainTex, sampleUv) + _TextureSampleAdd) * input.color;

                // Protect dark pixel outlines from washing out into the water color.
                float luma = dot(color.rgb, float3(0.299, 0.587, 0.114));
                float bodyMask = smoothstep(0.14, 0.38, luma);

                // Subtle underwater tint + lower-belly depth shading only on lower 45%.
                float depth = smoothstep(0.45, 0.0, uv.y);
                color.rgb = lerp(color.rgb, _WaterTint.rgb, _TintStrength * bodyMask * sub);
                color.rgb = lerp(color.rgb, _DepthTint.rgb, depth * _DepthStrength * bodyMask * sub);

                // Gentle sunlit top-edge rim right under the water surface so the fish pops.
                float alphaAbove = tex2D(_MainTex, saturate(sampleUv + float2(0.0, _MainTex_TexelSize.y))).a;
                float topRim = saturate(1.0 - alphaAbove) * smoothstep(0.35, 0.75, uv.y);
                color.rgb = lerp(color.rgb, _RimColor.rgb, topRim * _RimStrength * sub);

                // Pixel-snapped drifting caustic shimmer across the upper body.
                float2 qUv = floor(uv * 48.0) / 48.0;
                float c1 = sin((qUv.x * 1.15 + qUv.y * 0.85) * 18.0 - _FishTime * 1.85);
                float c2 = sin((qUv.x * 0.75 - qUv.y * 1.25) * 14.0 + _FishTime * 1.25);
                float caustic = step(0.62, (c1 + c2) * 0.5);
                float surfaceMask = smoothstep(0.28, 0.88, uv.y) * bodyMask;
                color.rgb = lerp(color.rgb, _CausticColor.rgb, caustic * surfaceMask * _CausticStrength * sub);

                color.a *= lerp(1.0, _SubmergeAlpha, sub);

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(input.clipPosition, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
