// Ported from DirectX SDK Samples PP_ColorBloomH.fx (Direct3D 9, MIT, Microsoft): PostProcessPS (bloom blur, horizontal, 13 taps; the kernel is in g_TexelKernel)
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

layout(set = 1, binding = 1) uniform sampler2D g_samSrcColor;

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

const int g_cKernelSize = 13;

const float BlurWeights[g_cKernelSize] = float[g_cKernelSize](
    0.002216,
    0.008764,
    0.026995,
    0.064759,
    0.120985,
    0.176033,
    0.199471,
    0.176033,
    0.120985,
    0.064759,
    0.026995,
    0.008764,
    0.002216
);

#define BloomScale g_vParam0.x     // Parameter0 of the technique, default 1.5

void main()
{
    vec4 Color = vec4(0.0);

    for (int i = 0; i < g_cKernelSize; i++)
    {
        Color += tex2D(g_samSrcColor, Tex + g_TexelKernel[i].xy) * BlurWeights[i];
    }

    oColor = Color * BloomScale;
}
