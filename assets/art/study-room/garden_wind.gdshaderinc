// One canopy for the view and the transmitted sunlight. Keep the mullions stationary.
vec2 canopy_uv(vec2 uv, float seconds) {
    float wave = sin(1.39 * seconds + 5.0 * uv.y) + 0.47 * sin(2.31 * seconds + 4.0 * uv.x);
    return uv + vec2(0.009 * wave, 0.005 * sin(1.73 * seconds + uv.x * 8.0));
}
