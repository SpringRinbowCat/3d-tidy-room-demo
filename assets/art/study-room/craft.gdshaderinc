uniform sampler2D oak : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D marquetry : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D kilim : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D linens : source_color, filter_linear_mipmap_anisotropic, repeat_disable;

// Keep the stripe spacing continuous from the mattress to the draped hem.
vec3 ticking(vec2 uv) {
    vec2 cloth = clamp(uv, vec2(0.005), vec2(0.995));
    return texture(linens, cloth * vec2(1.0, 0.49) + vec2(0.0, 0.005)).rgb;
}

vec3 surface_color(vec3 base, int style, vec3 p, vec3 local, vec3 n) {
    vec2 plane = abs(n.y) > 0.6 ? p.xz : (abs(n.x) > 0.6 ? p.zy : p.xy);
    if (style == 1) {
        vec2 uv = plane / vec2(5.3, 2.3);
        if (p.y < 0.0) uv.x += fract(floor(p.z * 2.0) * 0.618);
        vec3 timber = texture(oak, uv).rgb;
        vec2 cut = abs(fract(uv * vec2(.70, .58) + vec2(.24, .44)) * 2.0 - 1.0);
        vec3 walnut = texture(marquetry, vec2(.01,.51) + .48 * cut).rgb;
        float grain = dot(timber + 1.28 * walnut, vec3(.25,.6,.15)) - (OUTPUT_IS_SRGB ? 1.05 : .49);
        return base * (1.0 + clamp(grain,-.35,.36));
    }
    if (style == 3) {
        vec2 uv = local.xz / vec2(7.28,4.2) + .5;
        float shade = smoothstep(-1.94, -1.46, local.z);
        return ticking(uv) * vec3(.97, 1.0, 1.06) * mix(.60, 1.0, shade);
    }
    if (style == 5) {
        vec2 uv = local.xz / vec2(8.8, 7.01) + .5;
        return mix(texture(kilim, uv).rgb, base, .16);
    }
    if (style == 6) {
        vec2 cane = vec2(abs(local.x) / 1.69, .5 - local.y / 1.78);
        return texture(marquetry, vec2(.51,.51) + .48 * cane).rgb * .93;
    }
    if (style == 7 || style == 8) {
        vec2 uv = local.xz / vec2(7.28, 1.27) + .5;
        if (style == 8 && abs(n.y) < .65) uv = vec2((local.x + 3.26) / 2.3, 1.88 - local.y);
        if (style == 8 && abs(n.y) >= .65) uv = vec2((local.x + 3.26) / 2.3, .5 + local.z);
        float ripple = sin(19.0 * p.x + sin(p.y * 3.0 + p.z * 2.3));
        uv.x += .009 * ripple;
        vec2 cable = clamp(uv * vec2(.82,.365),vec2(.01),vec2(.99,.48));
        return texture(linens, vec2(.09,.51) + cable).rgb * (1.0 + .066 * ripple);
    }
    if (style == 9) {
        float joint = fract(plane.x / .54);
        return base * (.72 + .28 * smoothstep(.0, .05, joint) + .12 * smoothstep(.95, 1.0, joint));
    }
    if (style == 10) {
        float fold = sin(local.x * 12.0 + .84 * sin(local.x * 7.0 + local.y * 3.1));
        vec2 uv = vec2(.5 + local.x / 7.28, .995 - (1.65 - local.y) / 4.2);
        uv.x += .004 * fold * (1.65 - local.y);
        return ticking(uv) * (1.0 + .165 * fold);
    }
    if (style == 11) {
        vec2 panel = local.xz / vec2(7.28,1.27) * vec2(4.0, 3.0);
        vec2 d = abs(fract(panel + vec2(.5,0.0)) - .5);
        float welt = smoothstep(.0,.03,min(d.x,d.y));
        return base * (.63 + .30 * smoothstep(.0,.26,length(d)) + .07 * welt);
    }
    if (style == 12) {
        vec2 uv = p.xy * vec2(.29,.82) + vec2(.25,-1.20);
        float seam = smoothstep(.79,.91, max(abs(local.x)/.47,abs(local.z)/.405));
        float crease = dot(ticking(abs(fract(uv) * 2.0 - 1.0)), vec3(.25,.60,.15));
        return base * (.88 + .36 * crease - .12 * seam);
    }
    if (style == 13) {
        float fold = sin(local.x * 13.5 + .82 * sin(local.x * 7.1 + local.y * 3.3));
        vec2 uv = vec2(.98 - (1.65 - local.y) / 7.28, .5 + local.x / 4.2);
        return ticking(uv) * (1.0 + .156 * fold);
    }
    if (style == 14) {
        float yarn = local.x * 154.0 + sin(local.x * 28.0 + local.y * 12.0);
        return base * (.81 + .19 * sin(yarn));
    }
    return base;
}
