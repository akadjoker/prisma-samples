// Ported from DirectX SDK Samples OIT11 SceneVS.hlsl (MIT, Microsoft)
#version 450

layout(set = 0, binding = 0, std140, row_major) uniform cbPerObject
{
    mat4 g_mWorldViewProjection;
};

layout(location = 0) in vec4 pos;
layout(location = 1) in vec4 color;

layout(location = 0) out vec4 vColor;

void main()
{
    vColor = color;
    gl_Position = pos * g_mWorldViewProjection;
}
