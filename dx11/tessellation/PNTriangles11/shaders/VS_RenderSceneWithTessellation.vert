#version 450
#extension GL_GOOGLE_include_directive : require

#include "PNTriangles11.glsl"

layout(location = 0) in vec3 f3Position;
layout(location = 1) in vec3 f3Normal;
layout(location = 2) in vec2 f2TexCoord;

layout(location = 0) out vec3 oPosition;
layout(location = 1) out vec3 oNormal;
layout(location = 2) out vec2 oTexCoord;

void main()
{
    oPosition = f3Position * mat3(g_f4x4World);

    oNormal = normalize(f3Normal * mat3(g_f4x4World));

    oTexCoord = f2TexCoord;
}
