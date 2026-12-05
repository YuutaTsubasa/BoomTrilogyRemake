#version 450

layout(location = 0) in vec2 fragmentUv;
layout(location = 1) in vec4 fragmentColor;
layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform sampler2D atlas;

void main()
{
    outColor = texture(atlas, fragmentUv) * fragmentColor;
}
