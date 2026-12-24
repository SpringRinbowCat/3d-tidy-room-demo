shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, shadows_disabled;

uniform vec4 shade : source_color = vec4(0.18, 0.09, 0.06, 0.35);
uniform vec2 core = vec2(0.45, 0.45);

void fragment() {
    vec2 outside = max(abs(UV * 2.0 - 1.0) - core, vec2(0.0));
    float edge = length(outside / (1.0 - core));
    ALBEDO = shade.rgb;
    ALPHA = shade.a * pow(1.0 - smoothstep(0.0, 1.0, edge), 1.45);
}
