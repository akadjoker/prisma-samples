#version 450
#extension GL_GOOGLE_include_directive : require

#include "PNTriangles11.glsl"
#include "AdaptiveTessellation.glsl"

// The hull shader variants of the original (USE_* defines) are specialization constants. [maxtessfactor(9)] has no GLSL
// equivalent: the factors never exceed 9 here (the slider gives 1 to 9 and the adaptive modes lerp down from it).
layout(constant_id = 0) const bool USE_BACK_FACE_CULLING = false;
layout(constant_id = 1) const bool USE_VIEW_FRUSTUM_CULLING = false;
layout(constant_id = 2) const bool USE_SCREEN_SPACE_ADAPTIVE_TESSELLATION = false;
layout(constant_id = 3) const bool USE_DISTANCE_ADAPTIVE_TESSELLATION = false;
layout(constant_id = 4) const bool USE_SCREEN_RESOLUTION_ADAPTIVE_TESSELLATION = false;
layout(constant_id = 5) const bool USE_ORIENTATION_ADAPTIVE_TESSELLATION = false;

layout(vertices = 3) out;

struct HS_Input
{
    vec3 f3Position;
    vec3 f3Normal;
    vec2 f2TexCoord;
};

struct HS_ConstantOutput
{
    float fTessFactor[3];
    float fInsideTessFactor;

    vec3 f3B210;
    vec3 f3B120;
    vec3 f3B021;
    vec3 f3B012;
    vec3 f3B102;
    vec3 f3B201;
    vec3 f3B111;

    vec3 f3N110;
    vec3 f3N011;
    vec3 f3N101;
};

layout(location = 0) in vec3 vPosition[];
layout(location = 1) in vec3 vNormal[];
layout(location = 2) in vec2 vTexCoord[];

layout(location = 0) out vec3 oPosition[];
layout(location = 1) out vec3 oNormal[];
layout(location = 2) out vec2 oTexCoord[];

layout(location = 3) patch out vec3 f3B210;
layout(location = 4) patch out vec3 f3B120;
layout(location = 5) patch out vec3 f3B021;
layout(location = 6) patch out vec3 f3B012;
layout(location = 7) patch out vec3 f3B102;
layout(location = 8) patch out vec3 f3B201;
layout(location = 9) patch out vec3 f3B111;
layout(location = 10) patch out vec3 f3N110;
layout(location = 11) patch out vec3 f3N011;
layout(location = 12) patch out vec3 f3N101;

