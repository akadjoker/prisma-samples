#version 450
#extension GL_GOOGLE_include_directive : require

#include "shader_include.glsl"
#include "shader_textures.glsl"
#include "ComputeIllumination.glsl"

layout(location = 0) in vec2 texCoord;
layout(location = 1) in vec3 vLightTSIn;

layout(location = 0) out vec4 oColor;

void main()
{
    vec4 cResultColor = vec4(0.0, 0.0, 0.0, 1.0);
    vec3 vViewTS = vec3(0.0, 0.0, 0.0);

    vec3 vLightTS = normalize(vLightTSIn);

    cResultColor = ComputeIllumination(texCoord, vLightTS, vViewTS);

    oColor = cResultColor;
}
