// Fog of war shared by everything in the world. 0 = never seen, 0.5 = seen before, 1 = visible now.
uniform sampler2D fog : filter_linear, repeat_disable;
uniform float map_size = 128.0;
vec3 fogged(vec3 color, vec2 at) {
	float f = texture(fog, at / map_size).r;
	return mix(color, vec3(dot(color, vec3(0.3, 0.6, 0.1))), 0.45 * (1.0 - f)) * mix(vec3(0.20, 0.25, 0.42), vec3(1.0), f);
}
float hash(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}
float noise(vec2 p) {
	vec2 i = floor(p), f = smoothstep(0.0, 1.0, fract(p));
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}
