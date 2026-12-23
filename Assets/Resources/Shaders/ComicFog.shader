// Mist in the manner of a print: flat pale banks that lie low, with a fringe of dots where they thin out.
Shader "Comic/Fog"
{
    Properties
    {
        _Color ("Colour", Color) = (.80, .74, .64, 1)
        _Cam ("Camera x, y, half height, drift", Vector) = (0, 0, 300, 0)
        _Shape ("Strength, dots per height, aspect, speed", Vector) = (0, 118, 2.2, 1)
        _Bank ("Foot, height, thickness, seed", Vector) = (300, 900, .5, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ComicInk.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Cam, _Shape, _Bank;
            CBUFFER_END
            struct A { float3 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; o.p = TransformObjectToHClip(i.p); o.uv = i.uv; return o; }

            float Hash(float2 p) { p = frac(p * float2(.1031, .1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float Noise(float2 p)
            {
                float2 c = floor(p), f = p - c; f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(c), Hash(c + float2(1, 0)), f.x), lerp(Hash(c + float2(0, 1)), Hash(c + float2(1, 1)), f.x), f.y);
            }

            half4 frag(V i) : SV_Target
            {
                float2 w = _Cam.xy + (i.uv * 2 - 1) * float2(_Shape.z, 1) * _Cam.z;
                float2 q = float2(w.x + _Cam.w * _Shape.w, w.y) / float2(390, 96) + _Bank.w;
                float n = Noise(q) * .64 + Noise(q * float2(2.3, 2.1) + float2(_Cam.w * .004, 7.7)) * .36;
                float up = saturate((w.y - _Bank.x) / _Bank.y);
                float v = (n - lerp(.72 - _Bank.z, 1.02 - _Bank.z * .45, up)) * 4.2;
                float sharp = _ScreenParams.y / _Shape.y;
                float dotd = ComicDot(float2(i.uv.x * _Shape.z, i.uv.y) * _Shape.y);
                float k = saturate((saturate(v) * 1.08 - dotd) * sharp * .72 + .5);
                k = lerp(saturate(v), k, saturate((sharp - 2.2) * .8));
                k = v > 1 ? 1 : v <= 0 ? 0 : k;
                return half4(_Color.rgb, k * _Color.a * _Shape.x);
            }
            ENDHLSL
        }
    }
}
