// The sky as printed paper: one flat colour with dots of a darker one that swell towards the top, and a pale disc.
Shader "Comic/Sky"
{
    Properties
    {
        _Low ("Low", Color) = (.788, .337, .227, 1)
        _High ("High", Color) = (.478, .133, .11, 1)
        _DiscColor ("Disc", Color) = (.925, .851, .682, 1)
        _Corona ("Glow around a sun that has burnt out, a = how much", Color) = (.82, .2, .16, 0)
        _Disc ("Disc: x, y, radius, bite of the moon", Vector) = (.5, .5, .24, 0)
        _Shape ("Horizon, top, dots per height, aspect", Vector) = (.2, 1.0, 118, 2.2)
        _Cam ("Camera x, y, half height, time", Vector) = (0, 0, 300, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ComicInk.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Low, _High, _DiscColor, _Corona;
                float4 _Disc, _Shape, _Cam;
            CBUFFER_END
            struct A { float3 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; o.p = TransformObjectToHClip(i.p); o.uv = i.uv; return o; }

            half4 frag(V i) : SV_Target
            {
                float2 q = float2(i.uv.x * _Shape.w, i.uv.y);      // in screen heights
                float t = saturate((i.uv.y - _Shape.x) / (_Shape.y - _Shape.x));
                float dotd = ComicDot(q * _Shape.z);
                float sharp = _ScreenParams.y / _Shape.z;
                float r = sqrt(t) * 1.12;                           // dots grow until they touch
                float k = saturate((r - dotd) * sharp * .72 + .5);
                float even = saturate(r * r * .9);
                k = lerp(even, k, saturate((sharp - 2.2) * .8));
                half3 c = lerp(_Low.rgb, _High.rgb, k);
                float2 m = q - float2(_Disc.x * _Shape.w, _Disc.y);
                float px = _ScreenParams.y;
                float far = length(m);
                // Around a dead sun a glow of dots that shrink outwards.
                float glow = saturate(1 - (far - _Disc.z) / (_Disc.z * 1.25)) * _Corona.a;
                float spot = lerp(glow * glow * .8, saturate((glow * 1.12 - dotd) * sharp * .72 + .5), saturate((sharp - 2.2) * .8));
                c = lerp(c, _Corona.rgb, spot * step(.004, glow));
                float disc = saturate((_Disc.z - far) * px + .5);
                float bite = saturate((length(m - float2(.38, .16) * _Disc.z) - _Disc.z * .86) * px + .5);
                disc *= lerp(1, bite, _Disc.w);
                c = lerp(c, _DiscColor.rgb, disc * _DiscColor.a);
                float rim = saturate((_Disc.z * .035 * _Corona.a - abs(far - _Disc.z * 1.01)) * px + .5) * step(.02, _Corona.a);
                c = lerp(c, half3(.984, .878, .541), rim);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
