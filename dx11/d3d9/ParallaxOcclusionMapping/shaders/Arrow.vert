// Ported from DXUTcamera.cpp (CDXUTDirectionWidget::StaticOnD3D9CreateDevice, effect string RenderWith1LightNoTextureVS, l.1138-1180)
#version 450

layout(set = 0, binding = 0, std140, row_major) uniform Arrow
{
    mat4 g_mWorldViewProjection;
    mat4 g_mWorld;
    vec4 g_MaterialDiffuseColor;
    vec4 g_LightDir;
    vec4 g_vPixelOffset;
};

layout(location = 0) in vec3 vPos;
layout(location = 1) in vec3 vNormal;

layout(location = 0) out vec4 Diffuse;

void main()
{
    // Transform the position from object space to homogeneous projection space
    gl_Position = vec4(vPos, 1.0) * g_mWorldViewProjection;
    gl_Position.xy += g_vPixelOffset.xy * gl_Position.w;

    // Transform the normal from object space to world space
    vec3 vNormalWorldSpace = normalize(vNormal * mat3(g_mWorld));

    // Compute simple directional lighting equation
    Diffuse.rgb = g_MaterialDiffuseColor.xyz * max(0.0, dot(vNormalWorldSpace, g_LightDir.xyz));
    Diffuse.a = 1.0;
}
