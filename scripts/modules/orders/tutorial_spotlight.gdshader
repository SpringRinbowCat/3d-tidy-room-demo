shader_type canvas_item;

uniform vec2 viewport_size;
uniform vec2 focus_point;
uniform float focus_radius;
uniform float horizontal_scale = 1.0;

void fragment() {
	vec2 delta = UV * viewport_size - focus_point;
	delta.x /= horizontal_scale;
	float distance_px = length(delta);
	float gradient = length(vec2(delta.x / horizontal_scale, delta.y)) / max(distance_px, 0.001);
	float edge = (distance_px - focus_radius) / max(gradient, 0.001);
	float shade = smoothstep(-1.0, 1.0, edge) * 0.68;
	float rim = smoothstep(-1.0, 0.5, edge) * (1.0 - smoothstep(2.0, 3.5, edge));
	COLOR = mix(vec4(0.05, 0.08, 0.10, shade), vec4(1.0, 0.84, 0.49, 1.0), rim);
}
