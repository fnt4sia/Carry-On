// The maths behind StylizedWater.shadergraph: the stage-select sea.
//
// Colour comes from how deep the water is, read from the seabed terrain's heightmap and from
// each island's shallow shelf (WaterSeabed feeds both in): see-through turquoise over the
// shallows, opaque blue in the deep, a foam rim at the shore, shore-wave lines rolling in, and
// sun glints on open water. The island shelves aren't in the terrain, so they move with the
// islands (IslandShallows). It takes the main light's shadows so the drifting clouds darken it.
//
// Why it doesn't read the camera depth texture like most water: the outline pass draws edges
// from the depth and normals textures, so anything under a water surface that doesn't write
// them shows through as ghost outlines. The graph forces depth write on and Water.mat sits at
// queue 2450 (end of the opaque range), so the depth-normals prepass sees one flat sea — which
// means the depth texture holds the water itself, not the seabed. The terrain heightmap is the
// seabed.
#ifndef CARRY_ON_STYLIZED_WATER_INCLUDED
#define CARRY_ON_STYLIZED_WATER_INCLUDED

// Set per renderer by WaterSeabed. Without a seabed every pixel reads as deep.
TEXTURE2D(_SeabedHeightmap);
SAMPLER(sampler_SeabedHeightmap);
float4 _SeabedOrigin;   // xyz = terrain corner, w = 1 when a seabed is bound
float4 _SeabedSize;     // x = width, y = heightmap value -> metres, z = length, w = heightmap resolution

// Set per renderer by WaterSeabed from every IslandShallows. Must match its MaxIslands.
#define MAX_ISLAND_SHALLOWS 32
float4 _IslandShallows[MAX_ISLAND_SHALLOWS];   // xy = centre (world xz), z = platform radius, w = slope width
float _IslandShallowCount;

float2 Water_Hash2(float2 p)
{
    p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
    return frac(sin(p) * 43758.5453);
}

float Water_ValueNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = Water_Hash2(i).x, b = Water_Hash2(i + float2(1, 0)).x;
    float c = Water_Hash2(i + float2(0, 1)).x, d = Water_Hash2(i + float2(1, 1)).x;
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

// Sun glints: one short horizontal dash per cell, wandering inside it and fading in and out on
// its own clock, so the open sea twinkles instead of carrying lines.
float Water_Glints(float2 p, float t, float size)
{
    float2 n = floor(p), f = frac(p);
    // Antialias width from p itself: r jumps where the cell changes inside a pixel quad, and
    // fwidth(r) there draws the cell grid onto the sea.
    float aa = length(fwidth(p)) * 0.7;
    float glint = 0.0;
    for (int y = -1; y <= 1; y++)
    for (int x = -1; x <= 1; x++)
    {
        float2 g = float2(x, y);
        float2 h = Water_Hash2(n + g);
        float2 o = 0.5 + 0.35 * sin(t * 0.5 + 6.2831 * h);
        float2 d = (g + o - f) * float2(0.12, 1.0);
        float twinkle = saturate(sin(t * 1.7 + h.x * 6.2831) * 1.6 - 0.6);
        float r = length(d);
        glint = max(glint, (1.0 - smoothstep(size - aa, size + aa, r)) * twinkle);
    }
    return glint;
}

// The highest seabed any island's shelf puts here: a flat platform shelfDepth under the surface,
// then a slope down past the deep colour. Overlapping shelves merge into one.
float Water_IslandShelfY(float2 xz, float surfaceY, float shelfDepth)
{
    // One wobble shared by every shelf, so the edges wander instead of tracing circles.
    float wobble = (Water_ValueNoise(xz * 0.22) - 0.5) * 2.2;
    float seabedY = -1000.0;
    int count = min((int)_IslandShallowCount, MAX_ISLAND_SHALLOWS);
    for (int i = 0; i < count; i++)
    {
        float4 shelf = _IslandShallows[i];
        float slope = saturate((length(xz - shelf.xy) + wobble - shelf.z) / max(shelf.w, 0.01));
        seabedY = max(seabedY, lerp(surfaceY - shelfDepth, surfaceY - 8.0, smoothstep(0.0, 1.0, slope)));
    }
    return seabedY;
}

