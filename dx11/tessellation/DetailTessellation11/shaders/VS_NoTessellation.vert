#version 450
#extension GL_GOOGLE_include_directive : require

#include "shader_include.glsl"

layout(location = 0) in vec3 inPositionOS;
layout(location = 1) in vec2 inTexCoord;
layout(location = 2) in vec3 vInNormalOS;
layout(location = 3) in vec3 vInBinormalOS;
layout(location = 4) in vec3 vInTangentOS;

layout(location = 0) out vec2 oTexCoord;
layout(location = 1) out vec3 oLightTS;

void main()
{
    vec4 vPositionWS = vec4(inPositionOS.xyz, 0.0) * g_mWorld;

    vec3 vLightWS = g_LightPosition.xyz - vPositionWS.xyz;
    vLightWS.z = -vLightWS.z;

    oTexCoord = inTexCoord * g_fBaseTextureRepeat.x;

    vec3 vNormalWS = vInNormalOS * mat3(g_mWorld);
    vec3 vBinormalWS = vInBinormalOS * mat3(g_mWorld);
    vec3 vTangentWS = vInTangentOS * mat3(g_mWorld);

    vNormalWS = normalize(vNormalWS);
    vBinormalWS = normalize(vBinormalWS);
    vTangentWS = normalize(vTangentWS);

    mat3 mWorldToTangent = mat3(vTangentWS, vBinormalWS, vNormalWS);

    vec3 vLightTS = vLightWS.xyz * mWorldToTangent;

    oLightTS = vLightTS;

    gl_Position = vec4(inPositionOS.xyz, 1.0) * g_mWorldViewProjection;
}
