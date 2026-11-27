Shader "Custom/ARShadowCatcher"
{
    Properties
    {
        _ShadowColor ("Shadow Color", Color) = (0.04, 0.06, 0.10, 1)
        _ShadowStrength ("Realtime Shadow Strength", Range(0, 1)) = 0.52
        _ContactStrength ("Contact AO Strength", Range(0, 1)) = 0.06
        _ContactInner ("Contact Inner Radius", Range(0.05, 0.48)) = 0.06
        _ContactOuter ("Contact Outer Radius", Range(0.10, 0.50)) = 0.16
        _EdgeFadeStart ("Edge Fade Start", Range(0.20, 0.50)) = 0.34
        _EdgeFadeEnd ("Edge Fade End", Range(0.25, 0.50)) = 0.49
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent-10"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ARShadowCatcherForwardBase"
            Tags { "LightMode" = "ForwardBase" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            Offset -1, -1

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "AutoLight.cginc"

            fixed4 _ShadowColor;
            fixed _ShadowStrength;
            fixed _ContactStrength;
            half _ContactInner;
            half _ContactOuter;
            half _EdgeFadeStart;
            half _EdgeFadeEnd;
            half _ARShadowLightStrength;
            UNITY_DECLARE_SHADOWMAP(_ARShadowMap);

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 shadowCoord : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.shadowCoord = mul(unity_WorldToShadow[0], mul(unity_ObjectToWorld, v.vertex)).xyz;
                return o;
            }

            fixed directionalShadow(v2f i)
            {
                // Transparent surfaces lack camera depth, so sample the directional map at the quad.
                if (_ARShadowLightStrength <= 0.0 || any(i.shadowCoord < 0.0) || any(i.shadowCoord > 1.0))
                    return 1.0;
                fixed lit = UNITY_SAMPLE_SHADOW(_ARShadowMap, i.shadowCoord);
                return lerp(1.0, lit, _ARShadowLightStrength);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 centered = i.uv - 0.5;
                float radial = length(centered);
                float2 horizontalCast = -_WorldSpaceLightPos0.xz * (1.0 - _WorldSpaceLightPos0.w);
                float2 localCast = mul((float3x3)unity_WorldToObject,
                    float3(horizontalCast.x, 0.0, horizontalCast.y)).xy;
                // A Unity Quad maps local +X and +Y to increasing U and V.
                float2 contactOffset = localCast * rsqrt(max(dot(localCast, localCast), 0.0001))
                    * saturate(length(horizontalCast)) * 0.045;

                // Smooth radial edge fade so shadows never clip sharply at quad borders.
                half edgeFade = 1.0 - smoothstep(_EdgeFadeStart, _EdgeFadeEnd, radial);

                // 1) Real-time directional shadow received on the invisible AR ground plane.
                fixed atten = directionalShadow(i);
                fixed realtimeShadow = (1.0 - atten) * _ShadowStrength * edgeFade;

                // 2) Smooth analytical contact ambient occlusion under the apparatus footprint.
                half contactMask = 1.0 - smoothstep(_ContactInner, _ContactOuter, length(centered - contactOffset));
                fixed contactShadow = (contactMask * contactMask) * _ContactStrength * edgeFade;

                fixed alpha = saturate(max(realtimeShadow, contactShadow) + realtimeShadow * contactShadow * 0.25);
                return fixed4(_ShadowColor.rgb, alpha);
            }
            ENDCG
        }
    }

    Fallback Off
}
