#version 450
layout(location = 0) in vec3 position;
layout(location = 1) in vec3 normal;
layout(location = 2) in vec2 uv;
layout(set = 1, binding = 0) uniform Transform {
    mat4 viewProjection;
    mat4 model;
    mat4 normalMatrix;
};
layout(location = 0) out vec3 worldNormal;
layout(location = 1) out vec2 texcoord;
layout(location = 2) out vec3 worldPosition;
void main() {
    vec4 world = model * vec4(position, 1.0);
    worldPosition = world.xyz;
    worldNormal = mat3(normalMatrix) * normal;
    texcoord = uv;
    gl_Position = viewProjection * world;
}
