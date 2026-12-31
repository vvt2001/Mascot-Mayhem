shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, depth_test_disabled;
#include "colors.gdshaderinc"
void fragment() { ALBEDO = shown(COLOR.rgb); ALPHA = COLOR.a; }
