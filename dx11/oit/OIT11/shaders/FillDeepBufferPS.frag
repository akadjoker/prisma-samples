// Ported from DirectX SDK Samples OIT11 OIT_PS.hlsl, FillDeepBufferPS (MIT, Microsoft)
#version 450

layout(set = 0, binding = 1, std140) uniform CB
{
    uvec4 g_param;
};

layout(set = 2, binding = 0, std430) buffer FragmentCountBlock
{
    uint fragmentCount[];
};
layout(set = 2, binding = 1, std430) writeonly buffer DeepBufferDepthBlock
{
    float deepBufferDepth[];
};
layout(set = 2, binding = 2, std430) writeonly buffer DeepBufferColorBlock
{
    uint deepBufferColor[];
};
layout(set = 2, binding = 3, std430) readonly buffer PrefixSumBlock
{
    uint prefixSum[];
};

layout(location = 0) in vec4 vColor;

void main()
{
    uint g_nFrameWidth = g_param.x;
    uint x = uint(gl_FragCoord.x);
    uint y = uint(gl_FragCoord.y);

    // Atomically allocate space in the deep buffer
    uint fc = atomicAdd(fragmentCount[y * g_nFrameWidth + x], 1u);

    uint nPrefixSumPos = y * g_nFrameWidth + x;
    uint nDeepBufferPos;
    if (nPrefixSumPos == 0u)
        nDeepBufferPos = fc;
    else
        nDeepBufferPos = prefixSum[nPrefixSumPos - 1u] + fc;

    // Store fragment data into the allocated space
    deepBufferDepth[nDeepBufferPos] = gl_FragCoord.z;

    // RWBuffer<uint4> with R8G8B8A8_UINT: the four components are converted to uint (truncated) and packed
    uvec4 c = uvec4(clamp(vColor, 0.0, 1.0) * 255.0);
    deepBufferColor[nDeepBufferPos] = c.r | (c.g << 8) | (c.b << 16) | (c.a << 24);
}
