#version 450
#extension GL_GOOGLE_include_directive : require

#include "shader_include.glsl"

layout(set = 1, binding = 0) uniform sampler2D g_baseTexture;

layout(location = 0) in vec2 Tex;

layout(location = 0) out vec4 oColor;

void main()
{
    vec4 vColor = texture(g_baseTexture, Tex).wwww;

    if (vColor.a - 1.0 / 255.0 < 0.0)
    {
        discard;
    }

    oColor = vColor;
}
