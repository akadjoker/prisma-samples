#version 450

layout(set = 1, binding = 0) uniform sampler2D uFrameBuffer;

layout(location = 0) out vec4 oColor;

void main()
{
    oColor = texelFetch(uFrameBuffer, ivec2(gl_FragCoord.xy), 0);
}
