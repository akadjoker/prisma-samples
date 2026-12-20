// Ported from DirectX SDK Samples Scene.fx (Direct3D 9, MIT, Microsoft): RenderEnvMapSceneVS
#version 450

layout(set = 0, binding = 0, std140, row_major) uniform SceneData
{
    mat4 g_mWorldView;
    mat4 g_mProj;
    mat4 g_mRevView;
    vec4 g_vPixelOffset;    // xy: the Direct3D 9 half pixel, (1 / width, -1 / height) in clip space units per w
};

layout(location = 0) in vec3 inPosition;
layout(location = 1) in vec3 inNormal;
layout(location = 2) in vec2 inTex;

layout(location = 0) out vec3 oTex;
layout(location = 1) out vec3 oNormal;
layout(location = 2) out vec3 oViewPos;

void main()
{
    vec4 Pos = vec4(inPosition, 1.0);

    oViewPos = (Pos * g_mWorldView).xyz;
    gl_Position = vec4(oViewPos, 1.0) * g_mProj;
    gl_Position.xy += g_vPixelOffset.xy * gl_Position.w;
    oNormal = normalize(inNormal * mat3(g_mWorldView));
    // Diffuse is computed by the original and not used by the pixel shader (the multiplication is commented out there)
    oTex = 2.0 * dot(-oViewPos, oNormal) * oNormal + oViewPos;
    oTex = oTex * mat3(g_mRevView);
}
