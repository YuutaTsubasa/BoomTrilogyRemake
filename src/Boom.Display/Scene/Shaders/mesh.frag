#version 450
layout(location = 0) in vec3 worldNormal;
layout(location = 1) in vec2 texcoord;
layout(location = 2) in vec3 worldPosition;
layout(location = 3) in vec4 tint;
layout(set = 2, binding = 0) uniform sampler2D diffuse;
struct DirectionalLight {
    vec4 direction;
    vec4 color;
};
layout(set = 3, binding = 0) uniform Surface {
    vec4 uvTransform;
    vec4 material;
    vec4 materialTint;
    vec4 ambient;
    DirectionalLight directions[4];
    vec4 fogColor;
    vec4 eye;
};
layout(location = 0) out vec4 color;
const float MASK_ROUNDING = 0.0000005;
const float SRGB_LINEAR_LIMIT = 0.0031308;
const float SRGB_ENCODED_LIMIT = 0.04045;
const float SRGB_LINEAR_SCALE = 12.92;
const float SRGB_OFFSET = 0.055;
const float SRGB_SCALE = 1.055;
const float SRGB_EXPONENT = 2.4;
vec3 directionalContribution(vec3 normal, DirectionalLight source) {
    return source.color.rgb * max(dot(normal, -source.direction.xyz), 0.0);
}
vec3 toLinear(vec3 color) {
    return mix(color / SRGB_LINEAR_SCALE, pow((color + SRGB_OFFSET) / SRGB_SCALE, vec3(SRGB_EXPONENT)),
        greaterThan(color, vec3(SRGB_ENCODED_LIMIT)));
}
vec3 toSrgb(vec3 color) {
    return mix(color * SRGB_LINEAR_SCALE, SRGB_SCALE * pow(max(color, vec3(0.0)), vec3(1.0 / SRGB_EXPONENT)) - SRGB_OFFSET,
        greaterThan(color, vec3(SRGB_LINEAR_LIMIT)));
}
void main() {
    vec4 sampled = texture(diffuse, texcoord * uvTransform.xy + uvTransform.zw);
    vec4 texel = sampled * materialTint * tint;
    float alpha = clamp(texel.a, 0.0, 1.0);
    float cutoff = material.x;
    if (cutoff > 1.0 || alpha < cutoff * (1.0 - MASK_ROUNDING))
        discard;
    vec3 n = normalize(worldNormal);
    vec3 contribution = ambient.rgb + directionalContribution(n, directions[0]) + directionalContribution(n, directions[1])
        + directionalContribution(n, directions[2]) + directionalContribution(n, directions[3]);
    vec3 light = mix(vec3(1.0), contribution, material.y);
    vec3 lit = material.w < 0.5 ? texel.rgb * light : toSrgb(toLinear(sampled.rgb) * materialTint.rgb * tint.rgb * light);
    float distanceToEye = length(worldPosition - eye.xyz);
    float fog = clamp((distanceToEye - fogColor.a) / max(eye.w - fogColor.a, 1.0), 0.0, 1.0) * material.y;
    color = vec4(mix(lit, fogColor.rgb, fog), material.z < 0.5 ? 1.0 : alpha);
}
