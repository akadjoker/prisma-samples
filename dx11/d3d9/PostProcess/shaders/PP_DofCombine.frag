// Ported from DirectX SDK Samples PP_DofCombine.fx (Direct3D 9, MIT, Microsoft): DofCombine
#version 450

layout(set = 0, binding = 0, std140) uniform PostProcessData
{
    vec4 g_vQuad;               // left, top, right and bottom of the quad in pixels (Direct3D 9 coordinates, -0.5 included)
    vec4 g_vExtent;             // x tu and y tv of the far corner (the extent of the source), z depth of the quad, w unused
    vec4 g_vSize;               // x width, y height of the render target, zw the half pixel of Direct3D 9 in clip space: (1 / width, -1 / height)
    vec4 g_vParam0;             // the first changeable parameter of the effect
    vec4 g_vParam1;             // the second changeable parameter of the effect
    vec4 g_TexelKernel[16];     // the kernel of the effect in texel units (xy): the pixel kernel divided by the size of the render target
};

layout(set = 1, binding = 0) uniform sampler2D g_samSceneColor;
layout(set = 1, binding = 1) uniform sampler2D g_samSrcColor;
layout(set = 1, binding = 3) uniform sampler2D g_samSrcPosition;

layout(location = 0) in vec2 Tex;
layout(location = 1) in vec2 Tex2;

layout(location = 0) out vec4 oColor;

// tex2D of Direct3D 9: the v axis of a texture runs from the top row down. The render targets of prisma are stored with v = 0 at the bottom, so the sampler
// is read with the flipped v; with it the shader code below is the code of the effect file.
vec4 tex2D(sampler2D s, vec2 uv)
{
    return texture(s, vec2(uv.x, 1.0 - uv.y));
}

float saturate(float x)
{
    return clamp(x, 0.0, 1.0);
}

#define FocalPlane g_vParam0       // Parameter0 of the technique, default (0, 0, 0.2, -0.6)

void main()
{
    vec3 ColorOrig = tex2D(g_samSceneColor, Tex2).rgb;

    vec3 ColorBlur = tex2D(g_samSrcColor, Tex).rgb;

    float Blur = dot(tex2D(g_samSrcPosition, Tex), FocalPlane);

    oColor = vec4(mix(ColorOrig, ColorBlur, saturate(abs(Blur))), 1.0);
}
