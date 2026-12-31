shader_type spatial;
#include "colors.gdshaderinc"
#include "fog.gdshaderinc"
// Per cell: b = closeness to land.
uniform sampler2D cover : filter_linear, repeat_disable;
varying vec3 world;
void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	vec2 at = floor(world.xz * vec2(16.0, 13.1)) / vec2(16.0, 13.1);
	float t = floor(TIME * 5.0) / 5.0;
	float shore = texture(cover, world.xz / map_size).b;
	float ripple = noise(at * vec2(0.7, 1.5) + vec2(t * 0.22, t * 0.1)) + noise(at * vec2(1.4, 2.8) - vec2(t * 0.17, 0.0)) * 0.6;
	vec3 color = mix(vec3(0.05, 0.36, 0.74), vec3(0.10, 0.66, 0.86), floor(shore * 5.0) / 4.0);
	if (ripple > 1.02) color = mix(color, vec3(0.45, 0.88, 0.98), 0.55);
	if (ripple > 1.24) color = vec3(0.88, 0.98, 1.0);
	if (shore + (ripple - 0.8) * 0.25 > 0.74) color = vec3(0.80, 0.96, 0.98);
	ALBEDO = shown(fogged(color, world.xz));
	EMISSION = shown(fogged(color * 0.12, world.xz));
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
}
