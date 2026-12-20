// Ported from DirectX SDK Samples Scene.fx (Direct3D 9, MIT, Microsoft): RenderSkyBoxPS (the technique RenderSkyBox, one pass with three render targets)
#version 450

layout(set = 1, binding = 0) uniform samplerCube g_samSkyBox;

layout(location = 0) in vec3 Tex;
layout(location = 1) in vec3 ViewPos;

layout(location = 0) out vec4 oColor;
layout(location = 1) out vec4 oNormal;
layout(location = 2) out vec4 oPos;

void main()
{
    oColor = texture(g_samSkyBox, Tex);
    oNormal = vec4(0.0, 0.0, -1.0, 1.0);
    oPos = vec4(ViewPos, 1.0);
}
