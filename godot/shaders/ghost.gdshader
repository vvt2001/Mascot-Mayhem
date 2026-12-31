shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, depth_test_disabled;
#include "colors.gdshaderinc"
// Preview of a building that is being placed. First picture of the sheet, tinted by COLOR.
uniform sampler2D sprite : source_color, filter_nearest, repeat_disable;
uniform vec2 sheet;

void vertex() { UV /= sheet; }

void fragment() {
	vec4 t = texture(sprite, UV);
	ALBEDO = shown(mix(light_of(t.rgb), COLOR.rgb, 0.4));
	ALPHA = t.a > 0.5 ? COLOR.a : 0.0;
}
