// Ported from DirectX SDK Samples Scene.fx (Direct3D 9, MIT, Microsoft): RenderSceneVS
#version 450

// Every uniform slot is global across the stages, so both stages declare the same block.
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

layout(location = 0) out vec4 Diffuse;
layout(location = 1) out vec2 oTex;
layout(location = 2) out vec3 oNormal;
layout(location = 3) out vec3 oViewPos;

const vec3 g_vLightDirView = vec3(0.0, 0.0, -1.0);

void main()
{
    // float4 Pos : POSITION from a float3 element: w is 1
    vec4 Pos = vec4(inPosition, 1.0);

    oViewPos = (Pos * g_mWorldView).xyz;
    gl_Position = vec4(oViewPos, 1.0) * g_mProj;
    // Direct3D 9 puts the pixel centres on the integer coordinates, Direct3D 10 and later half a pixel further: shift the whole picture by half a pixel
    gl_Position.xy += g_vPixelOffset.xy * gl_Position.w;
    oNormal = inNormal * mat3(g_mWorldView);
    // out float4 Diffuse : COLOR from a float: the value is repeated in the four components; the output colour registers of Direct3D 9 are clamped to 0..1
    Diffuse = vec4(clamp(dot(g_vLightDirView, oNormal), 0.0, 1.0));
    oTex = inTex;
}
