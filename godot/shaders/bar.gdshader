shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, depth_test_disabled;
void fragment() { ALBEDO = COLOR.rgb; ALPHA = COLOR.a; }
