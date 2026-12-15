Shader "AlonRider/SurfboardLit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor]   _BaseColor ("Color", Color) = (0.96, 0.94, 0.89, 1)
        _FakeAOStrength ("Fake AO Strength", Range(0, 1)) = 0.45
        _Smoothness ("Gloss Smoothness", Range(0, 1)) = 0.86
        _WaxRoughness ("Wax Area Roughness", Range(0, 1)) = 0.72
        _WaxAreaColor ("Wax Tint", Color) = (0.98, 0.97, 0.94, 1)
        _Wetness ("Wetness", Range(0, 1)) = 0.45
        _WetDarken ("Wet Albedo Multiplier", Range(0.5, 1.0)) = 0.86
        _WetSmoothness ("Wet Smoothness", Range(0, 1)) = 0.95
        _ClearcoatIntensity ("Clearcoat Specular", Range(0, 1.5)) = 0.9
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _FakeAOStrength;
                half   _Smoothness;
                half   _WaxRoughness;
                half4  _WaxAreaColor;
                half   _Wetness;
                half   _WetDarken;
                half   _WetSmoothness;
                half   _ClearcoatIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR; // r = wax mask, g = cavity AO
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half3  vertexSH   : TEXCOORD3;
                half2  masks      : TEXCOORD4;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.vertexSH = SampleSH(OUT.normalWS);
                OUT.masks = half2(IN.color.r, IN.color.g > 0.001h ? IN.color.g : 1.0h);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half3 normalWS = normalize(IN.normalWS);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half waxMask = saturate(IN.masks.x);
                half ao = lerp(1.0h, IN.masks.y, _FakeAOStrength);

                half3 albedo = lerp(tex.rgb * _BaseColor.rgb, _WaxAreaColor.rgb, waxMask * 0.55h);
                half wet = saturate(_Wetness);
                albedo *= lerp(1.0h, _WetDarken, wet);

                half drySmooth = lerp(_Smoothness, 1.0h - _WaxRoughness, waxMask);
                half smoothness = lerp(drySmooth, _WetSmoothness, wet * (1.0h - waxMask * 0.45h));

                half3 viewDirWS = SafeNormalize(GetWorldSpaceViewDir(IN.positionWS));
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half NdotL = saturate(dot(normalWS, mainLight.direction));
                half shadow = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                half3 halfVec = SafeNormalize(half3(mainLight.direction) + viewDirWS);
                half NdotH = saturate(dot(normalWS, halfVec));
                half NdotV = saturate(dot(normalWS, viewDirWS));
                half fresnel = 0.04h + 0.96h * pow(1.0h - NdotV, 5.0h);

                half specPower = exp2(10.0h * smoothness + 1.0h);
                half specNorm = (specPower + 2.0h) * 0.125h;
                half3 spec = mainLight.color * (pow(NdotH, specPower) * specNorm * NdotL * shadow * fresnel * _ClearcoatIntensity);

                half3 diffuse = albedo * mainLight.color * (NdotL * shadow);
                half3 ambient = IN.vertexSH * albedo * ao;
                return half4(diffuse + spec + ambient, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings   { float4 positionCS : SV_POSITION; };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    OUT.positionCS.z = min(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    OUT.positionCS.z = max(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings   { float4 positionCS : SV_POSITION; };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 DepthFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Lit"
}
