#version 450
layout(location = 0) flat out vec3 color;
void main() {
    const vec2 positions[3] = vec2[](vec2(-1, -1), vec2(3, -1), vec2(-1, 3));
    vec2 p = positions[gl_VertexIndex % 3];
    bool sloped = gl_VertexIndex < 3;
    gl_Position = vec4(p, sloped ? 0.5 + 0.125 * p.x : 0.5, 1);
    color = sloped ? vec3(1, 0, 0) : vec3(0, 1, 0);
}
