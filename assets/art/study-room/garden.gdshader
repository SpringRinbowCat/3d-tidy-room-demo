shader_type spatial;
render_mode unshaded;
#include "res://assets/art/study-room/garden_wind.gdshaderinc"

uniform sampler2D foliage : source_color, filter_linear_mipmap, repeat_disable;

void fragment() {
    ALBEDO = texture(foliage, canopy_uv(UV, TIME)).rgb;
}
