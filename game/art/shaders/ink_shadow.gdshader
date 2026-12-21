// A fighter's shadow (FootShadow.cs; 01-world.md: "a solid ink pool under the feet with a ragged brush edge ... never soft and
// never graded"): one brush load laid across the floor on a flat quad. Its two ends break into bristles, its long sides stay
// nearly clean. Every edge is hard (one pixel of anti-aliasing). Settings: Brand.cs.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform vec3 ink : source_color;
// How far the bristles at the ends, and the wobble all round, eat into the pool (shares of its half size); 0 = a plain oval.
uniform float ragged : hint_range(0.0, 1.0) = 0.0;
uniform float wobble : hint_range(0.0, 1.0) = 0.0;
// Bristles across the pool's half width.
uniform float bristles = 12.0;
// A different brush load for each fighter.
uniform float seed = 0.0;

// The brush's way across the floor (in the world, so the edge doesn't spin as the feet move).
const vec2 STROKE = vec2(0.94, 0.342);

// Where in the pool: 1 at the edge, along the world's axes. The edge is drawn in these, so it keeps its shape as the pool
// stretches with the feet and shrinks in a jump, instead of crawling.
varying vec2 at;

void vertex() {
	at = normalize(MODEL_MATRIX[0].xyz).xz * VERTEX.x + normalize(MODEL_MATRIX[2].xyz).xz * VERTEX.z;
}

float hash(float n) {
	return fract(sin(n * 127.1 + seed * 311.7) * 43758.5453);
}

// Noise along a line, 0..1.
float along(float x) {
	float i = floor(x), f = fract(x);
	return mix(hash(i), hash(i + 1.0), f * f * (3.0 - 2.0 * f));
}

void fragment() {
	float r = length(at);
	float u = dot(at, STROKE), v = dot(at, vec2(-STROKE.y, STROKE.x));
	float side = u > 0.0 ? 50.0 : 0.0;
	// Bristles: how short each one falls at its end, broad clumps and single hairs.
	float short_by = 0.6 * along(v * bristles * 0.35 + side) + 0.4 * along(v * bristles + side + 20.0);
	float end = smoothstep(0.35, 0.85, abs(u) / max(r, 1e-4));
	float turn = atan(at.y, at.x);
	float round_it = along((turn + PI) * 2.0 + 90.0) * smoothstep(0.0, 0.5, PI - abs(turn));   // (no seam at the back)
	float left = 1.0 - r - ragged * short_by * end - wobble * round_it;
	// The dry streaks between bristles, near the ends only.
	float hair = along(v * bristles * 1.7 + side + 140.0);
	float dry = left - ragged * 1.1 * smoothstep(0.62, 0.9, hair) * end;
	float ink_here = min(left, dry);
	ALBEDO = ink;
	ALPHA = clamp(ink_here / max(fwidth(ink_here), 1e-6) + 0.5, 0.0, 1.0);
}
