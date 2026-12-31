shader_type spatial;
#include "colors.gdshaderinc"
#include "fog.gdshaderinc"
uniform sampler2D grass : source_color, filter_nearest_mipmap, repeat_enable;
uniform sampler2D grass_high : source_color, filter_nearest_mipmap, repeat_enable;
uniform sampler2D dirt : source_color, filter_nearest_mipmap, repeat_enable;
uniform sampler2D cliff : source_color, filter_nearest_mipmap, repeat_enable;
// The Gloom that Advent spreads: its look, and per cell how much of it there is.
uniform sampler2D gloom : source_color, filter_nearest_mipmap, repeat_enable;
uniform sampler2D creep : filter_linear, repeat_disable;
// Per cell: r = worn ground, g = shade under trees.
uniform sampler2D cover : filter_linear, repeat_disable;
// Ground height in world units, covering the map plus `margin` cells on each side.
uniform sampler2D heights : filter_linear, repeat_disable;
uniform float margin = 16.0;
uniform float level_height = 3.0;
varying vec3 world;
varying vec3 up;

float height_at(vec2 p) { return texture(heights, (p + margin) / (map_size + 2.0 * margin)).r; }

void vertex() { world = VERTEX; up = NORMAL; }

void fragment() {
	// One texel per screen pixel at the default zoom: 16 per cell, squashed the way the camera squashes the ground.
	vec2 texel = vec2(16.0, 13.1);
	vec2 px = floor(world.xz * texel);
	vec2 at = px / texel;
	vec2 uv = world.xz * texel / 128.0;
	float level = world.y / level_height + 1.0;
	float grain = hash(px) - 0.5;
	vec3 color;
	if (normalize(up).y < 0.72) {
		float along = abs(up.x) > abs(up.z) ? world.z : world.x;
		color = light_of(texture(cliff, vec2(along * 16.0, -world.y * 9.2) / 128.0).rgb);
		// Distance below the edge of the cliff, found by looking uphill.
		float top = world.y;
		for (int i = 0; i < 4; i++) {
			vec2 dir = i == 0 ? vec2(0.7, 0.0) : i == 1 ? vec2(-0.7, 0.0) : i == 2 ? vec2(0.0, 0.7) : vec2(0.0, -0.7);
			top = max(top, height_at(world.xz + dir));
		}
		float below = top - world.y, ragged = 0.18 + 0.40 * hash(vec2(floor(along * 8.0), 3.0));
		if (below < ragged) color = light_of(texture(grass, uv).rgb) * 0.82;              // turf hanging over the edge
		else if (below < ragged + 0.22) color *= 0.6;
		color *= mix(1.10, 0.62, smoothstep(0.3, 4.0, below));
		if (world.y < -0.5 * level_height + 0.45) color *= vec3(0.6, 0.75, 0.9);   // wet rock at the waterline
	} else {
		float tone = noise(at * 0.16) * 0.6 + noise(at * 0.45) * 0.3 + level * 0.12 + grain * 0.10;
		color = tone > 0.78 ? light_of(texture(grass_high, uv).rgb) : light_of(texture(grass, uv).rgb);
		vec2 c = texture(cover, world.xz / map_size).rg;
		float worn = c.r + (noise(at * 0.8) - 0.5) * 0.5 + (noise(at * 2.6) - 0.5) * 0.25 + grain * 0.06;
		if (worn > 0.62) color = light_of(texture(dirt, uv).rgb);
		else if (worn > 0.55) color = mix(light_of(texture(dirt, uv).rgb), light_of(texture(grass, uv).rgb), 0.6) * 0.85;
		float shade = c.g + (noise(at * 1.3) - 0.5) * 0.4 + grain * 0.12;
		if (shade > 0.5) color *= vec3(0.55, 0.68, 0.72);
		else if (shade > 0.36) color *= vec3(0.78, 0.86, 0.88);

		// Gloom lies on top of the ground like a thick cloth: ragged edge, lit rim at the back, shade in front of it.
		float cloth = texture(creep, at / map_size).r + (noise(at * 1.1) - 0.5) * 0.34 + (noise(at * 3.1) - 0.5) * 0.20;
		float behind = texture(creep, (at + vec2(0.0, -0.22)) / map_size).r + (noise((at + vec2(0.0, -0.22)) * 1.1) - 0.5) * 0.34 + (noise((at + vec2(0.0, -0.22)) * 3.1) - 0.5) * 0.20;
		float front = texture(creep, (at + vec2(0.0, 0.16)) / map_size).r + (noise((at + vec2(0.0, 0.16)) * 1.1) - 0.5) * 0.34 + (noise((at + vec2(0.0, 0.16)) * 3.1) - 0.5) * 0.20;
		if (cloth > 0.5) {
			vec3 velvet = light_of(texture(gloom, uv).rgb);
			float spark = smoothstep(0.62, 0.95, max(velvet.r, max(velvet.g, velvet.b)));
			color = velvet * (1.05 + spark * (0.35 + 0.35 * sin(TIME * 1.6 + floor(at.x) * 2.1 + floor(at.y) * 1.3)));
			if (front <= 0.5) color = vec3(0.10, 0.05, 0.17);          // the edge that faces us
			else if (behind <= 0.5) color = vec3(0.62, 0.45, 0.86);    // light on the far rim
			else if (cloth < 0.58) color *= 1.22;
		} else if (behind > 0.5) color *= vec3(0.50, 0.52, 0.62);

		// Cliffs that face away from the camera cannot be seen, so mark every edge: a rocky lip on the
		// upper side, shade on the lower side, and darker ground the lower it lies.
		float here = world.y, reach = 0.30 + 0.28 * noise(at * 2.2);
		float drop = 0.0, rise = 0.0;
		for (int i = 0; i < 8; i++) {
			vec2 dir = vec2(cos(float(i) * 0.7854), sin(float(i) * 0.7854));
			drop = max(drop, here - height_at(at + dir * reach));
			rise = max(rise, max(height_at(at + dir * (0.9 + reach)), height_at(at + dir * (1.7 + reach))) - here);
		}
		if (drop > 1.2) {
			float stone = hash(floor(px / vec2(4.0, 3.0)));
			color = mix(vec3(0.42, 0.28, 0.20), vec3(0.80, 0.62, 0.40), floor(stone * 3.0) / 2.0) * (0.9 + 0.2 * grain);
		} else if (rise > 1.2) color *= vec3(0.62, 0.70, 0.80);
		color *= mix(vec3(0.74, 0.84, 0.90), vec3(1.06, 1.04, 0.98), clamp((level - 1.0) * 0.5, 0.0, 1.0));
	}
	// Slow cloud shadows.
	float cloud = noise(at * 0.045 + TIME * vec2(0.02, 0.012)) + grain * 0.03;
	color *= mix(vec3(1.0), vec3(0.80, 0.87, 0.96), smoothstep(0.60, 0.66, cloud));
	ALBEDO = shown(fogged(color, world.xz));
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
}
