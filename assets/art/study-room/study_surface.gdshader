shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://assets/art/study-room/craft.gdshaderinc"

uniform vec4 tint : source_color;
uniform int finish;

varying vec3 world_point;
varying vec3 world_normal;
varying vec3 local_point;

float noise_hash(vec2 point) {
	vec3 hashed = fract(vec3(point.xyx) * vec3(0.1031, 0.1030, 0.0973));
	hashed += dot(hashed, hashed.yzx + 33.33);
	return fract((hashed.x + hashed.y) * hashed.z);
}

float grain_noise(vec2 point) {
	vec2 cell = floor(point);
	vec2 blend = fract(point);
	blend = blend * blend * (3.0 - 2.0 * blend);
	return mix(
		mix(noise_hash(cell), noise_hash(cell + vec2(1.0, 0.0)), blend.x),
		mix(noise_hash(cell + vec2(0.0, 1.0)), noise_hash(cell + vec2(1.0)), blend.x), blend.y);
}

void vertex() {
	local_point = VERTEX;
	world_normal = MODEL_NORMAL_MATRIX * NORMAL;
	world_point = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 wood = vec2(world_point.x, world_point.z + world_point.y * 0.81);
	float tone;
	if (finish == 1) {
		float bend = grain_noise(wood * vec2(0.43, 2.5));
		float strands = grain_noise(vec2(wood.x * 1.8, wood.y * 21.0 + bend * 2.4));
		tone = (bend - 0.5) * 0.07 + (strands - 0.5) * 0.07;
	} else {
		vec2 surface = vec2(world_point.x + world_point.z, world_point.y + world_point.z);
		float fine = grain_noise(surface * 45.0);
		float coarse = grain_noise(surface * 2.5);
		tone = (fine - 0.5) * 0.035 + (coarse - 0.5) * 0.035;
	}

	vec2 wall = max(world_point.xz - vec2(-5.75, -4.4),vec2(0.0));
    float corner = 1.0 - smoothstep(0.0, .92, max(wall.x, wall.y));
    float base = 1.0 - smoothstep(0.0, .48, max(min(wall.x, wall.y),world_point.y));
    vec3 light = (world_point - vec3(-5.66,3.05,-1.9))*vec3(.19,.37,.36);
    float sky = max(0.0, 1.0 - dot(light,light)*.65);
    ALBEDO = surface_color(tint.rgb, finish, world_point, local_point, normalize(world_normal))
        * (1.0 + tone - .22 * corner - .24 * base + sky * vec3(.18,.16,.10));
	ROUGHNESS = finish == 1 ? 0.62 : 0.91;
	SPECULAR = 0.24;
}
