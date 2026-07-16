Shader "OBLITERATUS AI/Nature Wind Lit"
{
    Properties
    {
        _BaseMap("Base Map", 2D) = "white" {}
        _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.35
        _WindHeight("Wind Height", Float) = 1
        _SwayStrength("Sway Strength", Range(0, 1)) = 0.18
        _FlutterStrength("Flutter Strength", Range(0, 0.3)) = 0.055
        _FadeStart("Distance Fade Start", Float) = 1000
        _FadeEnd("Distance Fade End", Float) = 1200
        [HideInInspector] _AlphaClip("Alpha Clip", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "AlphaTest"
        }

        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex NatureVertex
            #pragma fragment NatureFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _Cutoff;
                float _WindHeight;
                float _SwayStrength;
                float _FlutterStrength;
                float _FadeStart;
                float _FadeEnd;
                float _AlphaClip;
            CBUFFER_END

            float4 _ObliteratusTreeWind;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                float4 shadowCoord : TEXCOORD4;
                half colorVariation : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 value)
            {
                value = frac(value * float2(123.34, 456.21));
                value += dot(value, value + 45.32);
                return frac(value.x * value.y);
            }

            float DitherThreshold(float2 pixelPosition)
            {
                return frac(52.9829189 * frac(
                    dot(pixelPosition, float2(0.06711056, 0.00583715))));
            }

            Varyings NatureVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 rootWS = TransformObjectToWorld(float3(0, 0, 0));
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float height = saturate(
                    (positionWS.y - rootWS.y) / max(0.1, _WindHeight));
                float bendWeight = height * height;
                float2 windDirection = normalize(
                    _ObliteratusTreeWind.xy + float2(0.0001, 0));
                float phase = dot(rootWS.xz, float2(0.071, 0.113));
                float sway = sin(_Time.y * 1.15 + phase)
                    + sin(_Time.y * 0.43 + phase * 0.61) * 0.45;
                float flutter = sin(
                    _Time.y * (4.2 + _ObliteratusTreeWind.w * 2.5)
                    + phase * 2.3
                    + dot(input.positionOS.xz, float2(1.7, 2.1)));
                float2 crossWind = float2(-windDirection.y, windDirection.x);

                positionWS.xz += windDirection
                    * sway
                    * _ObliteratusTreeWind.z
                    * _SwayStrength
                    * bendWeight;
                positionWS.xz += crossWind
                    * flutter
                    * (0.45 + _ObliteratusTreeWind.w)
                    * _FlutterStrength
                    * height;

                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                output.shadowCoord = TransformWorldToShadowCoord(positionWS);
                output.colorVariation = lerp(0.96, 1.06, Hash21(rootWS.xz));
                return output;
            }

            half4 NatureFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 sampled = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv)
                    * _BaseColor;
                clip(sampled.a - _Cutoff);

                float fadeRange = max(0.01, _FadeEnd - _FadeStart);
                float distanceFade = saturate(
                    (_FadeEnd - distance(_WorldSpaceCameraPos, input.positionWS)) / fadeRange);
                clip(distanceFade - DitherThreshold(input.positionCS.xy));

                half3 normalWS = normalize(input.normalWS);
                Light mainLight = GetMainLight(input.shadowCoord);
                // Foliage cards render double-sided. Using the absolute light
                // response keeps their reverse faces colorful instead of
                // turning half of every crown nearly black.
                half wrappedDiffuse = saturate(
                    abs(dot(normalWS, mainLight.direction)) * 0.55h + 0.38h);
                half3 indirect = max(
                    SampleSH(normalWS), half3(0.18h, 0.21h, 0.16h));
                half3 direct = mainLight.color
                    * wrappedDiffuse
                    * mainLight.distanceAttenuation
                    * mainLight.shadowAttenuation;
                half3 color = sampled.rgb
                    * input.colorVariation
                    * (indirect + direct);
                half luminance = dot(color, half3(0.2126h, 0.7152h, 0.0722h));
                color = lerp(luminance.xxx, color, 1.06h);
                color = MixFog(color, input.fogFactor);
                return half4(color, sampled.a);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
