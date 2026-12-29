#ifndef SCHARR_OPERATORS_DEFINED
#define SCHARR_OPERATORS_DEFINED

struct ScharrOperators {
    float3x3 x;
    float3x3 y;
};

#endif

ScharrOperators GetEdgeDetectionKernels(){
    ScharrOperators kernels;
    kernels.x = float3x3(-3, -10, -3, 0, 0, 0, 3, 10, 3);
    kernels.y = float3x3(-3, 0, 3, -10, 0, 10, -3, 0, 3);
    return kernels;
}

// softness 0 is the hard line the stages use. 1 is the line for items only: soft-edged, sized for
// 1080p at any resolution, with a bold outer edge (depth) and thin inner detail (normals).

void DepthBasedOutlines_float(float2 screenUV, float2 px, float softness, out float outlines){
    outlines = 0;
    #if defined(UNITY_DECLARE_DEPTH_TEXTURE_INCLUDED)
    ScharrOperators kernels = GetEdgeDetectionKernels();
    float gx = 0;
    float gy = 0;
    float cd = SampleSceneDepth(screenUV);
    float around = 0;
    float2 spread = px * lerp(1, _ScreenParams.y / 1080, softness);

    for(int i = -1; i <= 1; i++){
        for(int j = -1; j <= 1; j++){
            if(i == 0 && j == 0) continue;
            float2 offset = float2(i,j) * spread;
            float d = SampleSceneDepth (screenUV + offset);

            gx += d * kernels.x[i+1][j+1];
            gy += d * kernels.y[i+1][j+1];
            around += d / 8;
        }
    }

    float g = sqrt(gx * gx + gy * gy);
    // Raw depth is flat across any plane, so this is only non-zero at a real step, in metres.
    float stepHeight = abs(around - cd) / max(cd, 1e-6) * LinearEyeDepth(cd, _ZBufferParams);
    outlines = lerp(step(.02, g), smoothstep(.03, .12, stepHeight), softness);
    #endif
}

void NormalBasedOutlines_float(float2 screenUV, float2 px, float softness, out float outlines){
    outlines = 0;
    #if defined(UNITY_DECLARE_NORMALS_TEXTURE_INCLUDED)
    ScharrOperators kernels = GetEdgeDetectionKernels();
    float gx = 0;
    float gy = 0;
    float3 cn = SampleSceneNormals(screenUV);
    float2 spread = lerp(px, _ScreenParams.y / 1080 / _ScreenParams.xy, softness);
    for(int i = -1; i <= 1; i++){
        for(int j = -1; j <= 1; j++){
            if(i == 0 && j == 0) continue;
            float2 offset = float2(i,j) * spread;
            float3 n = SampleSceneNormals(screenUV + offset);
            float dp = dot(cn, n);
            gx += dp * kernels.x[i+1][j+1];
            gy += dp * kernels.y[i+1][j+1];
        }
    }

    float g = sqrt(gx * gx + gy * gy);
    outlines = lerp(step(3, g), smoothstep(3, 12, g), softness);
    #endif
}