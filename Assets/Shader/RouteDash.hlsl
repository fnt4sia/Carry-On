// The maths behind RouteDash.shadergraph: the dashed route between two stage-select nodes, for a
// LineRenderer in Tile texture mode.
//
// The dashes are drawn from the UVs rather than a texture: Tile mode runs uv.x in metres along
// the line, so each dash is a rounded capsule measured in metres with an outline ring, and it
// stays crisp at any zoom. The dashes march slowly toward the far end, which is also the way to
// the next stage.
#ifndef CARRY_ON_ROUTE_DASH_INCLUDED
#define CARRY_ON_ROUTE_DASH_INCLUDED

// Set per route by MapRoute.
float _LineWidth;
float _RouteLength;

void RouteDash_float(float2 UV, float Time, float4 FillColor, float4 EdgeColor,
    float DashLength, float GapLength, float EdgeWidth, float Speed, float EndFade,
    out float3 Color, out float Alpha)
{
    float along = UV.x;
    float period = DashLength + GapLength;
    float local = frac((along - Time * Speed) / period) * period - period * 0.5;

    // Signed distance to a capsule as long as the dash and as wide as the line.
    float radius = _LineWidth * 0.5;
    float across = (UV.y - 0.5) * _LineWidth;
    float halfStraight = max(DashLength * 0.5 - radius, 0.0);
    float dist = length(float2(max(abs(local) - halfStraight, 0.0), across)) - radius;

    float aa = max(fwidth(dist), 1e-4);
    float shape = 1.0 - smoothstep(-aa, aa, dist);
    float rim = smoothstep(-radius * EdgeWidth - aa, -radius * EdgeWidth + aa, dist);

    float fade = saturate(along / max(EndFade, 0.01))
               * saturate((_RouteLength - along) / max(EndFade, 0.01));

    Color = lerp(FillColor.rgb, EdgeColor.rgb, rim);
    Alpha = shape * fade;
}

#endif
