shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_test_disabled, depth_draw_never;
// Team-coloured silhouette, only where a tree, cliff or building stands in front of the unit.
uniform sampler2D sprite : source_color, filter_nearest, repeat_disable;
uniform vec2 sheet;
uniform sampler2D depth : hint_depth_texture, filter_nearest, repeat_disable;

void vertex() { UV = (UV + INSTANCE_CUSTOM.xz) / sheet; }

void fragment() {
	vec4 p = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, texture(depth, SCREEN_UV).r, 1.0);
	float in_front = p.z / p.w - VERTEX.z;
	ALBEDO = COLOR.rgb;
	ALPHA = in_front > 0.4 && texture(sprite, UV).a > 0.5 ? 0.55 : 0.0;
}
