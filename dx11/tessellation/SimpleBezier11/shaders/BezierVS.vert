#version 450

// BezierVS (SimpleBezier11.hlsl): passes the control points straight through to the hull shader.

layout(location = 0) in vec3 vPosition;

layout(location = 0) out vec3 vControlPoint;

void main()
{
    vControlPoint = vPosition;
}
