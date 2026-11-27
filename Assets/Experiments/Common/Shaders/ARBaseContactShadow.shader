Shader "Custom/ARBaseContactShadow"
{
    Properties
    {
        _ShadowColor ("Shadow Color", Color) = (0.03, 0.05, 0.08, 1)
        _ShadowStrength ("Shadow Strength", Range(0, 1)) = 0.44
        _BoxHalfSize ("Box Half Size (UV)", Vector) = (0.34, 0.34, 0, 0)
        _CornerRadius ("Corner Radius (UV)", Range(0.0, 0.25)) = 0.04
        _Falloff ("Outer Falloff (UV)", Range(0.02, 0.25)) = 0.14
        _InnerStrength ("Inner Fill Strength", Range(0, 1)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent-12"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ARBaseContactShadow"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            Offset -1, -1

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"

            fixed4 _ShadowColor;
            fixed _ShadowStrength;
            float4 _BoxHalfSize;
            half _CornerRadius;
            half _Falloff;
            fixed _InnerStrength;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            // 2D rounded-box signed distance field (negative inside footprint, positive outside).
            float sdRoundBox(float2 p, float2 b, float r)
            {
                float2 q = abs(p) - b + r;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float2 halfSize = max(_BoxHalfSize.xy, float2(0.05, 0.05));
                float radius = min(_CornerRadius, min(halfSize.x, halfSize.y) * 0.9);
                float dist = sdRoundBox(p, halfSize, radius);

                // Smooth perimeter ambient occlusion hugging the base silhouette and fading softly outward.
                float outer = 1.0 - smoothstep(0.0, max(_Falloff, 0.01), dist);
                outer = outer * outer;

                // Slightly stronger darkening right along the contact rim, gentle fill underneath.
                float rim = 1.0 - smoothstep(0.0, max(_Falloff * 0.45, 0.01), abs(dist));
                float underMask = step(dist, 0.0) * _InnerStrength;
                float shape = saturate(max(outer * 0.72 + rim * 0.28, underMask));

                // Softly fade near quad edges so no rectangular boundary line can ever appear.
                float2 edge = smoothstep(0.5, 0.44, abs(p));
                float edgeFade = edge.x * edge.y;

                fixed alpha = saturate(shape * _ShadowStrength * edgeFade);
                return fixed4(_ShadowColor.rgb, alpha);
            }
            ENDCG
        }
    }

    Fallback Off
}
