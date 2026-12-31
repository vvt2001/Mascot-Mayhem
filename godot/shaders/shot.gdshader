shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never;
#include "colors.gdshaderinc"
// Things that are thrown and shot. INSTANCE_CUSTOM: x = column (frame), y = row (which picture).
uniform sampler2D sprite : source_color, filter_nearest, repeat_disable;
uniform vec2 sheet;
void vertex() { UV = (UV + INSTANCE_CUSTOM.xy) / sheet; }
void fragment() {
	vec4 t = texture(sprite, UV);
	if (t.a < 0.5) discard;
	ALBEDO = shown(light_of(t.rgb) * COLOR.rgb);
	ALPHA = COLOR.a;
}
