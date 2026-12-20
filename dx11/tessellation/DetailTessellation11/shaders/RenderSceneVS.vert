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
layout(location = 2) out vec3 oViewTS;
layout(location = 3) out vec2 oParallaxOffsetTS;
layout(location = 4) out vec3 oNormalWS;
layout(location = 5) out vec3 oViewWS;

void main()
{
    gl_Position = vec4(inPositionOS.xyz, 1.0) * g_mWorldViewProjection;

    oTexCoord = inTexCoord * g_fBaseTextureRepeat.x;

    vec3 vNormalWS = vInNormalOS * mat3(g_mWorld);
    vec3 vBinormalWS = vInBinormalOS * mat3(g_mWorld);
    vec3 vTangentWS = vInTangentOS * mat3(g_mWorld);

    oNormalWS = vNormalWS;

    vNormalWS = normalize(vNormalWS);
    vBinormalWS = normalize(vBinormalWS);
    vTangentWS = normalize(vTangentWS);

    vec4 vPositionWS = vec4(inPositionOS, 0.0) * g_mWorld;

    vec3 vViewWS = g_vEye.xyz - vPositionWS.xyz;
    oViewWS = vViewWS;

    vec3 vLightWS = g_LightPosition.xyz - vPositionWS.xyz;
    vLightWS.z = -vLightWS.z;

    mat3 mWorldToTangent = mat3(vTangentWS, vBinormalWS, vNormalWS);

    oLightTS = vLightWS * mWorldToTangent;
    oViewTS = vViewWS * mWorldToTangent;

    vec2 vParallaxDirection = normalize(oViewTS.xy);

    float fLength = length(oViewTS);
    float fParallaxLength = sqrt(fLength * fLength - oViewTS.z * oViewTS.z) / oViewTS.z;

    oParallaxOffsetTS = vParallaxDirection * fParallaxLength;

    oParallaxOffsetTS *= g_fPOMHeightMapScale.x;
}
