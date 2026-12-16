Shader "AlonRider/Ocean"
{
    Properties
    {
        _BodyDeep ("Body deep colour", Vector) = (0.008,0.115,0.165,1)
        _BodyShallow ("Body shallow colour", Vector) = (0.015,0.23,0.28,1)
        _ThinTint ("Thin-crest tint", Vector) = (0.03,0.55,0.47,1)
        _ThinGlow ("Thin-crest sun glow", Vector) = (0.08,0.34,0.2,1)
        _FoamShade ("Foam shadow colour", Vector) = (0.56,0.72,0.76,1)
        _FoamLit ("Foam lit colour", Vector) = (0.98,0.99,0.98,1)
        _GlitterColor ("Sun glitter colour", Vector) = (1,0.9,0.68,1)
        _Fresnel ("Fresnel: F0, power", Vector) = (0.025,5,0,0)
        _Glitter ("Glitter: pow1, gain1, pow2, gain2", Vector) = (420,4.5,60,0.12)
        _ThinShape ("Thin: heightLo, heightHi, centerD, widthD", Vector) = (0.5,3.4,0.8,3.4)
        _ThinMix ("Thin: mixAmount, glowPower", Vector) = (0.85,3,0,0)
        _Ripple ("Ripple: scale1, scale2, distFade", Vector) = (1.35,3.6,0.045,0)
        _RippleScroll ("Ripple scroll: s1x, s1y, s2x, s2y", Vector) = (0.55,0.9,-1.1,0.4)
        _RippleGain ("Ripple gain1, gain2, backfaceBias", Vector) = (0.1875,0.14,0.02,0)
        _FoamA ("Foam A: whiteCenter, whiteWidth, trailGain, trailDecay", Vector) = (1.8,3.3,0.62,14)
        _FoamB ("Foam B: trailEdge0, trailEdge1, lipCenter, lipWidth", Vector) = (3,-1,0.55,0.55)
        _FoamC ("Foam C: lipRelCenter, lipRelWidth, lipGain, featherGain", Vector) = (3,9,1.15,0.34)
        _FoamD ("Foam D: featherCenter, featherWidth, streakCenter, streakWidth", Vector) = (0.9,0.45,3,2.2)
        _FoamE ("Foam E: streakGain, swellFoamGain, laceScale1, laceScale2", Vector) = (0.22,0.35,1.7,4.3)
        _FoamF ("Foam F: laceSpeed1, laceSpeed2x, laceSpeed2y, streakScaleX", Vector) = (0.8,0.5,0.2,1.5)
        _FoamG ("Foam G: streakScaleD, streakSpeed, rangeBack, rangeFront", Vector) = (0.32,0.6,60,25)
        _FoamH ("Foam H: shadeMixSun, shadeMixLace", Vector) = (0.55,0.7,0,0)
        _FoamI ("Foam I: streakNoiseLo, Hi, streakMaskLo, Hi", Vector) = (0.55,0.85,0.45,0.75)
        _FoamJ ("Foam J: swellLo0, swellHi0, swellLo1, swellHi1", Vector) = (0.34,0.56,0.6,1.1)
        _FoamK ("Foam K: swellMaskLo, Hi, whiteSolidLo, Hi", Vector) = (0.66,0.8,0.75,1)
        _FoamL ("Foam L: threshHi, threshAmt, laceW1, laceW2", Vector) = (1.3,0.7,0.65,0.5)
        _FoamDetail ("Foam Detail: scrollU, scrollV, detailGain, shoreSoftness", Vector) = (0.35,-0.55,0.24,0.45)
        _LipPolish ("Lip Polish: underShade, curlRim, rimPow, translucency", Vector) = (0.28,0.34,4.5,0.30)
        _CausticsParams ("Caustics: scale, speed, strength, distFade", Vector) = (0.42,0.72,0.16,0.03)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "OceanForward"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local_fragment _ AR_LITE_DETAIL
            #pragma multi_compile_local_fragment _ AR_CAUSTICS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AROceanShading.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 worldPos   : TEXCOORD0;   // displaced world position
                float2 q          : TEXCOORD1;   // parameter-space (u,v) = undisplaced grid xz
                float3 normalWS   : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 gridWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 n;
                float3 p = AR_DisplaceWithNormal(gridWS.xz, n);
                OUT.positionCS = TransformWorldToHClip(p);
                OUT.worldPos = p;
                OUT.q = gridWS.xz;
                OUT.normalWS = n;
                return OUT;
            }

            float4 frag(Varyings IN) : SV_Target
            {
                float3 col = AR_ShadeOcean(IN.worldPos, IN.q, IN.normalWS);
                return float4(AR_ToWorking(col), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
