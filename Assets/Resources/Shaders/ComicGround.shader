// The ground: a small map of distances to the surface (one pixel per unit) turned into ink outline,
// lit rim, speckled mud, stone and soot. Lumps knocked out of it use the same shader.
Shader "Comic/Ground"
{
    Properties
    {
        [MainTexture] _MainTex ("Mud", 2D) = "white" {}
        _Stone ("Stone", 2D) = "white" {}
        _Marks ("Marks", 2D) = "black" {}
        _Field ("Distance, stone, burnt, light", 2D) = "black" {}
        _Place ("World position of the corner, size", Vector) = (0, 0, 130, 130)
        _Water ("Water level, tint", Vector) = (-10000, 1, 1, 1)
        _Mud ("Colour of the mud", Color) = (1, 1, 1, 1)
        _Dim ("Back wall of a cave: how dim", Float) = 0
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
            TEXTURE2D(_Stone); SAMPLER(sampler_Stone);
            TEXTURE2D(_Marks); SAMPLER(sampler_Marks);
            TEXTURE2D(_Field); SAMPLER(sampler_Field);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _Stone_ST, _Marks_ST, _Field_ST;
                float4 _Place;
                float4 _Water;
                half4 _Mud;
                float _Dim;
            CBUFFER_END
            struct A { float3 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; };

            V vert(A i)
            {
                V o;
                o.p = TransformObjectToHClip(i.p);
                o.uv = i.uv;                                    // 0..1 over the field texture
                o.w.xy = _Place.xy + i.uv * _Place.zw;          // place on the map (where a lump came from, too)
                o.w.z = TransformObjectToWorld(i.p).y;          // height it is at now
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float px = 1 / max(1e-4, length(ddx(i.w.xy)) + length(ddy(i.w.xy))) * 1.41;
                float4 f = SAMPLE_TEXTURE2D(_Field, sampler_Field, i.uv);
                float4 marks = SAMPLE_TEXTURE2D(_Marks, sampler_Marks, i.w.xy / 256);
                float d = (f.r - .5) * 24 + (marks.g - .5) * 1.6;
                float o = 1.9 * (.45 + 1.2 * marks.a);
                float cover = saturate((d + o) * px + .5);
                clip(cover - .004);

                float4 mud = SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, i.w.xy / float2(1024, 512), -.3);
                float4 slow = SAMPLE_TEXTURE2D(_Marks, sampler_Marks, i.w.xy / 940 + .21);
                half3 col = mud.rgb * _Mud.rgb;
                float lean = mud.a;

                // A plain lighter band under the surface, then more and more black the deeper it goes.
                float band = saturate((9.5 - d + (marks.g - .5) * 5) * .7);
                float up = saturate((f.a - .5) * 6 + .35);
                col = lerp(col, half3(.50, .43, .345) * _Mud.rgb, band * up);
                lean = lerp(lean, .56 + (marks.b - .5) * .3, band * up);
                float v = .62 + (lean - .5) * 2;
                if (lean < .02) v = 0;
                float deep = _Dim > 0 ? _Dim : saturate((_Water.x + 330 - i.w.z) / 330);
                v -= saturate(deep * 1.15 - .2) * .62 * (slow.b * 1.3 + .25);

                // Stone.
                float st = saturate((f.g - .5 + (marks.g - .5) * .22) * 9);
                if (st > 0)
                {
                    float4 q = SAMPLE_TEXTURE2D_BIAS(_Stone, sampler_Stone, i.w.xy / 256, -.3);
                    float qv = q.a < .02 ? 0 : .60 + (q.a - .5) * 2;
                    float rim = saturate(1 - abs(f.g - .5 + (marks.g - .5) * .22) * 14);
                    col = lerp(col, q.rgb, st); v = lerp(v, qv, st); v -= rim * .5;
                }

                v += (f.a - .5) * 2.9;
                // Scorched by a blast.
                float burnt = saturate((f.b * 1.35 - marks.b * .75) * 6);
                v -= burnt * .36; col = lerp(col, half3(.22, .17, .145), burnt * .65);

                half3 c = ComicTone(col, v, ComicDot(i.w.xy / 2.8284), 2.8284 * px);
                c *= 1 - _Dim * 1.35;
                c = lerp(INK, c, saturate(d * px + .5));
                return half4(c, cover);
            }
            ENDHLSL
        }
    }
}
