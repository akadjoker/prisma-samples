#version 450

// SolidColorPS (SimpleBezier11.hlsl): solid green, for the wireframe.

layout(location = 0) out vec4 oColor;

void main()
{
    oColor = vec4(0.0, 1.0, 0.0, 1.0);
}
