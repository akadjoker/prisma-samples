// The quad of PerformPostProcess and of the last step of OnFrameRender (PPVERT of PostProcess.cpp: pre-transformed positions in pixels, rhw 1, and two sets of
// texture coordinates). The four vertices of the triangle strip are made here from the corners that the program computes with the code of the sample.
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

layout(location = 0) out vec2 Tex;
layout(location = 1) out vec2 Tex2;

void main()
{
    // the strip: 0 left top, 1 right top, 2 left bottom, 3 right bottom
    float cx = float(gl_VertexIndex & 1);
    float cy = float((gl_VertexIndex >> 1) & 1);

    float x = cx > 0.5 ? g_vQuad.z : g_vQuad.x;
    float y = cy > 0.5 ? g_vQuad.w : g_vQuad.y;
    Tex = vec2(cx * g_vExtent.x, cy * g_vExtent.y);
    Tex2 = vec2(cx, cy);

    // Direct3D 9 pre-transformed vertices: the pixel x sits at the coordinate x, the centre of the first pixel at 0; the quad runs from -0.5, which covers
    // the render target exactly. Back to clip space (y up), then the half pixel of the Direct3D 9 pixel centres, as in the vertex shaders of the other
    // Direct3D 9 samples.
    gl_Position = vec4(x / g_vSize.x * 2.0 - 1.0 + g_vSize.z, 1.0 - y / g_vSize.y * 2.0 + g_vSize.w, g_vExtent.z, 1.0);
}
