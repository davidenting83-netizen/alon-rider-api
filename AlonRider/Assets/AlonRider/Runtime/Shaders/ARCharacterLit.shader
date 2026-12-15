Shader "AlonRider/CharacterLit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor]   _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 1.0
        [NoScaleOffset] _OcclusionMap ("Occlusion Map (G)", 2D) = "white" {}
        _FakeAOStrength ("Fake AO Strength", Range(0, 1)) = 0.55
        _Metallic ("Metallic", Range(0, 1)) = 0.0
        _Smoothness ("Dry Smoothness", Range(0, 1)) = 0.35

        [Header(Wetness)]
        _Wetness ("Wetness", Range(0, 1)) = 0.35
        _WetDarken ("Wet Albedo Multiplier", Range(0.3, 1.0)) = 0.68
        _WetSmoothness ("Wet Smoothness", Range(0, 1)) = 0.88
        _WetFresnelBoost ("Wet Fresnel Boost", Range(0, 1)) = 0.32

        [Header(Subsurface Wrap)]
        _SubsurfaceTint ("Wrap Tint", Color) = (0.95, 0.55, 0.35, 1)
        _SubsurfaceStrength ("Wrap Strength", Range(0, 0.5)) = 0.14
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

            TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);      SAMPLER(sampler_BumpMap);
            TEXTURE2D(_OcclusionMap); SAMPLER(sampler_OcclusionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _BumpScale;
                half   _FakeAOStrength;
                half   _Metallic;
                half   _Smoothness;
                half   _Wetness;
                half   _WetDarken;
                half   _WetSmoothness;
                half   _WetFresnelBoost;
                half4  _SubsurfaceTint;
                half   _SubsurfaceStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half4  tangentWS  : TEXCOORD3;
                half3  vertexSH   : TEXCOORD4;
                half   vertexAO   : TEXCOORD5;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.normalWS = normInputs.normalWS;
                OUT.tangentWS = half4(normInputs.tangentWS, IN.tangentOS.w);
                OUT.vertexSH = SampleSH(normInputs.normalWS);
                OUT.vertexAO = IN.color.r > 0.001h ? IN.color.r : 1.0h;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = tex.rgb * _BaseColor.rgb;

                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                half3 bitangent = cross(IN.normalWS, IN.tangentWS.xyz) * IN.tangentWS.w;
                half3 normalWS = normalize(IN.tangentWS.xyz * nTS.x + bitangent * nTS.y + IN.normalWS * nTS.z);

                half texAO = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, IN.uv).g;
                half ao = lerp(1.0h, min(texAO, IN.vertexAO), _FakeAOStrength);

                half wet = saturate(_Wetness);
                albedo *= lerp(1.0h, _WetDarken, wet);
                half smoothness = lerp(_Smoothness, _WetSmoothness, wet);

                half3 viewDirWS = SafeNormalize(GetWorldSpaceViewDir(IN.positionWS));
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half NdotL = saturate(dot(normalWS, mainLight.direction));
                half wrapNdotL = saturate((dot(normalWS, mainLight.direction) + 0.35h) / 1.35h);
                half shadow = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                // Diffuse + subtle subsurface wrap for tropical sun
                half3 diffuse = albedo * (1.0h - _Metallic * 0.85h) * (mainLight.color * (NdotL * shadow));
                half3 wrap = albedo * _SubsurfaceTint.rgb * _SubsurfaceStrength * wrapNdotL * shadow * mainLight.color;

                // GGX-style Blinn-Phong / microfacet approximation (fast mobile specular)
                half3 halfVec = SafeNormalize(half3(mainLight.direction) + viewDirWS);
                half NdotH = saturate(dot(normalWS, halfVec));
                half roughness = max(0.04h, 1.0h - smoothness);
                half specPower = exp2(10.0h * smoothness + 1.0h);
                half specNorm = (specPower + 2.0h) * 0.125h;
                half3 F0 = lerp(half3(0.04h, 0.04h, 0.04h), albedo, _Metallic);
                half NdotV = saturate(dot(normalWS, viewDirWS));
                half fresnel = pow(1.0h - NdotV, 5.0h);
                half3 specCol = lerp(F0, half3(1.0h, 1.0h, 1.0h), fresnel * 0.65h);
                half3 specular = specCol * (pow(NdotH, specPower) * specNorm * NdotL * shadow) * mainLight.color;

                // Ambient + wet water sheen
                half3 ambient = IN.vertexSH * albedo * ao;
                half3 wetSheen = mainLight.color * (fresnel * wet * _WetFresnelBoost * (0.25h + 0.75h * saturate(normalWS.y)));

                half3 col = diffuse + wrap + specular + ambient + wetSheen * (1.0h - roughness * 0.5h);
                return half4(col, 1.0h);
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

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
