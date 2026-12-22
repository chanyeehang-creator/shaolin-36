// The sea of cloud and the mountains all round the summit courtyard (ChamberRoomSummit.cs; the environment brief: flat layers, the farthest
// palest). Everything is looked up by the way the camera looks through this pixel, so it lies at the sky's distance. The ridges and
// four connected rows of cloud, each in its own flat tone, are pictures (scripts/summit_scenery.py): curls and flowing lines from Chan's own drawings, small at
// the horizon and big near the wall, their lines a grey brown (Chan, 2026-12-22). The rows slide round, the nearer the faster,
// and slow swells lift and sink them. Every edge stays hard; nothing fades. (Clouds worked out here puff by puff cost this
// laptop 6 ms a frame.)
shader_type spatial;
render_mode unshaded, shadows_disabled, fog_disabled, cull_disabled;

uniform sampler2D ridges : filter_linear, repeat_enable;
uniform sampler2D clouds : filter_linear, repeat_enable;
uniform vec3 paper : source_color;
uniform vec3 farthest : source_color;
uniform vec3 nearer : source_color;
uniform vec3 line : source_color;       // the near clouds' lines, and the far ones'
uniform vec3 far_line : source_color;
uniform float seconds = 0.0;   // the room's clock (ChamberRoom), so the clouds stop and slow with the game
const vec2 SLOPE = vec2(-0.17, 0.13);   // what the ridges' picture spans, bottom to top
const float THIRD = TAU / 3.0;          // a row of cloud closes on itself after this much of the circle
const vec2 PICTURE = vec2(3072.0, 896.0);

varying vec3 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float past_half(float v) {
	return clamp((v - 0.5) / max(fwidth(v), 1e-4) + 0.5, 0.0, 1.0);
}

// One row of cloud: its colour, and how much of this pixel it covers (all of it under the row's top). at: the way looked (radians
// round, slope up); from, high: its strip in the picture, pixels; top: the slope at the strip's upper edge; drift: degrees a
// second; body, tint: its own tone and its tinted shapes'; pen: its lines; crisp: screen pixels to one of the picture's.
vec4 row_of_cloud(vec2 at, float from, float high, float top, float drift, vec3 body, vec3 tint, vec3 pen, float crisp) {
	const float a_dot = THIRD / PICTURE.x;
	float x = at.x + radians(drift) * seconds;
	// the swells: up and down by a share of the row's height, a little back and forth
	float swell = sin(12.0 * at.x + 0.31 * seconds + from) + 0.6 * sin(27.0 * at.x - 0.23 * seconds);
	float down = (top - at.y) / a_dot + 0.028 * high * swell;
	if (down < 1.0) return vec4(0.0);
	if (down > high - 1.0) return vec4(body, 1.0);
	x += 0.012 * high * a_dot * sin(21.0 * at.x + 0.27 * seconds);
	vec4 v = clamp((textureLod(clouds, vec2(x / THIRD, (from + down) / PICTURE.y), 0.0) - 0.5) * crisp + 0.5, 0.0, 1.0);
	return vec4(mix(mix(mix(body, tint, v.r), nearer, v.b), pen, v.g), 1.0) * v.a;
}

void fragment() {
	vec3 way = world_pos - CAMERA_POSITION_WORLD;
	float level = length(way.xz);
	vec2 at = vec2(atan(way.z, way.x) + PI, way.y / level);
	vec3 turned = fwidth(way / level);
	float crisp = max(THIRD / PICTURE.x / max(max(turned.x, turned.z), max(turned.y, 1e-5)), 1.0);
	vec2 v = textureLod(ridges, vec2(at.x / TAU, 1.0 - (clamp(at.y, SLOPE.x, SLOPE.y - 0.002) - SLOPE.x) / (SLOPE.y - SLOPE.x)), 0.0).rg;
	float far_peak = past_half(v.r), near_peak = past_half(v.g);
	// From the nearest row back, and no further than the one that covers the pixel.
	vec4 seen = row_of_cloud(at, 0.0, 352.0, -0.095, 0.7, paper, farthest, line, crisp);
	if (seen.a < 0.996) seen += (1.0 - seen.a) * row_of_cloud(at, 352.0, 270.0, -0.058, 0.42, farthest, paper, far_line, crisp);
	if (seen.a < 0.996) seen += (1.0 - seen.a) * row_of_cloud(at, 622.0, 160.0, -0.042, 0.24, paper, farthest, far_line, crisp);
	if (seen.a < 0.996) seen += (1.0 - seen.a) * row_of_cloud(at, 782.0, 112.0, -0.034, 0.12, farthest, farthest, far_line, crisp);
	if (seen.a < 0.996) seen += (1.0 - seen.a) * vec4(mix(mix(paper, farthest, far_peak), nearer, near_peak), 1.0);
	ALBEDO = seen.rgb;
}
