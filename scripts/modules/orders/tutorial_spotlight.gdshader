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
	float rim = smoothstep(-0.5, 0.8, edge) * (1.0 - smoothstep(2.5, 4.0, edge));
	float glow = 1.0 - smoothstep(2.5, 10.0, edge);
	vec3 mask = mix(vec3(0.035, 0.105, 0.10), vec3(0.72, 0.39, 0.13), glow * 0.55);
	vec3 brass = mix(vec3(1.0, 0.93, 0.73), vec3(0.95, 0.64, 0.24), smoothstep(0.5, 3.0, edge));
	COLOR = mix(vec4(mask, shade), vec4(brass, 1.0), rim);
}
