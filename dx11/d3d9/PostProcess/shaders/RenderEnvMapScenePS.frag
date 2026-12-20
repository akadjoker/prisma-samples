// Ported from DirectX SDK Samples Scene.fx (Direct3D 9, MIT, Microsoft): RenderEnvMapScenePS (the technique RenderEnvMapScene, one pass with three render targets)
#version 450

layout(set = 1, binding = 0) uniform samplerCube g_samEnvMap;

layout(location = 0) in vec3 Tex;
layout(location = 1) in vec3 Normal;
layout(location = 2) in vec3 Pos;

layout(location = 0) out vec4 oCol;
layout(location = 1) out vec4 oNormal;
layout(location = 2) out vec4 oPos;

void main()
{
    oCol = texture(g_samEnvMap, Tex);     // * Diffuse in the comment of the original
    oNormal = vec4(normalize(Normal), 1.0);
    oPos = vec4(Pos, 1.0);
}
