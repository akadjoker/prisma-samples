#version 450
#extension GL_GOOGLE_include_directive : require

#include "shader_include.glsl"
#include "shader_textures.glsl"

layout(triangles, fractional_odd_spacing, ccw) in;

struct HS_CONTROL_POINT_OUTPUT
{
    vec3 vWorldPos;
    vec3 vNormal;
    vec2 texCoord;
    vec3 vLightTS;
};

layout(location = 0) in vec3 vWorldPosIn[];
layout(location = 1) in vec3 vNormalIn[];
layout(location = 2) in vec2 texCoordIn[];
layout(location = 3) in vec3 vLightTSIn[];

layout(location = 0) out vec2 oTexCoord;
layout(location = 1) out vec3 oLightTS;

void main()
{
    HS_CONTROL_POINT_OUTPUT TrianglePatch[3];
    for (int i = 0; i < 3; i++)
    {
        TrianglePatch[i].vWorldPos = vWorldPosIn[i];
        TrianglePatch[i].vNormal = vNormalIn[i];
        TrianglePatch[i].texCoord = texCoordIn[i];
        TrianglePatch[i].vLightTS = vLightTSIn[i];
    }

    vec3 BarycentricCoordinates = gl_TessCoord;

    vec3 vWorldPos = BarycentricCoordinates.x * TrianglePatch[0].vWorldPos +
                     BarycentricCoordinates.y * TrianglePatch[1].vWorldPos +
                     BarycentricCoordinates.z * TrianglePatch[2].vWorldPos;

    vec3 vNormal = BarycentricCoordinates.x * TrianglePatch[0].vNormal +
                   BarycentricCoordinates.y * TrianglePatch[1].vNormal +
                   BarycentricCoordinates.z * TrianglePatch[2].vNormal;
    vNormal = normalize(vNormal);

    oTexCoord = BarycentricCoordinates.x * TrianglePatch[0].texCoord +
                BarycentricCoordinates.y * TrianglePatch[1].texCoord +
                BarycentricCoordinates.z * TrianglePatch[2].texCoord;
    vec3 vLightTS = BarycentricCoordinates.x * TrianglePatch[0].vLightTS +
                    BarycentricCoordinates.y * TrianglePatch[1].vLightTS +
                    BarycentricCoordinates.z * TrianglePatch[2].vLightTS;

    float fHeightMapMIPLevel = clamp((distance(vWorldPos, g_vEye.xyz) - 100.0) / 100.0, 0.0, 3.0);

    vec4 vNormalHeight = textureLod(g_nmhTexture, oTexCoord, fHeightMapMIPLevel);

    vWorldPos += vNormal * (g_vDetailTessellationHeightScale.x * (vNormalHeight.w - 1.0));

    gl_Position = vec4(vWorldPos.xyz, 1.0) * g_mViewProjection;

    oLightTS = vLightTS;
}
