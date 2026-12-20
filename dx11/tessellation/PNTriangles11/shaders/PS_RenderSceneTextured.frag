#version 450

layout(set = 1, binding = 0) uniform sampler2D g_txDiffuse;

layout(location = 0) in vec2 f2TexCoord;
layout(location = 1) in vec4 f4Diffuse;

layout(location = 0) out vec4 oColor;

void main()
{
    oColor = texture(g_txDiffuse, f2TexCoord) * f4Diffuse;
}
