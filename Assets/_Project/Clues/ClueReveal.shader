// 관 안 단서 그림(긁은 자국)용 셰이더입니다. ShapeCodeClues가 그림 텍스처와 라이터 불꽃 위치를 넘겨 줍니다.
// - R 채널(도형): 어둠 속에서도 희미하게 빛나고, 불빛이 가까울수록 또렷해집니다.
// - G 채널(숫자): 켜진 라이터 불꽃에서 _RevealRadius(m) 안에 있는 부분만 드러납니다.
// _BuriedRevealLight(전역): xyz = 불꽃 위치(월드), w = 불꽃 밝기(0이면 꺼짐).
Shader "BURIED/ClueReveal"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("단서 그림 (R 도형, G 숫자)", 2D) = "black" {}
        _ScratchColor ("불빛에 비친 긁힌 자국 색", Color) = (0.86, 0.78, 0.62, 1)
        _GlowColor ("어둠 속 도형 색", Color) = (0.55, 0.75, 0.6, 1)
        _Glow ("어둠 속 도형 밝기", Range(0, 1)) = 0.12
        _LightRange ("불빛이 닿는 거리(m)", Range(0.05, 2)) = 0.55
        _RevealRadius ("숫자가 드러나는 거리(m)", Range(0.05, 1)) = 0.28
        _NumberColor ("숫자 색", Color) = (1, 0.72, 0.42, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ClueReveal"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _ScratchColor;
                half4 _GlowColor;
                half _Glow;
                float _LightRange;
                float _RevealRadius;
                half4 _NumberColor;
            CBUFFER_END

            float4 _BuriedRevealLight;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half2 mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rg;

                float lit = saturate(_BuriedRevealLight.w);
                float d = distance(input.positionWS, _BuriedRevealLight.xyz);
                float light = lit * saturate(1.0 - d / max(_LightRange, 0.001));
                light *= light;

                half shapeAlpha = mask.r * saturate(_Glow * 2.0 + light);
                half3 shapeColor = lerp(_GlowColor.rgb, _ScratchColor.rgb, saturate(light * 3.0));

                half numberAlpha = mask.g * lit * (1.0 - smoothstep(_RevealRadius * 0.6, _RevealRadius, d));

                half alpha = saturate(max(shapeAlpha, numberAlpha));
                half3 color = (shapeColor * shapeAlpha + _NumberColor.rgb * numberAlpha) / max(shapeAlpha + numberAlpha, 0.0001);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