float Water_Depth(float3 positionWS, float shelfDepth)
{
    float seabedY = -1000.0;
    if (_SeabedOrigin.w > 0.5)
    {
        // Heightmap samples sit on the terrain's corners, so remap to texel centres.
        float2 uv = (positionWS.xz - _SeabedOrigin.xz) / _SeabedSize.xz;
        uv = (uv * (_SeabedSize.w - 1.0) + 0.5) / _SeabedSize.w;
        seabedY = _SeabedOrigin.y + SAMPLE_TEXTURE2D(_SeabedHeightmap, sampler_SeabedHeightmap, uv).r * _SeabedSize.y;
    }
    seabedY = max(seabedY, Water_IslandShelfY(positionWS.xz, positionWS.y, shelfDepth));
    return positionWS.y - seabedY;
}

void StylizedWater_float(float3 PositionWS, float Time,
    float4 ShallowColor, float4 DeepColor, float DepthRange, float Bands, float ShelfDepth,
    float4 FoamColor, float FoamDepth, float ShoreWaveRange, float ShoreWaveSpacing, float ShoreWaveSpeed,
    float4 SparkleColor, float SparkleScale, float SparkleSpeed, float SparkleWidth, float SparkleCoverage,
    float ShadowStrength,
    out float3 Color, out float Alpha)
{
    float2 xz = PositionWS.xz;

    // A little noise on the depth keeps the foam and wave lines from tracing the terrain's
    // contours too neatly.
    float depth = Water_Depth(PositionWS, ShelfDepth) + (Water_ValueNoise(xz * 0.35 + Time * 0.2) - 0.5) * 0.5;

    float deepness = saturate(depth / max(DepthRange, 0.01));
    if (Bands > 0.5)
    {
        float banded = deepness * Bands;
        float fl = floor(banded);
        deepness = (fl + smoothstep(0.85, 1.0, banded - fl)) / Bands;
    }
    float4 color = lerp(ShallowColor, DeepColor, deepness);

    float sparkle = Water_Glints(xz * SparkleScale, Time * SparkleSpeed, SparkleWidth);
    float patch = Water_ValueNoise(xz * 0.045 + float2(Time * 0.04, Time * 0.025));
    sparkle *= smoothstep(1.0 - SparkleCoverage, 1.0 - SparkleCoverage + 0.12, patch);
    color.rgb = lerp(color.rgb, SparkleColor.rgb, sparkle * SparkleColor.a * deepness);

    // Shore waves: thin bands at fixed depths that drift shoreward over time.
    float wavePhase = frac(depth / max(ShoreWaveSpacing, 0.01) + Time * ShoreWaveSpeed);
    float waveLine = smoothstep(0.78, 0.86, wavePhase) * (1.0 - smoothstep(0.9, 0.98, wavePhase));
    waveLine *= saturate(1.0 - depth / max(ShoreWaveRange, 0.01));

    float foam = 1.0 - smoothstep(FoamDepth * 0.75, FoamDepth, depth);
    color = lerp(color, FoamColor, saturate(max(foam, waveLine * 0.85)));

    // The graph declares _MAIN_LIGHT_SHADOWS / _CASCADE / _SHADOWS_SOFT, so this reads the real
    // shadow map. The node preview has none.
#ifndef SHADERGRAPH_PREVIEW
    float shadow = GetMainLight(TransformWorldToShadowCoord(PositionWS)).shadowAttenuation;
    color.rgb *= lerp(1.0 - ShadowStrength, 1.0, shadow);
#endif

    Color = color.rgb;
    Alpha = color.a;
}

#endif
