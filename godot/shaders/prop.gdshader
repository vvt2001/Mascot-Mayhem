shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
#include "colors.gdshaderinc"
#include "fog.gdshaderinc"
// Trees, bushes, flowers. INSTANCE_CUSTOM = region in the atlas, in pixels. COLOR.r = how much it sways, COLOR.g = brightness.
uniform sampler2D atlas : source_color, filter_nearest, repeat_disable;
// Cells taken by buildings and minerals: small plants there are hidden.
uniform sampler2D built : filter_nearest, repeat_disable;
// Gloom smothers them too.
uniform sampler2D creep : filter_nearest, repeat_disable;
varying flat vec4 region;
varying flat vec2 base;
varying flat float bright;

void vertex() {
	region = INSTANCE_CUSTOM;
	base = MODEL_MATRIX[3].xz;
	bright = COLOR.g;
	if (COLOR.b > 0.5 && base.x > 0.0 && base.y > 0.0 && base.x < map_size && base.y < map_size && (texelFetch(built, ivec2(base), 0).r > 0.5 || texelFetch(creep, ivec2(base), 0).r > 0.5)) VERTEX = vec3(0.0);
	float gust = sin(TIME * 1.7 + base.x * 0.35 + base.y * 0.2) + 0.5 * sin(TIME * 3.1 + base.x);
	VERTEX.x += COLOR.r * gust * (1.0 - UV.y);
}

void fragment() {
	vec4 t = texelFetch(atlas, ivec2(region.xy + min(floor(UV * region.zw), region.zw - 1.0)), 0);
	ALBEDO = shown(fogged(light_of(t.rgb) * bright, base));
	ALPHA = t.a;
	ALPHA_SCISSOR_THRESHOLD = 0.5;
}
