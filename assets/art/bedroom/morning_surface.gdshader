shader_type spatial;

#include "res://assets/art/study-room/craft.gdshaderinc"

uniform vec4 tint : source_color;
uniform int finish;
uniform sampler2D foliage : source_color, filter_linear_mipmap, repeat_disable;
uniform vec3 window_center = vec3(-5.66, 3.05, -1.9);
uniform vec2 pane_slope = vec2(0.395, 0.395);

varying vec3 room_point;
varying vec3 room_normal;
varying vec3 local_point;
varying float sunlight;

void vertex() {
    room_point = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    room_normal = MODEL_NORMAL_MATRIX * NORMAL;
    local_point = VERTEX;
}

// Back-project each surface to the two window dividers. Diffuse the pattern
// with distance, so mullions and leaves soften towards the middle of the room.
float window_light(vec3 point) {
    vec3 ray = point - window_center;
    float low = 1.0 - smoothstep(0.0, 1.65, point.y);
    vec2 slope = mix(pane_slope, vec2(1.46, 1.24), low);
    vec2 pane = ray.zy + ray.x * vec2(-slope.x, slope.y);
    pane *= mix(vec2(1.0), vec2(0.84, 0.63), low);
    vec2 dist = abs(pane);
    float blur = 0.12 + ray.x * 0.065;
    vec2 frame = 1.0 - smoothstep(vec2(1.08, 1.02) - blur, vec2(1.08, 1.02) + blur, dist);
    vec2 glass = smoothstep(vec2(0.015), vec2(0.09 + blur), dist);
    vec2 uv = vec2(-pane.x, -pane.y) * 0.415 + 0.5;
    vec3 leaf = textureLod(foliage, uv, 2.95 + 0.16 * ray.x).rgb;
    float dapples = smoothstep(0.26, 0.71, dot(leaf, vec3(0.21, 0.72, 0.07)));
    return frame.x * frame.y * mix(0.48, 1.0, glass.x * glass.y) * mix(0.14, 1.0, dapples);
}

float hash(vec2 p) {
    vec3 v = fract(p.xyx * vec3(0.1031, 0.1030, 0.0973));
    v += dot(v, v.yzx + 33.33);
    return fract((v.x + v.y) * v.z);
}

float grain(vec2 p) {
    vec2 cell = floor(p);
    vec2 f = smoothstep(vec2(0.0), vec2(1.0), fract(p));
    return mix(mix(hash(cell), hash(cell + vec2(1, 0)), f.x),
               mix(hash(cell + vec2(0, 1)), hash(cell + vec2(1, 1)), f.x), f.y) - 0.5;
}

void fragment() {
    vec3 n = normalize(room_normal);
    vec2 uv = vec2(room_point.x + abs(n.x) * room_point.z, room_point.z * abs(n.y) + room_point.y);
    float texture_tone;
    if (finish == 1) {
        float bend = grain(uv * vec2(0.47, 2.5));
        texture_tone = 0.03 * bend + 0.023 * grain(uv * vec2(0.9, 24.0) + bend * 1.6);
    } else {
        texture_tone = 0.028 * grain(uv * 42.0) + 0.032 * grain(uv * 3.3);
    }
    if (finish == 3) {
        // Shallow quilting between the stitched rows of the existing cover.
        vec2 seam = abs(fract(local_point.xz / vec2(0.94, 0.96) + 0.5) - 0.5);
        float loft = min(seam.x, seam.y);
        texture_tone += n.y * (0.045 * smoothstep(0.0, 0.40, loft) - 0.05 * (1.0 - smoothstep(0.0, 0.08, loft)));
    }
    // Softer bounce near the skirting and the joint between the two walls.
    vec2 wall_gap = max(room_point.xz - vec2(-5.74, -4.40), vec2(0.0));
    float depth = min(wall_gap.x, wall_gap.y);
    float corner = 1.0 - smoothstep(0.0, 0.95, max(wall_gap.x, wall_gap.y));
    float seam = 1.0 - smoothstep(0.0, 0.54, max(depth, room_point.y));
    float bounce = 1.0 - 0.21 * corner - 0.24 * seam;
    vec3 offset = (room_point - window_center) * vec3(0.21, 0.45, 0.36);
    float sky = max(0.0, 1.0 - dot(offset, offset) * 0.54);
    ALBEDO = surface_color(tint.rgb, finish, room_point, local_point, n) * (bounce + texture_tone + sky * vec3(0.13, 0.105, 0.065));
    ROUGHNESS = finish == 1 ? 0.68 : 0.95;
    sunlight = window_light(room_point) * smoothstep(0.25, 0.85, n.y);
}

void light() {
    float diffuse = max(dot(NORMAL, LIGHT), 0.0);
    vec3 energy = LIGHT_COLOR * (diffuse * ATTENUATION / PI);
    // Only modulate the sun, preserving the ambient, bounce and bedside light.
    if (LIGHT_IS_DIRECTIONAL && (INV_VIEW_MATRIX * vec4(LIGHT, 0.0)).x < 0.0) {
        energy *= vec3(0.64) + sunlight * vec3(1.53, 1.23, 0.66);
    }
    DIFFUSE_LIGHT += energy;
}
