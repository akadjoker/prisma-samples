// Ported from DirectX SDK Samples OIT11 OIT_PS.hlsl, FragmentCountPS (MIT, Microsoft)
#version 450

layout(set = 0, binding = 1, std140) uniform CB
{
    uvec4 g_param;
};

layout(set = 2, binding = 0, std430) buffer FragmentCountBlock
{
    uint fragmentCount[];
};

layout(location = 0) in vec4 vColor;

void main()
{
    uint g_nFrameWidth = g_param.x;
    uint x = uint(gl_FragCoord.x);
    uint y = uint(gl_FragCoord.y);

    // Increments need to be done atomically
    atomicAdd(fragmentCount[y * g_nFrameWidth + x], 1u);
}
