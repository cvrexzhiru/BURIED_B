Shader "BURIED/Lighter Flame"
{
    // 라이터 불꽃: 판 한 장을 늘 눈 쪽으로 돌려(세로축 기준) 그리고, 모양은 화면 계산으로 만듭니다.
    // step11: 아래쪽 파란 심지, 불규칙한 날름거림, 움직이면 기울어짐(_Lean), 높이 흔들림(_HeightMul),
    //         남은 산소가 적을 때 불안정(_Unsteady). 세 값은 LighterFlameFx가 매 프레임 넣습니다.
    Properties
    {
        [HDR] _CoreColor ("Core Color", Color) = (2.6, 1.45, 0.26, 1)
        [HDR] _EdgeColor ("Edge Color", Color) = (1.35, 0.27, 0.028, 1)
        [HDR] _BaseColor ("Base Color (blue)", Color) = (0.16, 0.34, 1.25, 1)
        _BaseAmount ("Blue Base Amount", Range(0, 1)) = 0.75
        _EdgeSoftness ("Edge Softness", Range(0.01, 0.35)) = 0.14
        _SwayAmount ("Tip Sway", Range(0, 0.2)) = 0.07
        _SwaySpeed ("Sway Speed", Range(0, 12)) = 4
        _Lean ("Lean (world offset at tip, m)", Vector) = (0, 0, 0, 0)
        _HeightMul ("Height Multiplier", Range(0.2, 1.6)) = 1
        _Unsteady ("Unsteady", Range(0, 1)) = 0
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
                half4 _BaseColor;
                float _BaseAmount;
                float _EdgeSoftness;
                float _SwayAmount;
                float _SwaySpeed;
                float4 _Lean;
                float _HeightMul;
                float _Unsteady;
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
                float flameHeight = length(objectUpWS) * max(_HeightMul, 0.05);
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

                // 위로 갈수록 움직임 반대쪽으로 휩니다(끝에서 _Lean만큼).
                float t01 = saturate(input.positionOS.y + 0.5);
                float3 positionWS = baseWS + rightWS * input.positionOS.x
                    + worldUp * (flameHeight * t01)
                    + _Lean.xyz * (t01 * t01);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float height = saturate(input.uv.y);
                float tipWeight = height * height;
                float time = _Time.y * _SwaySpeed;
                float unsteady = saturate(_Unsteady);

                // 여러 빠르기의 흔들림을 겹쳐 규칙적으로 보이지 않게 합니다. 불안정하면 더 크게.
                float swayWave = sin(time) + 0.35 * sin(time * 1.73 + 0.6) + 0.22 * sin(time * 3.11 + 1.3);
                float sway = swayWave * _SwayAmount * tipWeight * (1.0 + 1.8 * unsteady);

                float taper = pow(saturate(1.0 - height), 0.72);
                float baseProfile = smoothstep(0.0, 0.24, height);
                float width = (0.11 + 0.31 * baseProfile) * taper;
                width *= 1.0 + (0.05 + 0.08 * unsteady) * sin(time * 2.3 + height * 7.0);

                float edgeDistance = width - abs(input.uv.x - 0.5 - sway);
                float feather = max(fwidth(edgeDistance), _EdgeSoftness * width);
                float alpha = smoothstep(0.0, feather, edgeDistance);

                // 끝이 날름거리며 들쭉날쭉 잘립니다.
                float tipCut = 0.9 - (0.06 + 0.12 * unsteady) * (0.5 + 0.5 * sin(time * 1.9 + 0.4 * sin(time * 5.3)));
                alpha *= smoothstep(0.0, 0.055, height) * (1.0 - smoothstep(tipCut - 0.12, tipCut, height));

                float core = smoothstep(0.0, max(width * 0.8, 0.001), edgeDistance);
                core *= 1.0 - smoothstep(0.47, 0.85, height);
                half3 color = lerp(_EdgeColor.rgb, _CoreColor.rgb, core);

                // 아래쪽 파란 심지(가장자리부터, 위로 갈수록 사라짐). 파란 부분은 조금 더 투명합니다.
                float blue = (1.0 - smoothstep(0.03, 0.2, height)) * _BaseAmount;
                blue *= 0.55 + 0.45 * (1.0 - core);
                color = lerp(color, _BaseColor.rgb, blue);
                alpha *= 1.0 - 0.3 * blue;

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
