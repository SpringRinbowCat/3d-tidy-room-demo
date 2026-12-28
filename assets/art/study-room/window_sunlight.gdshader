shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
#include "res://assets/art/study-room/garden_wind.gdshaderinc"

uniform sampler2D foliage : source_color, filter_linear_mipmap, repeat_disable;

varying vec3 world_point;

void vertex() {
	world_point = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	// Trace back toward the left wall to project the four window panes onto the planks.
	float distance_to_window = world_point.x + 5.66;
	vec2 window_point = vec2(world_point.z - distance_to_window * 1.35,
		world_point.y + distance_to_window * 3.20);
	vec2 pane = window_point - vec2(-1.9, 3.05);
	vec2 offset = abs(pane);
	float frame = (1.0 - smoothstep(0.94, 1.30, offset.x)) * (1.0 - smoothstep(0.78, 1.20, offset.y));
	float crossbar = mix(0.64, 1.0, smoothstep(0.015, 0.25, offset.x) * smoothstep(0.025, 0.20, offset.y));

	vec2 foliage_uv = vec2(-pane.x / 2.40, -pane.y / 2.20) + 0.5;
	vec3 leaves = textureLod(foliage, canopy_uv(foliage_uv, TIME), 2.5).rgb;
	float brightness = dot(leaves, vec3(0.2126, 0.7152, 0.0722));
	float dapple = mix(0.10, 1.0, smoothstep(0.24, 0.68, brightness));
	ALBEDO = vec3(1.0, 0.89, 0.63);
	vec2 feather = smoothstep(vec2(0.0), vec2(0.13), min(UV, 1.0 - UV));
    ALPHA = feather.x * feather.y * frame * crossbar * dapple * 0.35;
}
