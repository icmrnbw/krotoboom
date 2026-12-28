// Darkness laid over the scene as dots of ink-blue; lamps, fire and blasts burn holes in it.
Shader "Comic/Night"
{
    Properties
    {
        [MainTexture] _MainTex ("Light map", 2D) = "black" {}
        _Dark ("Darkness", Color) = (.06, .07, .16, 1)
        _Shape ("Strength, dots per height, aspect, glow", Vector) = (0, 118, 2.2, 1)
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
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Dark;
                float4 _Shape;
            CBUFFER_END
            struct A { float3 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; o.p = TransformObjectToHClip(i.p); o.uv = i.uv; return o; }

            half4 frag(V i) : SV_Target
            {
                half4 l = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float dotd = ComicDot(float2(i.uv.x * _Shape.z, i.uv.y) * _Shape.y);
                float sharp = _ScreenParams.y / _Shape.y;
                float lit = l.a;
                // Two tones: an even dusk everywhere, and heavy dots where no light reaches.
                float r = saturate(1.05 - lit * 1.5) * 1.05;
                float k = saturate((r - dotd) * sharp * .72 + .5);
                float a = _Shape.x * (.50 * saturate(1.15 - lit * 1.25) + .30 * k);
                // The colour of the light, as sparse dots.
                float g = saturate((lit * .62 - dotd) * sharp * .72 + .5) * _Shape.w * saturate(lit * 2) * .28;
                half3 c = lerp(_Dark.rgb, l.rgb, g > a ? 1 : 0);
                return half4(c, max(a, g));
            }
            ENDHLSL
        }
    }
}
