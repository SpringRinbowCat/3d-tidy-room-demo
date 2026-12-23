shader_type canvas_item;

uniform bool inspecting = false;

void fragment() {
    float body = texture(TEXTURE, UV).a;
    float edge = 0.0;
    float halo = 0.0;
    for (int i = 0; i < 12; i++) {
        float a = float(i) * TAU / 12.0;
        vec2 delta = vec2(cos(a), sin(a)) * TEXTURE_PIXEL_SIZE;
        edge = max(edge, texture(TEXTURE, UV + delta * 3.2).a);
        halo = max(halo, texture(TEXTURE, UV + delta * 6.2).a);
    }
    float pulse = inspecting ? 1.0 : 0.5 + 0.5 * cos(TIME * 5.0);
    vec3 gold = mix(vec3(1.0, 0.56, 0.02), vec3(1.0, 1.0, 0.65), edge);
    COLOR = vec4(gold, pulse * mix(max(edge, halo * 0.74), 0.17, body));
}
