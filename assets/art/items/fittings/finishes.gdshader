shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform int finish : hint_enum("Bookcloth", "Page edges", "Glaze", "Resin", "Brass", "Linen box", "Leather", "Walnut", "Enamel", "Watercolor", "Paper", "Satin");
uniform bool stitched_flap = false;
uniform sampler2D veneer : source_color, filter_linear_mipmap, repeat_disable;
uniform vec4 color : source_color;
uniform vec2 cover_half_size = vec2(0.3, 0.395);

varying vec3 point;
varying vec3 face;

void vertex() {
    point = VERTEX;
    face = NORMAL;
}

float fleck(vec2 p) {
    vec3 q = fract(p.xyx * vec3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

// Fade detail below pixel scale to keep the moving camera from shimmering.
float stripe(float d, float width) {
    float fade = max(fwidth(d) * 0.55, 0.0005);
    return 1.0 - smoothstep(width - fade, width + fade, abs(d));
}

void fragment() {
    vec2 surface = abs(face.y) > 0.65 ? point.xz : (abs(face.z) > 0.65 ? point.xy : point.zy);
    float noise = fleck(floor(surface * 163.0));
    float detail = 1.0 - smoothstep(0.005, 0.035, length(fwidth(surface)));
    vec3 base = color.rgb;
    float rough = 0.72;
    if (finish == 1) {
        float pages = sin(point.y * 585.0) + 0.6 * cos(point.y * 294.0);
        base *= 0.90 + detail * (0.076 * pages + 0.052 * noise);
        rough = 0.93;
    } else if (finish == 7) {
        vec2 uv = clamp(surface + .5, vec2(.0), vec2(1.0));
        vec3 grain = texture(veneer, vec2(.01,.51) + uv * .48).rgb;
        base *= .51 + 1.31 * dot(grain, vec3(.25,.61,.14));
        rough = .49;
    } else if (finish == 8) {
        float roll = dot(NORMAL, VIEW);
        base *= .89 + .14 * smoothstep(-.26,.25,surface.x - surface.y * .83);
        base += vec3(.135,.122,.096) * pow(clamp(1.0 - roll,0.0,1.0), 2.0);
        rough = .32;
        METALLIC = .13;
    } else if (finish == 9) {
        vec2 rim = surface / cover_half_size;
        float pool = smoothstep(.41,.85,length(rim));
        float d = max(abs(rim.x),abs(rim.y));
        base *= .77 + .20 * pool + .23 * detail * (noise - .5);
        base = mix(base, vec3(.21,.156,.106), .56 * smoothstep(.74,.97,d));
        rough = .91;
    } else if (finish == 10) {
        float flecks = .175 * (noise - .5) * detail;
        float sheets = .083 * sin(point.y * 996.0) * detail;
        base *= .96 + flecks + sheets * (1.0 - abs(face.y));
        rough = .94;
    } else if (finish == 11) {
        base *= .92 + .125 * cos(surface.x * 16.0 - surface.y * 7.0);
        base += vec3(.12,.093,.068) * (1.0 - abs(dot(NORMAL,VIEW)));
        rough = .41;
    } else if (finish == 0 || finish == 5 || finish == 6) {
        float grain = cos(surface.x * 385.0) * cos(surface.y * 353.0);
        base *= 0.96 + detail * (0.046 * grain + 0.10 * (noise - 0.5));
        rough = 0.69 - 0.09 * grain * detail;
        if (stitched_flap && point.z > .342) {
            // Saddle stitching on the flap, kept inside the rolled edge.
            float line = stripe(point.y + .061, .0055);
            float stitch = smoothstep(.25,.53,fract(point.x * 31.0));
            base = mix(base, vec3(.94,.654,.401), line * (.46 + .46 * detail * stitch));
            base *= .79 + .22 * smoothstep(-.11,-.054,point.y);
        } else if (face.y > 0.9) {
            vec2 inset = cover_half_size - abs(point.xz);
            float d = min(inset.x, inset.y);
            if (finish == 0) {
                float gilt = stripe(d - 0.048, 0.004) + 0.5 * stripe(d - 0.064, 0.002);
                base = mix(base, vec3(0.90,0.66,0.28), clamp(gilt,0.0,1.0));
                rough -= 0.28 * gilt;
            } else {
                base *= 1.0 - 0.26 * stripe(d - 0.043, 0.005);
                base += 0.042 * stripe(d - 0.054, 0.004);
            }
        }
    } else {
        // Window reflection in the glossy surfaces, anchored to the room.
        vec3 ray = mat3(INV_VIEW_MATRIX) * reflect(-VIEW, NORMAL);
        vec2 pane = abs(ray.zy - vec2(-0.16,0.32));
        vec2 glass = (1.0 - smoothstep(vec2(0.2,0.24),vec2(0.31,0.38),pane))
                   * (0.35 + 0.65 * smoothstep(vec2(0.01),vec2(0.042),pane));
        float reflection = glass.x * glass.y * smoothstep(0.4,0.8,-ray.x);
        float rim = pow(1.0 - clamp(dot(NORMAL, VIEW),0.0,1.0), 3.0);
        rough = 0.24;
        if (finish == 2) {
            float pool = 0.5 + 0.5 * sin(38.0*point.y + 3.0*sin(point.x*61.0) + sin(point.z*45.0));
            base *= 0.92 + 0.13 * pool - 0.19 * step(0.977,noise) * detail;
            base *= 0.7 + 0.3 * smoothstep(0.018,0.13,point.y);
            base += vec3(0.3,0.22,0.12) * stripe(point.y - 0.279,0.004);
        } else if (finish == 3) {
            base *= 0.89 + 0.12 * sin(point.y * 57.0 + 5.0 * sin(point.x*147.0));
            rough = 0.19;
        } else {
            METALLIC = 0.46;
            base *= 0.78 + 0.22 * abs(ray.y);
            rough = 0.28;
        }
        EMISSION = vec3(1.0,0.92,0.76) * (0.39 * reflection + 0.10 * rim);
    }
    ALBEDO = base;
    ROUGHNESS = rough;
}
