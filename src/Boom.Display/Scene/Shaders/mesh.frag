#version 450
layout(location = 0) in vec3 worldNormal;
layout(location = 1) in vec2 texcoord;
layout(location = 2) in vec3 worldPosition;
layout(location = 3) in vec4 tint;
layout(set = 2, binding = 0) uniform sampler2D diffuse;
layout(set = 3, binding = 0) uniform Surface {
    vec4 uvTransform;
    vec4 material;
    vec4 materialTint;
    vec4 ambient;
    vec4 sunDirection;
    vec4 sunColor;
    vec4 fogColor;
    vec4 eye;
};
layout(location = 0) out vec4 color;
const float MASK_ROUNDING = 0.0000005;
void main() {
    vec4 texel = texture(diffuse, texcoord * uvTransform.xy + uvTransform.zw) * materialTint * tint;
    float alpha = clamp(texel.a, 0.0, 1.0);
    float cutoff = material.x;
    if (cutoff > 1.0 || alpha < cutoff * (1.0 - MASK_ROUNDING))
        discard;
    vec3 n = normalize(worldNormal);
    float sun = max(dot(n, -sunDirection.xyz), 0.0);
    vec3 light = mix(vec3(1.0), ambient.rgb + sunColor.rgb * sun, material.y);
    vec3 lit = texel.rgb * light;
    float distanceToEye = length(worldPosition - eye.xyz);
    float fog = clamp((distanceToEye - fogColor.a) / max(eye.w - fogColor.a, 1.0), 0.0, 1.0) * material.y;
    color = vec4(mix(lit, fogColor.rgb, fog), material.z < 0.5 ? 1.0 : alpha);
}
