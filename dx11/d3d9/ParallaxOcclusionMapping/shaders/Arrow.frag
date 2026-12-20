// Ported from DXUTcamera.cpp (CDXUTDirectionWidget::StaticOnD3D9CreateDevice, effect string RenderWith1LightNoTexturePS, l.1181-1185)
#version 450

layout(location = 0) in vec4 Diffuse;
layout(location = 0) out vec4 outColor;

void main()
{
    outColor = Diffuse;
}
