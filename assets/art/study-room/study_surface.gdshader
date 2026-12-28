shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
#include "res://assets/art/study-room/garden_wind.gdshaderinc"

uniform vec4 tint : source_color;
uniform int finish : hint_enum("Plain:0,Wood:1,Plaster:2,Rug:4,Cane:6,Books:7,Walnut:8,Panel:9");
uniform sampler2D garden : source_color, filter_linear_mipmap, repeat_disable, hint_default_black;
uniform sampler2D wool : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D atelier : source_color, filter_linear_mipmap_anisotropic, repeat_disable;

// Each swatch has a small inset so filtering won't pick up the neighbouring tile.
vec3 swatch(vec2 quadrant, vec2 coord) {
    return texture(atelier, quadrant * 0.5 + 0.01 + clamp(coord, vec2(0.0), vec2(1.0)) * 0.48).rgb;
}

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

// Project the casement and tree canopy across the boards and rug.
float sun_patch(vec3 p) {
    vec3 r = p - vec3(-5.65, 3.05, -1.90);
    vec2 pane = r.zy + r.x * vec2(-1.28, 1.54);
    pane *= vec2(0.78, 0.82);
    vec2 edge = 1.0 - smoothstep(vec2(0.86,0.76), vec2(1.33,1.23), abs(pane));
    vec2 muntin = smoothstep(vec2(0.01), vec2(0.14), abs(pane));
    vec3 leaves = textureLod(garden, canopy_uv(0.5 - pane * 0.4, TIME), 2.2 + 0.4 * r.x).rgb;
    float sun = smoothstep(0.25, 0.71, dot(leaves, vec3(0.21,0.72,0.07)));
    return sun * edge.x * edge.y * (0.4 + 0.6 * muntin.x * muntin.y);
}

void fragment() {
    vec3 p = world_point;
    vec3 n = normalize(world_normal);
    vec2 plane = abs(n.y) > .6 ? p.xz : (abs(n.x) > .6 ? p.zy : p.xy);
    float grain = grain_noise(plane * 38.0) - 0.5;
    vec3 color = tint.rgb;
    float rough = 0.83;

    if (finish == 4) {
        vec3 yarn = texture(wool, local_point.xz / vec2(8.32,5.57) + 0.5).rgb;
        color = mix(tint.rgb, yarn, 0.87) + grain * 0.045;
        rough = 0.97;
    } else if (finish == 8 || finish == 1) {
        // Follow the board direction and stagger the grain and joints on each floor plank.
        vec2 wood = plane;
        if (p.y < 0.0 && n.y > 0.8) {
            float row = floor(p.z * 2.0);
            wood.x += 5.2 * noise_hash(vec2(row, 3.0));
            float joint = abs(fract(wood.x / 3.42) - 0.5);
            color *= 0.76 + 0.24 * smoothstep(0.0, 0.0045, joint);
        }
        vec2 map = abs(fract(wood / vec2(7.6,3.7) + vec2(0.24,0.44)) * 2.0 - 1.0);
        vec3 veneer = swatch(vec2(0,1),map);
        float figure = dot(veneer,vec3(0.25,0.60,0.15)) - (OUTPUT_IS_SRGB ? 0.36 : 0.14);
        float strength = finish == 8 ? 1.64 : 1.18;
        color *= 1.0 + strength * figure;
        color += 0.024 * grain;
        rough = clamp(0.57 - 0.65 * figure,0.35,0.8);
    } else if (finish == 6) {
        // Recessed woven panel inside the bentwood seat and back.
        vec2 uv = abs(n.y) > 0.7 ? local_point.xz / vec2(8.0,1.52) : local_point.xy / vec2(7.65,0.735);
        if (abs(n.y) < 0.7) uv.x *= 1.08;
        vec2 inset = abs(uv);
        float d = max(inset.x, inset.y);
        vec3 weave = swatch(vec2(1),uv + 0.5);
        color = mix(weave * 0.95, color, smoothstep(0.385,0.408,d));
        color *= 0.73 + 0.27 * smoothstep(0.0,0.035,abs(d-0.405));
    } else if (finish == 7) {
        float book = floor((p.x - 1.22 * local_point.x + 5.20) / 0.31);
        float shelf = floor((p.y - local_point.y) / 0.8 + 0.4);
        float start = mod(book * 2.0 + shelf * 3.0,8.0);
        float height = 0.40 + 0.09 * mod(book + shelf - 1.0, 3.0);
        vec2 uv = vec2((start + 0.95 + local_point.x * 7.7) / 9.0, 0.5 - local_point.y / height);
        vec3 binding = swatch(vec2(0),uv);
        color = mix(tint.rgb * 0.57, binding * 1.21, smoothstep(0.4,0.87,n.z));
        if (n.y > 0.95) color = vec3(0.60,0.48,0.31);
    } else if (finish == 9) {
        float edge = abs(abs(n.x) > 0.6 ? local_point.z : local_point.x);
        color *= 1.0 - 0.19 * smoothstep(0.25,0.29,edge);
        color += grain * 0.03;
    } else {
        color += grain * 0.045 + (grain_noise(plane * 3.0)-0.5) * 0.042;
    }

    vec2 wall = max(p.xz - vec2(-5.75, -4.4),vec2(0.0));
    float corner = 1.0 - smoothstep(0.0, 1.36, max(wall.x,wall.y));
    float base = 1.0 - smoothstep(0.0, .72, max(min(wall.x,wall.y),p.y));
    vec3 offset = (p - vec3(-5.66,3.05,-1.9))*vec3(.23,.40,.34);
    float sky = max(0.0, 1.0 - dot(offset,offset)*.65);
    vec3 light = vec3(1.0 - 0.34 * corner - 0.32 * base) + sky * vec3(.20,.18,.14);
    if (finish == 2 && n.z > 0.91 && p.z < -4.36) {
        // Indirect window light above the desk fades gradually across the plaster.
        vec2 uv = vec2(p.x * 0.125 + 0.62, 1.15 - p.y * 0.21);
        float bounce = textureLod(garden,uv,4.6).g;
        float spread = 1.0 - smoothstep(0.4, 3.5, abs(p.x + p.y * 0.8 - 0.72));
        light += vec3(0.20,0.16,0.12) * spread * (bounce + 0.10);
    }
    if (p.y < 0.1 && n.y > 0.6) {
        vec2 apron = max(abs(p.xz - vec2(-0.68,-3.12)) - vec2(1.72,0.4),vec2(0));
        light *= 0.71 + 0.29 * smoothstep(0.0,1.85,length(apron));
        light += sun_patch(p) * vec3(0.48,0.41,0.30);
    }
    ALBEDO = color * light;
    ROUGHNESS = rough;
    SPECULAR = 0.24;
}
