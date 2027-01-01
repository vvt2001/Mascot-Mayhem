shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_always;
#include "colors.gdshaderinc"
// Drawn with the transparent objects on purpose: units then stay out of the depth texture, so
// hidden_unit.gdshader reacts to trees, cliffs and buildings but not to other units.
// INSTANCE_CUSTOM: x = column (direction), y = white flash amount, z = row (animation frame).
uniform sampler2D sprite : source_color, filter_nearest, repeat_disable;
// COLOR: a tint for what is happening to the unit; its alpha makes cloaked units see-through.
// The colours of the players, for the rim of the picture. INSTANCE_CUSTOM.w: which one, counted from 1; 0 = no rim.
uniform vec3 sides[8];
uniform vec2 sheet;
varying float flash;
varying flat float team;

void vertex() {
	UV = (UV + INSTANCE_CUSTOM.xz) / sheet;
	flash = INSTANCE_CUSTOM.y;
	team = INSTANCE_CUSTOM.w;
}

void fragment() {
	vec4 t = texture(sprite, UV);
	t.rgb = light_of(t.rgb);
	// Armies that look the same: the rim of the picture takes the colour of its player.
	if (team > 0.5) {
		vec2 px = 1.0 / vec2(textureSize(sprite, 0));
		if (texture(sprite, UV + vec2(px.x, 0.0)).a < 0.5 || texture(sprite, UV - vec2(px.x, 0.0)).a < 0.5 || texture(sprite, UV + vec2(0.0, px.y)).a < 0.5 || texture(sprite, UV - vec2(0.0, px.y)).a < 0.5)
			t.rgb = sides[int(team + 0.5) - 1];
	}
	ALBEDO = shown(mix(t.rgb * COLOR.rgb, vec3(1.0), flash));
	if (t.a < 0.05) discard;
	// Glowing pixels are marked with a little less than full; only what is far below that, such as the bubble of Bloop, is see-through.
	ALPHA = t.a > 0.9 ? COLOR.a : COLOR.a * t.a;
}
