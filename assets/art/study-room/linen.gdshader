shader_type spatial;
render_mode cull_disabled, diffuse_burley;

uniform bool lampshade = false;
varying vec3 point;

void vertex() {
    point = VERTEX;
}

void fragment() {
    if (lampshade) {
        float angle = atan(point.x,point.z);
        float fold = cos(angle * 30.0);
        float ribbon = smoothstep(0.222, 0.238, abs(point.y));
        float glow = 1.0 - smoothstep(0.03, 0.3, abs(point.y));
        ALBEDO = mix(vec3(0.74,0.59,0.39),vec3(0.54,0.32,0.14),ribbon) * (0.9 + fold*0.12);
        EMISSION = vec3(1.0,0.72,0.37) * (0.45 + glow*0.19 + fold*0.055) * (1.0 - ribbon*0.55);
    } else {
        float light = smoothstep(-0.075, 0.07, point.x);
        float thread = sin(point.y * 219.0) * cos(point.z * 158.0);
        ALBEDO = vec3(0.92,0.84,0.71) * (0.74 + 0.26*light + 0.022*thread);
        EMISSION = vec3(0.15,0.13,0.10)*light;
    }
    ROUGHNESS = 0.92;
}
