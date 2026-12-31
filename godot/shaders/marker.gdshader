shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never;
#include "colors.gdshaderinc"
// INSTANCE_CUSTOM.x: 0 = soft disc, 1 = ring.
varying float ring;
void vertex() { ring = INSTANCE_CUSTOM.x; }
void fragment() {
	float r = length(UV - 0.5) * 2.0;
	float disc = 1.0 - smoothstep(0.75, 1.0, r);
	float line = smoothstep(0.74, 0.8, r) * (1.0 - smoothstep(0.92, 1.0, r));
	ALBEDO = shown(COLOR.rgb);
	ALPHA = COLOR.a * mix(disc, line, ring);
}
