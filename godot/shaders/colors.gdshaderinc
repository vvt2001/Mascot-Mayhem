// The shaders reckon with light, not with the numbers of a picture file. Vulkan and Direct3D convert at both ends by themselves.
// The OpenGL renderer, for old graphics cards, hands out and takes back picture colours (sRGB), so there it is done here.
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
vec3 light_of(vec3 picture) { return mix(picture / 12.92, pow((picture + 0.055) / 1.055, vec3(2.4)), step(0.04045, picture)); }
vec3 shown(vec3 light) { return mix(light * 12.92, 1.055 * pow(max(light, 0.0), vec3(1.0 / 2.4)) - 0.055, step(0.0031308, light)); }
#else
vec3 light_of(vec3 picture) { return picture; }
vec3 shown(vec3 light) { return light; }
#endif
