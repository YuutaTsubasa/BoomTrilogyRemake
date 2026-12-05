#version 450

layout(location = 0) in vec2 position;
layout(location = 1) in vec2 uv;
layout(location = 2) in vec4 color;
layout(location = 0) out vec2 fragmentUv;
layout(location = 1) out vec4 fragmentColor;

layout(set = 1, binding = 0) uniform Screen
{
    vec4 size;
};

void main()
{
    fragmentUv = uv;
    fragmentColor = color;
    vec2 unit = position / size.xy;
    gl_Position = vec4(unit.x * 2.0 - 1.0, 1.0 - unit.y * 2.0, 0.0, 1.0);
}
