shader_type canvas_item;
render_mode blend_add;
// Soft diagonal light shafts over the world, strongest at the top.
void fragment() {
	vec2 p = floor(UV * vec2(800.0, 450.0)) / 450.0;
	float d = p.x + p.y * 0.55;
	float rays = sin(d * 5.0 + TIME * 0.10) * 0.5 + sin(d * 11.0 - TIME * 0.07) * 0.3 + sin(d * 23.0 + 1.0) * 0.2;
	COLOR = vec4(1.0, 0.95, 0.65, smoothstep(0.15, 0.9, rays) * 0.13 * (1.0 - UV.y * 0.9));
}