HS_ConstantOutput HS_PNTrianglesConstant(HS_Input I[3])
{
    HS_ConstantOutput O = HS_ConstantOutput(float[3](0.0, 0.0, 0.0), 0.0, vec3(0.0), vec3(0.0), vec3(0.0), vec3(0.0), vec3(0.0), vec3(0.0), vec3(0.0), vec3(0.0), vec3(0.0), vec3(0.0));
    bool bViewFrustumCull = false;
    bool bBackFaceCull = false;
    float fEdgeDot[3];

    if (USE_VIEW_FRUSTUM_CULLING)
    {
        bViewFrustumCull = ViewFrustumCull(I[0].f3Position, I[1].f3Position, I[2].f3Position, g_f4ViewFrustumPlanes, g_f4GUIParams2.y);
    }

    if (USE_BACK_FACE_CULLING)
    {
        fEdgeDot[0] = GetEdgeDotProduct(I[2].f3Normal, I[0].f3Normal, g_f4ViewVector.xyz);
        fEdgeDot[1] = GetEdgeDotProduct(I[0].f3Normal, I[1].f3Normal, g_f4ViewVector.xyz);
        fEdgeDot[2] = GetEdgeDotProduct(I[1].f3Normal, I[2].f3Normal, g_f4ViewVector.xyz);

        bBackFaceCull = BackFaceCull(fEdgeDot[0], fEdgeDot[1], fEdgeDot[2], g_f4GUIParams1.x);
    }

    if (!bViewFrustumCull && !bBackFaceCull)
    {
        O.fTessFactor[0] = O.fTessFactor[1] = O.fTessFactor[2] = g_f4TessFactors.x;
        float fAdaptiveScaleFactor;

        if (USE_SCREEN_SPACE_ADAPTIVE_TESSELLATION)
        {
            vec2 f2EdgeScreenPosition0 = GetScreenSpacePosition(I[0].f3Position, g_f4x4ViewProjection, g_f4ScreenParams.x, g_f4ScreenParams.y);
            vec2 f2EdgeScreenPosition1 = GetScreenSpacePosition(I[1].f3Position, g_f4x4ViewProjection, g_f4ScreenParams.x, g_f4ScreenParams.y);
            vec2 f2EdgeScreenPosition2 = GetScreenSpacePosition(I[2].f3Position, g_f4x4ViewProjection, g_f4ScreenParams.x, g_f4ScreenParams.y);
            fAdaptiveScaleFactor = GetScreenSpaceAdaptiveScaleFactor(f2EdgeScreenPosition2, f2EdgeScreenPosition0, g_f4TessFactors.x, g_f4GUIParams1.w);
            O.fTessFactor[0] = mix(1.0, O.fTessFactor[0], fAdaptiveScaleFactor);
            fAdaptiveScaleFactor = GetScreenSpaceAdaptiveScaleFactor(f2EdgeScreenPosition0, f2EdgeScreenPosition1, g_f4TessFactors.x, g_f4GUIParams1.w);
            O.fTessFactor[1] = mix(1.0, O.fTessFactor[1], fAdaptiveScaleFactor);
            fAdaptiveScaleFactor = GetScreenSpaceAdaptiveScaleFactor(f2EdgeScreenPosition1, f2EdgeScreenPosition2, g_f4TessFactors.x, g_f4GUIParams1.w);
            O.fTessFactor[2] = mix(1.0, O.fTessFactor[2], fAdaptiveScaleFactor);
        }
        else
        {
            if (USE_DISTANCE_ADAPTIVE_TESSELLATION)
            {
                fAdaptiveScaleFactor = GetDistanceAdaptiveScaleFactor(g_f4Eye.xyz, I[2].f3Position, I[0].f3Position, g_f4TessFactors.z, g_f4TessFactors.w * g_f4GUIParams1.z);
                O.fTessFactor[0] = mix(1.0, O.fTessFactor[0], fAdaptiveScaleFactor);
                fAdaptiveScaleFactor = GetDistanceAdaptiveScaleFactor(g_f4Eye.xyz, I[0].f3Position, I[1].f3Position, g_f4TessFactors.z, g_f4TessFactors.w * g_f4GUIParams1.z);
                O.fTessFactor[1] = mix(1.0, O.fTessFactor[1], fAdaptiveScaleFactor);
                fAdaptiveScaleFactor = GetDistanceAdaptiveScaleFactor(g_f4Eye.xyz, I[1].f3Position, I[2].f3Position, g_f4TessFactors.z, g_f4TessFactors.w * g_f4GUIParams1.z);
                O.fTessFactor[2] = mix(1.0, O.fTessFactor[2], fAdaptiveScaleFactor);
            }

            if (USE_SCREEN_RESOLUTION_ADAPTIVE_TESSELLATION)
            {
                fAdaptiveScaleFactor = GetScreenResolutionAdaptiveScaleFactor(g_f4ScreenParams.x, g_f4ScreenParams.y, g_fMaxScreenWidth * g_f4GUIParams2.x, g_fMaxScreenHeight * g_f4GUIParams2.x);
                O.fTessFactor[0] = mix(1.0, O.fTessFactor[0], fAdaptiveScaleFactor);
                fAdaptiveScaleFactor = GetScreenResolutionAdaptiveScaleFactor(g_f4ScreenParams.x, g_f4ScreenParams.y, g_fMaxScreenWidth * g_f4GUIParams2.x, g_fMaxScreenHeight * g_f4GUIParams2.x);
                O.fTessFactor[1] = mix(1.0, O.fTessFactor[1], fAdaptiveScaleFactor);
                fAdaptiveScaleFactor = GetScreenResolutionAdaptiveScaleFactor(g_f4ScreenParams.x, g_f4ScreenParams.y, g_fMaxScreenWidth * g_f4GUIParams2.x, g_fMaxScreenHeight * g_f4GUIParams2.x);
                O.fTessFactor[2] = mix(1.0, O.fTessFactor[2], fAdaptiveScaleFactor);
            }
        }

        if (USE_ORIENTATION_ADAPTIVE_TESSELLATION)
        {
            if (!USE_BACK_FACE_CULLING)
            {
                fEdgeDot[0] = GetEdgeDotProduct(I[2].f3Normal, I[0].f3Normal, g_f4ViewVector.xyz);
                fEdgeDot[1] = GetEdgeDotProduct(I[0].f3Normal, I[1].f3Normal, g_f4ViewVector.xyz);
                fEdgeDot[2] = GetEdgeDotProduct(I[1].f3Normal, I[2].f3Normal, g_f4ViewVector.xyz);
            }

            fAdaptiveScaleFactor = GetOrientationAdaptiveScaleFactor(fEdgeDot[0], g_f4GUIParams1.y);
            float fTessFactor0 = mix(1.0, g_f4TessFactors.x, fAdaptiveScaleFactor);
            fAdaptiveScaleFactor = GetOrientationAdaptiveScaleFactor(fEdgeDot[1], g_f4GUIParams1.y);
            float fTessFactor1 = mix(1.0, g_f4TessFactors.x, fAdaptiveScaleFactor);
            fAdaptiveScaleFactor = GetOrientationAdaptiveScaleFactor(fEdgeDot[2], g_f4GUIParams1.y);
            float fTessFactor2 = mix(1.0, g_f4TessFactors.x, fAdaptiveScaleFactor);

            if (USE_SCREEN_SPACE_ADAPTIVE_TESSELLATION || USE_DISTANCE_ADAPTIVE_TESSELLATION)
            {
                O.fTessFactor[0] = (O.fTessFactor[0] + fTessFactor0) / 2.0;
                O.fTessFactor[1] = (O.fTessFactor[1] + fTessFactor1) / 2.0;
                O.fTessFactor[2] = (O.fTessFactor[2] + fTessFactor2) / 2.0;
            }
            else
            {
                O.fTessFactor[0] = fTessFactor0;
                O.fTessFactor[1] = fTessFactor1;
                O.fTessFactor[2] = fTessFactor2;
            }
        }

        vec3 f3B003 = I[0].f3Position;
        vec3 f3B030 = I[1].f3Position;
        vec3 f3B300 = I[2].f3Position;
        vec3 f3N002 = I[0].f3Normal;
        vec3 f3N020 = I[1].f3Normal;
        vec3 f3N200 = I[2].f3Normal;

        O.f3B210 = ((2.0 * f3B003) + f3B030 - (dot((f3B030 - f3B003), f3N002) * f3N002)) / 3.0;
        O.f3B120 = ((2.0 * f3B030) + f3B003 - (dot((f3B003 - f3B030), f3N020) * f3N020)) / 3.0;
        O.f3B021 = ((2.0 * f3B030) + f3B300 - (dot((f3B300 - f3B030), f3N020) * f3N020)) / 3.0;
        O.f3B012 = ((2.0 * f3B300) + f3B030 - (dot((f3B030 - f3B300), f3N200) * f3N200)) / 3.0;
        O.f3B102 = ((2.0 * f3B300) + f3B003 - (dot((f3B003 - f3B300), f3N200) * f3N200)) / 3.0;
        O.f3B201 = ((2.0 * f3B003) + f3B300 - (dot((f3B300 - f3B003), f3N002) * f3N002)) / 3.0;
        vec3 f3E = (O.f3B210 + O.f3B120 + O.f3B021 + O.f3B012 + O.f3B102 + O.f3B201) / 6.0;
        vec3 f3V = (f3B003 + f3B030 + f3B300) / 3.0;
        O.f3B111 = f3E + ((f3E - f3V) / 2.0);

        float fV12 = 2.0 * dot(f3B030 - f3B003, f3N002 + f3N020) / dot(f3B030 - f3B003, f3B030 - f3B003);
        O.f3N110 = normalize(f3N002 + f3N020 - fV12 * (f3B030 - f3B003));
        float fV23 = 2.0 * dot(f3B300 - f3B030, f3N020 + f3N200) / dot(f3B300 - f3B030, f3B300 - f3B030);
        O.f3N011 = normalize(f3N020 + f3N200 - fV23 * (f3B300 - f3B030));
        float fV31 = 2.0 * dot(f3B003 - f3B300, f3N200 + f3N002) / dot(f3B003 - f3B300, f3B003 - f3B300);
        O.f3N101 = normalize(f3N200 + f3N002 - fV31 * (f3B003 - f3B300));
    }
    else
    {
        O.fTessFactor[0] = 0.0;
        O.fTessFactor[1] = 0.0;
        O.fTessFactor[2] = 0.0;
    }

    O.fInsideTessFactor = (O.fTessFactor[0] + O.fTessFactor[1] + O.fTessFactor[2]) / 3.0;

    return O;
}

