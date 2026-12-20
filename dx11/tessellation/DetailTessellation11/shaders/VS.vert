#version 450
#extension GL_GOOGLE_include_directive : require

#include "shader_include.glsl"

layout(constant_id = 1) const bool DISTANCE_ADAPTIVE_TESSELLATION = false;

layout(location = 0) in vec3 inPositionOS;
layout(location = 1) in vec2 inTexCoord;
layout(location = 2) in vec3 vInNormalOS;
layout(location = 3) in vec3 vInBinormalOS;
layout(location = 4) in vec3 vInTangentOS;

layout(location = 0) out vec3 oWorldPos;
layout(location = 1) out vec3 oNormal;
layout(location = 2) out float oVertexDistanceFactor;
layout(location = 3) out vec2 oTexCoord;
layout(location = 4) out vec3 oLightTS;

void main()
{
    vec4 vPositionWS = vec4(inPositionOS.xyz, 0.0) * g_mWorld;

    vec3 vLightWS = g_LightPosition.xyz - vPositionWS.xyz;
    vLightWS.z = -vLightWS.z;

    oTexCoord = inTexCoord * g_fBaseTextureRepeat.x;

    vec3 vNormalWS = vInNormalOS * mat3(g_mWorld);
    vec3 vTangentWS = vInTangentOS * mat3(g_mWorld);
    vec3 vBinormalWS = vInBinormalOS * mat3(g_mWorld);

    vNormalWS = normalize(vNormalWS);
    vTangentWS = normalize(vTangentWS);
    vBinormalWS = normalize(vBinormalWS);

    oNormal = vNormalWS;

    mat3 mWorldToTangent = mat3(vTangentWS, vBinormalWS, vNormalWS);

    oLightTS = vLightWS * mWorldToTangent;

    oWorldPos = vec3(vPositionWS.xyz);

    oVertexDistanceFactor = 0.0;
    if (DISTANCE_ADAPTIVE_TESSELLATION)
    {
        const float fMinDistance = 20.0;
        const float fMaxDistance = 250.0;

        float fDistance = distance(vPositionWS.xyz, g_vEye.xyz);
        oVertexDistanceFactor = 1.0 - clamp(((fDistance - fMinDistance) / (fMaxDistance - fMinDistance)), 0.0, 1.0 - g_vTessellationFactor.z / g_vTessellationFactor.x);
    }
}
