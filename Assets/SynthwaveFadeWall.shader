Shader "Synthwave/FadeWall"
{
    // Transparent unlit shader for tunnel walls and note pipes.
    // Anything close to the line between the camera and the jet fades to _MinAlpha,
    // so the walls never hide the jet. Far away it goes back to _MaxAlpha.
    // _SW_Cam and _SW_Jet are global vectors set every frame by TrackSpawner.
    Properties
    {
        [HDR] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _MinAlpha ("Alpha close to the jet", Range(0, 1)) = 0.15
        _MaxAlpha ("Alpha far from the jet", Range(0, 1)) = 1
        _FadeInner ("Radius where it is fully faded", Float) = 2
        _FadeOuter ("Radius where it is back to normal", Float) = 6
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
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _MinAlpha;
                float _MaxAlpha;
                float _FadeInner;
                float _FadeOuter;
            CBUFFER_END

            float4 _SW_Cam;
            float4 _SW_Jet;

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings vert (Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                return OUT;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                // distance from this pixel to the segment camera -> jet
                float3 a = _SW_Cam.xyz;
                float3 b = _SW_Jet.xyz;
                float3 ab = b - a;
                float t = saturate(dot(IN.positionWS - a, ab) / max(dot(ab, ab), 0.0001));
                float d = distance(IN.positionWS, a + ab * t);

                float k = smoothstep(_FadeInner, max(_FadeOuter, _FadeInner + 0.01), d);
                return half4(_BaseColor.rgb, lerp(_MinAlpha, _MaxAlpha, k));
            }
            ENDHLSL
        }
    }

    FallBack Off
}
