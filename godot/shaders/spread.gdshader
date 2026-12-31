shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, skip_vertex_transform;
#include "colors.gdshaderinc"
// Like marker, for wide discs and rings: they lie on the ground like a cloth, over ramps and edges, and not flat with the hills sticking out.
// INSTANCE_CUSTOM.x: 0 = soft disc, 1 = ring. INSTANCE_CUSTOM.y: how far above the ground.
uniform sampler2D heights : filter_linear, repeat_disable;
uniform float margin;   // cells around the map that the picture of heights covers too
uniform float fine;     // points per cell in it
uniform float water;
uniform float folds;    // of the cloth, per side
varying float ring;

float height_at(vec2 p) { return textureLod(heights, ((p + margin) * fine + 0.5) / vec2(textureSize(heights, 0)), 0.0).r; }

void vertex() {
	ring = INSTANCE_CUSTOM.x;
	vec3 at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	// The highest ground up to the next fold, or the edge of a cliff would come through between two of them. Not further, or the cloth would stick out over it.
	float next = min(length(MODEL_MATRIX[0].xyz) / folds, 0.3), high = max(height_at(at.xz), water);
	for (int i = 0; i < 4; i++) high = max(high, height_at(at.xz + vec2(i < 2 ? next : -next, i % 2 == 0 ? next : -next)));
	at.y = high + INSTANCE_CUSTOM.y;
	VERTEX = (VIEW_MATRIX * vec4(at, 1.0)).xyz;
}

void fragment() {
	float r = length(UV - 0.5) * 2.0;
	float disc = 1.0 - smoothstep(0.75, 1.0, r);
	float line = smoothstep(0.74, 0.8, r) * (1.0 - smoothstep(0.92, 1.0, r));
	ALBEDO = shown(COLOR.rgb);
	ALPHA = COLOR.a * mix(disc, line, ring);
}