void main()
{
    oPosition[gl_InvocationID] = vPosition[gl_InvocationID];
    oNormal[gl_InvocationID] = vNormal[gl_InvocationID];
    oTexCoord[gl_InvocationID] = vTexCoord[gl_InvocationID];

    if (gl_InvocationID == 0)
    {
        HS_Input I[3];
        for (int i = 0; i < 3; i++)
        {
            I[i].f3Position = vPosition[i];
            I[i].f3Normal = vNormal[i];
            I[i].f2TexCoord = vTexCoord[i];
        }

        HS_ConstantOutput O = HS_PNTrianglesConstant(I);

        gl_TessLevelOuter[0] = O.fTessFactor[0];
        gl_TessLevelOuter[1] = O.fTessFactor[1];
        gl_TessLevelOuter[2] = O.fTessFactor[2];
        gl_TessLevelInner[0] = O.fInsideTessFactor;
        f3B210 = O.f3B210;
        f3B120 = O.f3B120;
        f3B021 = O.f3B021;
        f3B012 = O.f3B012;
        f3B102 = O.f3B102;
        f3B201 = O.f3B201;
        f3B111 = O.f3B111;
        f3N110 = O.f3N110;
        f3N011 = O.f3N011;
        f3N101 = O.f3N101;
    }
}
