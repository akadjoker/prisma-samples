#version 450
#extension GL_GOOGLE_include_directive : require

#include "shader_include.glsl"
#include "AdaptiveTessellation.glsl"

// The four defines of the original (DENSITY_BASED_TESSELLATION, DISTANCE_ADAPTIVE_TESSELLATION, SCREEN_SPACE_ADAPTIVE_TESSELLATION and
// FRUSTUM_CULLING_OPTIMIZATION) are specialization constants; the ids are shared with VS.vert. [maxtessfactor(15.0)] has no GLSL equivalent.
layout(constant_id = 0) const bool DENSITY_BASED_TESSELLATION = false;
layout(constant_id = 1) const bool DISTANCE_ADAPTIVE_TESSELLATION = false;
layout(constant_id = 2) const bool SCREEN_SPACE_ADAPTIVE_TESSELLATION = false;
layout(constant_id = 3) const bool FRUSTUM_CULLING_OPTIMIZATION = false;

layout(vertices = 3) out;

layout(set = 2, binding = 0, std430) readonly buffer DensityBuffer
{
    vec4 g_DensityBuffer[];
};

struct VS_OUTPUT_HS_INPUT
{
    vec3 vWorldPos;
    vec3 vNormal;
    float fVertexDistanceFactor;
    vec2 texCoord;
    vec3 vLightTS;
};

struct HS_CONSTANT_DATA_OUTPUT
{
    float Edges[3];
    float Inside;
};

layout(location = 0) in vec3 vWorldPos[];
layout(location = 1) in vec3 vNormal[];
layout(location = 2) in float fVertexDistanceFactor[];
layout(location = 3) in vec2 texCoord[];
layout(location = 4) in vec3 vLightTS[];

layout(location = 0) out vec3 oWorldPos[];
layout(location = 1) out vec3 oNormal[];
layout(location = 2) out vec2 oTexCoord[];
layout(location = 3) out vec3 oLightTS[];

HS_CONSTANT_DATA_OUTPUT ConstantsHS(VS_OUTPUT_HS_INPUT p[3], uint PatchID)
{
    HS_CONSTANT_DATA_OUTPUT O = HS_CONSTANT_DATA_OUTPUT(float[3](0.0, 0.0, 0.0), 0.0);
    vec4 vEdgeTessellationFactors = g_vTessellationFactor.xxxy;

    if (DISTANCE_ADAPTIVE_TESSELLATION)
    {
        vEdgeTessellationFactors.x = 0.5 * (p[1].fVertexDistanceFactor + p[2].fVertexDistanceFactor);
        vEdgeTessellationFactors.y = 0.5 * (p[2].fVertexDistanceFactor + p[0].fVertexDistanceFactor);
        vEdgeTessellationFactors.z = 0.5 * (p[0].fVertexDistanceFactor + p[1].fVertexDistanceFactor);
        vEdgeTessellationFactors.w = vEdgeTessellationFactors.x;

        vEdgeTessellationFactors *= g_vTessellationFactor.xxxy;
    }
    else if (SCREEN_SPACE_ADAPTIVE_TESSELLATION)
    {
        vec2 f2EdgeScreenPosition0 = GetScreenSpacePosition(p[0].vWorldPos.xyz, g_mViewProjection, g_vScreenResolution.x, g_vScreenResolution.y);
        vec2 f2EdgeScreenPosition1 = GetScreenSpacePosition(p[1].vWorldPos.xyz, g_mViewProjection, g_vScreenResolution.x, g_vScreenResolution.y);
        vec2 f2EdgeScreenPosition2 = GetScreenSpacePosition(p[2].vWorldPos.xyz, g_mViewProjection, g_vScreenResolution.x, g_vScreenResolution.y);

        vEdgeTessellationFactors.x = g_vTessellationFactor.w * distance(f2EdgeScreenPosition2, f2EdgeScreenPosition1);
        vEdgeTessellationFactors.y = g_vTessellationFactor.w * distance(f2EdgeScreenPosition2, f2EdgeScreenPosition0);
        vEdgeTessellationFactors.z = g_vTessellationFactor.w * distance(f2EdgeScreenPosition0, f2EdgeScreenPosition1);
        vEdgeTessellationFactors.w = 0.33 * (vEdgeTessellationFactors.x + vEdgeTessellationFactors.y + vEdgeTessellationFactors.z);
    }

    if (DENSITY_BASED_TESSELLATION)
    {
        vEdgeTessellationFactors *= g_DensityBuffer[PatchID].yzxw;
    }

    O.Edges[0] = vEdgeTessellationFactors.x;
    O.Edges[1] = vEdgeTessellationFactors.y;
    O.Edges[2] = vEdgeTessellationFactors.z;
    O.Inside = vEdgeTessellationFactors.w;

    if (FRUSTUM_CULLING_OPTIMIZATION)
    {
        bool bViewFrustumCull = ViewFrustumCull(p[0].vWorldPos, p[1].vWorldPos, p[2].vWorldPos, g_vFrustumPlaneEquation, g_vDetailTessellationHeightScale.x);
        if (bViewFrustumCull)
        {
            O.Edges[0] = 0.0;
            O.Edges[1] = 0.0;
            O.Edges[2] = 0.0;
            O.Inside = 0.0;
        }
    }

    return O;
}

void main()
{
    oWorldPos[gl_InvocationID] = vWorldPos[gl_InvocationID];
    oNormal[gl_InvocationID] = vNormal[gl_InvocationID];
    oTexCoord[gl_InvocationID] = texCoord[gl_InvocationID];
    oLightTS[gl_InvocationID] = vLightTS[gl_InvocationID];

    if (gl_InvocationID == 0)
    {
        VS_OUTPUT_HS_INPUT p[3];
        for (int i = 0; i < 3; i++)
        {
            p[i].vWorldPos = vWorldPos[i];
            p[i].vNormal = vNormal[i];
            p[i].fVertexDistanceFactor = fVertexDistanceFactor[i];
            p[i].texCoord = texCoord[i];
            p[i].vLightTS = vLightTS[i];
        }

        HS_CONSTANT_DATA_OUTPUT O = ConstantsHS(p, uint(gl_PrimitiveID));

        gl_TessLevelOuter[0] = O.Edges[0];
        gl_TessLevelOuter[1] = O.Edges[1];
        gl_TessLevelOuter[2] = O.Edges[2];
        gl_TessLevelInner[0] = O.Inside;
    }
}
