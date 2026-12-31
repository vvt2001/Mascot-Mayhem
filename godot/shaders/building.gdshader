shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
#include "colors.gdshaderinc"
#include "fog.gdshaderinc"
// Buildings and resources. Opaque on purpose: they cover units, which then show up as silhouettes (hidden_unit.gdshader).
// INSTANCE_CUSTOM: x = column (animation frame or construction stage), y = white flash or, below 0, how dark it is, z = row (variant).
// COLOR.rg = the spot on the map in cells / 128, for the fog of war.
uniform sampler2D sprite : source_color, filter_nearest, repeat_disable;
// The colours of the players, for the rim of the picture. INSTANCE_CUSTOM.w: which one, counted from 1; 0 = no rim.
uniform vec3 sides[8];
uniform vec2 sheet;
varying flat vec2 base;
varying float flash;
varying flat float team;

void vertex() {
	UV = (UV + INSTANCE_CUSTOM.xz) / sheet;
	flash = INSTANCE_CUSTOM.y;
	team = INSTANCE_CUSTOM.w;
	base = COLOR.rg * 128.0;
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
	// Glowing pixels are stored with an alpha of 240.
	float glow = t.a < 0.97 ? 1.32 + 0.12 * sin(TIME * 2.2 + base.x + base.y) : 1.0;
	vec3 c = mix(t.rgb * glow, vec3(1.0), max(flash, 0.0));
	// Without power it is grey and dark, and nothing glows.
	if (flash < 0.0) c = mix(vec3(dot(t.rgb, vec3(0.3, 0.6, 0.1))), t.rgb, 0.3) * (1.0 + flash);
	ALBEDO = shown(fogged(c, base));
	ALPHA = t.a;
	ALPHA_SCISSOR_THRESHOLD = 0.5;
}
