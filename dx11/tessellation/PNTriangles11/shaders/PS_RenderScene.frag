#version 450

layout(location = 0) in vec2 f2TexCoord;
layout(location = 1) in vec4 f4Diffuse;

layout(location = 0) out vec4 oColor;

void main()
{
    oColor = f4Diffuse;
}
