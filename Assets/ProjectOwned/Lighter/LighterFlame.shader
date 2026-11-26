Shader "BURIED/Lighter Flame"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color", Color) = (2.6, 1.45, 0.26, 1)
        [HDR] _EdgeColor ("Edge Color", Color) = (1.35, 0.27, 0.028, 1)
        _EdgeSoftness ("Edge Softness", Range(0.01, 0.35)) = 0.14
        _SwayAmount ("Tip Sway", Range(0, 0.2)) = 0.07
        _SwaySpeed ("Sway Speed", Range(0, 12)) = 4
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Name "Flame"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _EdgeColor;
                float _EdgeSoftness;
                float _SwayAmount;
                float _SwaySpeed;
            CBUFFER_END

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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                // 표시 면의 아래쪽 중심은 라이터의 점화구를 따라갑니다.
                float3 baseWS = TransformObjectToWorld(float3(0, -0.5, 0));
                float3 objectUpWS = TransformObjectToWorldDir(float3(0, 1, 0), false);
                float3 objectRightWS = TransformObjectToWorldDir(float3(1, 0, 0), false);
                float3 worldUp = float3(0, 1, 0);
                float flameHeight = length(objectUpWS);
                float flameWidth = length(objectRightWS);
                float3 cameraWS = GetCameraPositionWS();
                #if defined(USING_STEREO_MATRICES)
                    // 두 눈이 같은 불꽃 면을 보도록 중앙 시점을 사용합니다.
                    cameraWS = (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]) * 0.5;
                #endif

                // 라이터를 기울여도 불꽃은 관의 위쪽으로 타오릅니다.
                float3 rightWS = cross(worldUp, cameraWS - baseWS);
                float rightLengthSquared = dot(rightWS, rightWS);
                if (rightLengthSquared > 1e-10)
                    rightWS *= flameWidth * rsqrt(rightLengthSquared);
                else
                    rightWS = float3(flameWidth, 0, 0);

                float3 positionWS = baseWS + rightWS * input.positionOS.x
                    + worldUp * (flameHeight * (input.positionOS.y + 0.5));
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float height = saturate(input.uv.y);
                float tipWeight = height * height;
                float time = _Time.y * _SwaySpeed;
                float sway = (sin(time) + 0.35 * sin(time * 1.73)) * _SwayAmount * tipWeight;
                float taper = pow(saturate(1.0 - height), 0.72);
                float baseProfile = smoothstep(0.0, 0.24, height);
                float width = (0.11 + 0.31 * baseProfile) * taper;
                float edgeDistance = width - abs(input.uv.x - 0.5 - sway);
                float feather = max(fwidth(edgeDistance), _EdgeSoftness * width);
                float alpha = smoothstep(0.0, feather, edgeDistance);
                alpha *= smoothstep(0.0, 0.055, height) * (1.0 - smoothstep(0.88, 1.0, height));

                float core = smoothstep(0.0, max(width * 0.8, 0.001), edgeDistance);
                core *= 1.0 - smoothstep(0.47, 0.85, height);
                return half4(lerp(_EdgeColor.rgb, _CoreColor.rgb, core), alpha);
            }
            ENDHLSL
        }
    }
}
