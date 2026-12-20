// Ported from DirectX SDK Samples PP_ColorBrightPass.fx (Direct3D 9, MIT, Microsoft): BrightPassFilter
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

#define Luminance g_vParam0.x      // Parameter0 of the technique, default 0.08
const float fMiddleGray = 0.18;
const float fWhiteCutoff = 0.8;

void main()
{
    vec3 ColorOut = tex2D(g_samSrcColor, Tex).rgb;

    ColorOut *= fMiddleGray / (Luminance + 0.001);
    ColorOut *= (1.0 + (ColorOut / (fWhiteCutoff * fWhiteCutoff)));
    ColorOut -= 5.0;
    ColorOut = max(ColorOut, 0.0);
    ColorOut /= (10.0 + ColorOut);

    oColor = vec4(ColorOut, 1.0);
}
