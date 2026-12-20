#version 450

layout(location = 0) in vec3 WSPos;

layout(location = 0) out vec4 oWSPos;

void main()
{
    oWSPos = vec4(WSPos, 1.0);
}
