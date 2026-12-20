#version 450
#extension GL_GOOGLE_include_directive : require

#include "PNTriangles11.glsl"

layout(location = 0) in vec3 f3Position;
layout(location = 1) in vec3 f3Normal;
layout(location = 2) in vec2 f2TexCoord;

layout(location = 0) out vec2 oTexCoord;
layout(location = 1) out vec4 oDiffuse;

void main()
{
    vec3 f3NormalWorldSpace;

    gl_Position = vec4(f3Position, 1.0) * g_f4x4WorldViewProjection;

    f3NormalWorldSpace = normalize(f3Normal * mat3(g_f4x4World));

    oDiffuse.rgb = (g_f4MaterialDiffuseColor * g_f4LightDiffuse * max(0.0, dot(f3NormalWorldSpace, g_f4LightDir.xyz)) + g_f4MaterialAmbientColor).rgb;
    oDiffuse.a = 1.0;

    oTexCoord = f2TexCoord;
}
