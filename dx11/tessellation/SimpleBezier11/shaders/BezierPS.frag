#version 450

// BezierPS (SimpleBezier11.hlsl): simple N dot L lighting.

layout(set = 0, binding = 0, std140) uniform cbPerFrame
{
    mat4 g_mViewProjection;
    vec3 g_vCameraPosWorld;
    float g_fTessellationFactor;
};

layout(location = 0) in vec3 vWorldPos;
layout(location = 1) in vec3 vNormal;

layout(location = 0) out vec4 oColor;

void main()
{
    vec3 N = normalize(vNormal);
    vec3 L = normalize(vWorldPos - g_vCameraPosWorld);
    oColor = abs(dot(N, L)) * vec4(1.0, 0.0, 0.0, 1.0);
}
