// Building blocks: a sheet of the material cut to the outline of the block, lit from the upper left,
// with an uneven ink outline, cracks, chips, soot, acid and foam. All blocks of a material are one mesh.
Shader "Comic/Block"
{
    Properties
    {
        [MainTexture] _MainTex ("Sheet", 2D) = "white" {}
        _Marks ("Marks", 2D) = "black" {}
        _Sheet ("Sheet size", Vector) = (256, 256, 2.8284, 0)
        _Kind ("Rivets, nails, glass, straw", Vector) = (0, 0, 0, 0)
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
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_Marks); SAMPLER(sampler_Marks);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Marks_ST;
                float4 _Sheet;      // width and height of the sheet in units, dot pitch
                float4 _Kind;       // x rivets, y nails, z glass, w shaggy edge
            CBUFFER_END

            struct A
            {
                float3 p : POSITION;
                float4 uv : TEXCOORD0;      // place on the block (along, across), place on the marks
                float4 e : TEXCOORD1;       // distance inside from each side: long, short, long, short
                float4 k : TEXCOORD2;       // how much each side faces away from the light
                float4 m : TEXCOORD3;       // damage, charred, acid, soda
                float4 n : TEXCOORD4;       // eaten, brightness, depth in the building, a number of its own
            };
            struct V
            {
                float4 p : SV_POSITION;
                float4 uv : TEXCOORD0;
                float4 e : TEXCOORD1;
                half4 k : TEXCOORD2;
                half4 m : TEXCOORD3;
                half4 n : TEXCOORD4;
            };

            V vert(A i)
            {
                V o;
                o.p = TransformObjectToHClip(i.p);
                o.uv = i.uv; o.e = i.e; o.k = i.k; o.m = i.m; o.n = i.n;
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float px = 1 / max(1e-4, length(ddx(i.uv.xy)) + length(ddy(i.uv.xy))) * 1.41;   // screen pixels per unit
                float4 marks = SAMPLE_TEXTURE2D(_Marks, sampler_Marks, i.uv.zw / 256);
                float4 slow = SAMPLE_TEXTURE2D(_Marks, sampler_Marks, i.uv.zw / 611 + .37);
                float dmg = i.m.x, eaten = i.n.x;

                // Outline: never quite straight; bitten off where it has been hit or eaten.
                float d = min(min(i.e.x, i.e.y), min(i.e.z, i.e.w));
                d += (marks.g - .5) * (2.6 + 3.5 * _Kind.w);
                d -= saturate(dmg * 1.35 - .12) * 10 * saturate((marks.a - .56) * 4.5);
                d -= eaten * 13 * saturate((slow.a - .42) * 4);
                float o = 1.8 * (.45 + 1.2 * slow.g);
                float cover = saturate((d + o) * px + .5);
                clip(cover - .004);

                float4 s = SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, i.uv.xy / _Sheet.xy + i.n.w * float2(7.3, 3.1), -.3);
                half3 col = s.rgb;

                // Light on the edges.
                float4 g = exp(-i.e * i.e / 27.0) * i.k;
                float v = .62 + (s.a - .5) * 2 + dot(g, 1) * 1.45 + i.n.z;
                if (s.a < .02) v = 0;

                // Things nailed to it.
                if (_Kind.x > 0)
                {
                    float2 q = float2((frac(i.uv.x / 26 + .5) - .5) * 26, min(i.e.x, i.e.z) - 6.2);
                    float r = length(q);
                    v = r < 3.3 ? 0 : v;
                    if (r < 2.1) { v = .74 - q.x * .1 + q.y * (i.e.x < i.e.z ? .1 : -.1); col = half3(.72, .69, .64); }
                }
                if (_Kind.y > 0)
                {
                    float2 q = float2(min(i.e.y, i.e.w) - 6.5, min(i.e.x, i.e.z) - 5);
                    if (dot(q, q) < 1.7) v = 0;
                }

                // Cracks open as the damage grows.
                float crack = saturate((marks.r - (1.02 - dmg * .92)) * 26 * saturate(px * .5 + .3));
                // Soot in crisp patches.
                float soot = i.m.y;
                float sooty = saturate((soot * 1.25 - marks.b) * 9);
                v -= sooty * .34; col = lerp(col, half3(.20, .16, .14), sooty * .7);

                float sharp = _Sheet.z * px;
                half3 c = ComicTone(col, v, ComicDot(i.uv.xy / _Sheet.z), sharp);
                c = lerp(c, INK, crack);

                // Acid glows and drips, soda foam sits in white lumps.
                float acid = i.m.z;
                if (acid > .01)
                {
                    float a = acid * .8 + .12 - marks.b;
                    float ring = saturate((a + .07) * 26), fill = saturate(a * 26);
                    c = lerp(c, INK, ring * .9);
                    c = lerp(c, marks.b * 9 % 1 > .82 ? half3(.89, 1, .6) : half3(.624, .847, .235), fill);
                }
                float soda = i.m.w;
                if (soda > .01)
                {
                    float a = soda * .72 - marks.a;
                    c = lerp(c, INK, saturate((a + .06) * 24));
                    c = lerp(c, marks.g > .6 ? half3(.78, .87, .88) : half3(.97, 1, .98), saturate(a * 24));
                }

                c *= i.n.y;
                c = lerp(INK, c, saturate(d * px + .5));
                return half4(c, cover * (_Kind.z > 0 && crack < .5 && d > 0 ? .62 : 1));
            }
            ENDHLSL
        }
    }
}
