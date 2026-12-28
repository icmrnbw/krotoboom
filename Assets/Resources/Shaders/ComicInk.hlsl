// What makes everything look printed: flat colour, then dots, then solid ink.
#ifndef COMIC_INK
#define COMIC_INK

static const half3 INK = half3(.0510, .0431, .0471);

// Distance to the nearest dot centre of a grid turned by 45 degrees, 0 in the middle of a dot .. 1 in the corner.
float ComicDot(float2 uv)
{
    float2 q = float2(uv.x + uv.y, uv.x - uv.y) * .70711;
    q = frac(q) - .5;
    return length(q) * 1.41421;
}

// v: how light the spot is (0 .. 1). u: position in dots. sharp: pixels per dot.
half3 ComicTone(half3 col, float v, float dotd, float sharp)
{
    col *= v > .95 ? 1.13 : 1.0;
    float mid = saturate((v - .36) / .24);
    float cov = saturate((dotd - (1 - mid)) * sharp * .72 + .5);
    // Dots too small to print melt into an even tone.
    float even = saturate(1 - 1.57 * (1 - mid) * (1 - mid));
    cov = lerp(even, cov, saturate((sharp - 2.2) * .8));
    cov = v > .6 ? 1 : v < .36 ? 0 : cov;
    return lerp(INK, saturate(col), cov);
}
#endif
