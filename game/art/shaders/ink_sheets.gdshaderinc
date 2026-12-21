// Reading the fighters' ink sheets (ink_hero.gdshader, ink_foe.gdshaderinc): pictures of a fighter drawn flat, each channel the
// distance to the edge of a shape, so every edge is clean at any size.

const vec2 BODY_SIZE = vec2(1.90, 1.80);                    // a front or back sheet, in metres
const float RANGE = 0.008, HEAD_RANGE = 0.004;              // metres from an edge a sheet can tell

// Ink is drawn this much of a pixel wider each way, so a thin line stays a line from the fight camera.
const float KEEP = 0.35;

// How much of the pixel lies inside a shape whose edge is d metres away (more inside), for a pixel px metres wide. (Where the
// drawing is stretched the distance grows more slowly across the pixel, so the edge is as sharp there.)
float covers(float d, float px) {
	float grows = length(vec2(dFdx(d), dFdy(d)));
	return clamp(0.5 + d / clamp(grows, 0.1 * px, px), 0.0, 1.0);
}

// The same for a line: its middle, where the distance stops growing, must not count as stretched.
float lines(float d, float px) {
	float grows = length(vec2(dFdx(d), dFdy(d)));
	return clamp(0.5 + d / clamp(grows, 0.4 * px, px), 0.0, 1.0);
}

vec4 metres(vec4 sheet, float range) {
	return (sheet - 0.5) * 2.0 * range;
}
