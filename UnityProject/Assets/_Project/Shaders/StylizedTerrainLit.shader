Shader "OBLITERATUS AI/Stylized Terrain Lit"
{
    Properties
    {
        _BaseMap("Biome Color Map", 2D) = "white" {}
        _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _DetailMap("Ground Detail", 2D) = "gray" {}
        _DetailTiling("Detail Tiling", Float) = 128
        _DetailStrength("Detail Strength", Range(0, 0.35)) = 0.16
        _NormalStrength("Ground Normal Strength", Range(0, 1)) = 0.3
        _Smoothness("Smoothness", Range(0, 1)) = 0.08
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex TerrainVertex
            #pragma fragment TerrainFragment
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_DetailMap);
            SAMPLER(sampler_DetailMap);
            float4 _DetailMap_TexelSize;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _DetailMap_ST;
                half4 _BaseColor;
                float _DetailTiling;
                float _DetailStrength;
                float _NormalStrength;
                float _Smoothness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                float4 shadowCoord : TEXCOORD4;
            };

            Varyings TerrainVertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                output.shadowCoord = TransformWorldToShadowCoord(output.positionWS);
                return output;
            }

            half4 TerrainFragment(Varyings input) : SV_Target
            {
                half3 baseColor = SAMPLE_TEXTURE2D(
                    _BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                float2 detailUv = input.uv * _DetailTiling;
                half fine = SAMPLE_TEXTURE2D(
                    _DetailMap, sampler_DetailMap, detailUv).r * 2.0h - 1.0h;
                half broad = SAMPLE_TEXTURE2D(
                    _DetailMap,
                    sampler_DetailMap,
                    detailUv * 0.237h + float2(0.31h, 0.67h)).g * 2.0h - 1.0h;
                baseColor *= 1.0h + (fine * 0.62h + broad * 0.38h) * _DetailStrength;

                float2 detailTexel = _DetailMap_TexelSize.xy;
                half heightLeft = SAMPLE_TEXTURE2D(
                    _DetailMap, sampler_DetailMap, detailUv - float2(detailTexel.x, 0)).r;
                half heightRight = SAMPLE_TEXTURE2D(
                    _DetailMap, sampler_DetailMap, detailUv + float2(detailTexel.x, 0)).r;
                half heightDown = SAMPLE_TEXTURE2D(
                    _DetailMap, sampler_DetailMap, detailUv - float2(0, detailTexel.y)).r;
                half heightUp = SAMPLE_TEXTURE2D(
                    _DetailMap, sampler_DetailMap, detailUv + float2(0, detailTexel.y)).r;
                half3 detailNormal = normalize(half3(
                    (heightLeft - heightRight) * _NormalStrength,
                    1.0h,
                    (heightDown - heightUp) * _NormalStrength));
                half3 normalWS = normalize(input.normalWS + half3(
                    detailNormal.x, detailNormal.y - 1.0h, detailNormal.z));
                Light mainLight = GetMainLight(input.shadowCoord);
                half wrappedDiffuse = saturate(
                    dot(normalWS, mainLight.direction) * 0.64h + 0.36h);
                half3 indirect = max(
                    SampleSH(normalWS), half3(0.16h, 0.19h, 0.14h));
                half3 direct = mainLight.color
                    * wrappedDiffuse
                    * mainLight.distanceAttenuation
                    * mainLight.shadowAttenuation;

                half3 viewDirection = SafeNormalize(
                    _WorldSpaceCameraPos - input.positionWS);
                half3 halfDirection = SafeNormalize(
                    mainLight.direction + viewDirection);
                half specular = pow(
                    saturate(dot(normalWS, halfDirection)),
                    lerp(8.0h, 64.0h, _Smoothness))
                    * _Smoothness
                    * mainLight.shadowAttenuation;
                half3 color = baseColor * (indirect + direct)
                    + mainLight.color * specular * 0.12h;
                half luminance = dot(color, half3(0.2126h, 0.7152h, 0.0722h));
                color = lerp(luminance.xxx, color, 1.04h);
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
