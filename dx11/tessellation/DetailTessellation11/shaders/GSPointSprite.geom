#version 450
#extension GL_GOOGLE_include_directive : require

#include "shader_include.glsl"

const float FIXED_VERTEX_RADIUS = 5.0;

layout(points) in;
layout(triangle_strip, max_vertices = 4) out;

layout(location = 0) in vec4 WSPos[];

layout(location = 0) out vec2 Tex;

void main()
{
    const vec3 g_positions[4] = vec3[4](vec3(-1.0, 1.0, 0.0), vec3(1.0, 1.0, 0.0), vec3(-1.0, -1.0, 0.0), vec3(1.0, -1.0, 0.0));
    const vec2 g_texcoords[4] = vec2[4](vec2(0.0, 1.0), vec2(1.0, 1.0), vec2(0.0, 0.0), vec2(1.0, 0.0));

    for (int i = 0; i < 4; ++i)
    {
        vec3 position = g_positions[i] * FIXED_VERTEX_RADIUS;
        position = position * mat3(g_mInvView) + WSPos[0].xyz;
        gl_Position = vec4(position, 1.0) * g_mViewProjection;

        Tex = g_texcoords[i];

        EmitVertex();
    }
    EndPrimitive();
}
