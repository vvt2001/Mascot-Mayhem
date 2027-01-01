shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, skip_vertex_transform;
#include "colors.gdshaderinc"
// Like marker, for wide discs and rings: they lie on the ground like a cloth, over ramps and edges, and not flat with the hills sticking out.
// INSTANCE_CUSTOM.x: 0 = soft disc, 1 = ring. INSTANCE_CUSTOM.y: how far above the ground.
// 2 to 7 are the signs of what a giant is about to do: 2 = disc, 3 = lane (along the width of the cloth), 4 = fan (from the middle along the width), 5 = safe disc, 6 = swirl, 7 = arc that runs through a fan.
// For these INSTANCE_CUSTOM.z tells how much time is over (for the swirl how far it has turned, for the arc where it is), INSTANCE_CUSTOM.w the cosine of half the angle of a fan.
uniform sampler2D heights : filter_linear, repeat_disable;
uniform float margin;   // cells around the map that the picture of heights covers too
uniform float fine;     // points per cell in it
uniform float water;
uniform float folds;    // of the cloth, per side
varying float ring;
varying float part;
varying float edge;
varying vec2 size;      // in cells
varying vec2 place;

float height_at(vec2 p) { return textureLod(heights, ((p + margin) * fine + 0.5) / vec2(textureSize(heights, 0)), 0.0).r; }

void vertex() {
	ring = INSTANCE_CUSTOM.x;
	part = INSTANCE_CUSTOM.z;
	edge = INSTANCE_CUSTOM.w;
	size = vec2(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz));
	vec3 at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	place = at.xz;
	// The highest ground up to the next fold, or the edge of a cliff would come through between two of them. Not further, or the cloth would stick out over it.
	float next = min(size.x / folds, 0.3), high = max(height_at(at.xz), water);
	for (int i = 0; i < 4; i++) high = max(high, height_at(at.xz + vec2(i < 2 ? next : -next, i % 2 == 0 ? next : -next)));
	at.y = high + INSTANCE_CUSTOM.y;
	VERTEX = (VIEW_MATRIX * vec4(at, 1.0)).xyz;
}

// How strong a sign is at a place that lies so many cells inside its edge, and before or behind the front that shows the time.
float marked(float inside, bool over, float hatch) {
	float body = (over ? 0.50 : 0.24) + hatch * 0.10, line = 1.0 - smoothstep(0.12, 0.2, inside);
	return max(body, line) * smoothstep(0.0, 0.04, inside);
}

void fragment() {
	vec2 p = UV - 0.5;
	float r = length(p) * 2.0, shape;
	int kind = int(ring + 0.5);
	float hatch = step(0.5, fract((place.x + place.y) * 0.8));
	if (kind < 2) {
		float disc = 1.0 - smoothstep(0.75, 1.0, r);
		float line = smoothstep(0.74, 0.8, r) * (1.0 - smoothstep(0.92, 1.0, r));
		shape = mix(disc, line, ring);
	} else if (kind == 2) shape = marked((1.0 - r) * size.x * 0.5, r < part, hatch);
	else if (kind == 3) {
		vec2 far = min(UV, 1.0 - UV) * size;
		shape = marked(min(far.x, far.y), UV.x < part, step(0.5, fract(UV.x * size.x * 0.5 - abs(p.y) * size.y * 0.5)));   // arrows
	} else if (kind == 4 || kind == 7) {
		float angle = r < 0.001 ? 0.0 : acos(clamp(p.x * 2.0 / r, -1.0, 1.0)), wide = acos(edge) - angle;
		float inside = min((1.0 - r) * size.x * 0.5, wide > 1.57 ? 100.0 : r * size.x * 0.5 * sin(max(wide, 0.0)));
		if (wide <= 0.0) inside = -1.0;
		shape = kind == 4 ? marked(inside, r < part, hatch) : step(0.0, inside) * (1.0 - smoothstep(0.03, 0.09, abs(r - part)));
	} else if (kind == 5) shape = max(0.45, 1.0 - smoothstep(0.2, 0.32, (1.0 - r) * size.x * 0.5)) * step(r, 1.0);
	else {
		float turn = atan(p.y, p.x) + 5.0 * r + part, arm = smoothstep(0.1, 0.9, sin(turn * 3.0));
		shape = (0.25 + 0.6 * arm * (1.0 - r * 0.5)) * (1.0 - smoothstep(0.88, 1.0, r));
	}
	ALBEDO = shown(COLOR.rgb);
	ALPHA = clamp(COLOR.a * shape, 0.0, 1.0);
}
