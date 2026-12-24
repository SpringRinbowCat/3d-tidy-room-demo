uniform sampler2D oak : source_color, filter_linear_mipmap_anisotropic, repeat_enable;

// Project on the dominant face. Keep cut boards and end grain at room scale.
vec3 surface_color(vec3 base, int style, vec3 p, vec3 local, vec3 n) {
    vec2 plane = abs(n.y) > 0.6 ? p.xz : (abs(n.x) > 0.6 ? p.zy : p.xy);
    if (style == 1) {
        vec2 uv = plane / vec2(5.3, 2.3);
        if (p.y < 0.0) uv.x += fract(floor(p.z * 2.0) * 0.618);
        vec3 timber = texture(oak, uv).rgb;
        float grain = dot(timber,vec3(.25,.6,.15)) - (OUTPUT_IS_SRGB ? .59 : .31);
        return base * (.98 + clamp(grain,-.14,.14) * .82);
    }
    vec2 fiber = sin(plane * vec2(119.0,98.0));
    float weave = 1.0 + 0.010 * fiber.x * fiber.y;
    if (style == 3) {
        // Yarn-dyed ticking with a wider stripe every fourth thread.
        float repeat_x = abs(fract(local.x / 0.47 + .5) - .5);
        float band = 1.0 - smoothstep(.09,.13,repeat_x);
        float line = 1.0 - smoothstep(.014,.04,abs(repeat_x-.19));
        return mix(base,vec3(.88,.80,.65), .32 * band + .42 * line) * weave;
    }
    if (style == 4 || style == 5) {
        vec2 inset = (style == 4 ? vec2(4.16,2.785) : vec2(4.4,3.505)) - abs(local.xz);
        float d = min(inset.x,inset.y);
        float hem = 1.0-smoothstep(.015,.034,abs(d-.065));
        hem += 1.0-smoothstep(.025,.048,abs(d-.245));
        float motif = abs(fract((inset.x+inset.y)*3.4)-.5) + abs(d-.155)*5.0;
        hem += .75*(1.0-smoothstep(.29,.39,motif));
        return mix(base,vec3(.98,.8,.53),hem*.72) * weave;
    }
    if (style == 6) {
        vec2 hole = fract(plane * mat2(vec2(12.,-12.),vec2(12.,12.))) - .5;
        return base * (.73 + .27*smoothstep(.16,.34,length(hole))) * weave;
    }
    return base * weave;
}
