shader_type spatial;

uniform vec4 albedo_color : source_color = vec4(1.0);
uniform sampler2D albedo_texture : source_color;

uniform float bands : hint_range(1.0, 8.0) = 3.0;
uniform float shadow_darkness : hint_range(0.0, 1.0) = 0.5;

void fragment() {
    vec3 base_color = albedo_color.rgb;

    // Multiply texture if assigned
    base_color *= texture(albedo_texture, UV).rgb;

    ALBEDO = base_color;
}

void light() {
    float ndotl = max(dot(NORMAL, LIGHT), 0.0);
    float stepped = floor(ndotl * bands) / bands;
    float lighting = mix(shadow_darkness, 1.0, stepped);

    DIFFUSE_LIGHT = ALBEDO * LIGHT_COLOR * lighting * ATTENUATION;
}