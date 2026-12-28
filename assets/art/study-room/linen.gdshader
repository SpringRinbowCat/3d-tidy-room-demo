shader_type spatial;
render_mode cull_disabled, diffuse_burley;

uniform bool lampshade = false;
uniform float warmth : hint_range(0.0, 1.0) = 1.0;
uniform float gust = 0.0;
varying vec3 point;

void vertex() {
    point = VERTEX;
    if (!lampshade) {
        // The two skirts meet the fixed brass tie at 1.59. The rod stays still.
        float height = (MODEL_MATRIX * vec4(VERTEX, 1.0)).y;
        float hem = 1.0 - smoothstep(0.0, 1.59, height);
        float ripple = sin(TIME * 1.39 + point.y * 3.5) + 0.47 * sin(TIME * 2.31);
        float tie = 1.0 - smoothstep(0.0, 1.5, abs(height - 1.59));
        VERTEX.x += hem * (0.048 + 0.032 * ripple + 0.21 * gust) + tie * 0.072 * gust;
        VERTEX.y += hem * (0.019 * ripple + 0.062 * gust);
    }
}

void fragment() {
    if (lampshade) {
        float angle = atan(point.x,point.z);
        float fold = cos(angle * 30.0);
        float ribbon = smoothstep(0.222, 0.238, abs(point.y));
        float glow = 1.0 - smoothstep(0.03, 0.3, abs(point.y));
        ALBEDO = mix(vec3(0.74,0.59,0.39),vec3(0.54,0.32,0.14),ribbon) * (0.9 + fold*0.12);
        EMISSION = warmth * vec3(1.0,0.72,0.37) * (0.45 + glow*0.19 + fold*0.055) * (1.0 - ribbon*0.55);
    } else {
        float light = smoothstep(-0.075, 0.07, point.x);
        float thread = sin(point.y * 219.0) * cos(point.z * 158.0);
        ALBEDO = vec3(0.92,0.84,0.71) * (0.74 + 0.26*light + 0.022*thread);
        EMISSION = vec3(0.15,0.13,0.10)*light;
    }
    ROUGHNESS = 0.92;
}
