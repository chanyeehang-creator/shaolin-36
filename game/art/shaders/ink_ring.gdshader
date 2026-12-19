// A wind-up ring on the floor round an attacker's feet (WindUpRing.cs; the brand's 03-combat-ink.md and its WindUpCue
// specimen). It draws itself clockwise (seen from above) from the point facing the opponent, the quad's -Z, and closes as the
// strike comes out; a short ink tick marks where. Line widths are in screen pixels, the same at any distance, like the fighters' contour.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform vec3 ink : source_color;
uniform vec3 colour : source_color;
// The ring's radius and the quad's half width, metres.
uniform float radius = 0.85;
uniform float half_width = 1.0;
// How far round it is drawn, 0..1, and how far broken up, 0 whole .. 1 gone (dry-brush gaps).
uniform float drawn : hint_range(0.0, 1.0) = 0.0;
uniform float broken : hint_range(0.0, 1.0) = 0.0;
// Line weights on a screen design_height pixels tall; they scale with it, never under one pixel.
uniform float ring_px = 4.0;
uniform float design_height = 1080.0;
// A brush stroke (heavy, grab): the width swells and thins round the ring, as in the specimen; else an even line.
uniform bool brush = false;
// A second ring inside, this share of the radius (0 = none): drawn along with the first (energy), or whole (a Qi strike's).
uniform float inner = 0.0;
uniform bool inner_whole = false;
uniform vec3 inner_colour : source_color;
uniform float inner_px = 4.0;
// A solid centre, this share of the radius (0 = none): a grab's flash.
uniform float centre = 0.0;
// The tick where the ring will close: its width, and how far it reaches either side of the ring.
uniform float tick_px = 2.0;
uniform float tick_reach_px = 8.0;

// The specimen's brush, a share of the full weight every twelfth of the way round. (The specimen is drawn 72% round; the last
// three carry its wave on to a thin end.)
const float BRUSH[13] = { 0.17, 0.40, 0.77, 0.98, 0.89, 0.66, 0.37, 0.48, 0.62, 0.70, 0.60, 0.38, 0.17 };

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

float brush_width(float t) {
	float at = clamp(t, 0.0, 1.0) * 12.0;
	int i = min(int(at), 11);
	return mix(BRUSH[i], BRUSH[i + 1], smoothstep(0.0, 1.0, at - float(i)));
}

void fragment() {
	vec2 p = (UV * 2.0 - 1.0) * half_width;   // metres: x to the right, y back (so -y faces the opponent)
	float round_by = fract(atan(p.x, -p.y) / TAU);
	float out_by = length(p);
	float scale = VIEWPORT_SIZE.y / design_height;
	// Metres on the floor to pixels on screen, here.
	mat2 to_screen = inverse(mat2(dFdx(p), dFdy(p)));
	float per_pixel = max(length(vec2(dFdx(out_by), dFdy(out_by))), 1e-6);

	float wide = max(ring_px * scale, 1.0) * (brush ? brush_width(round_by) : 1.0);
	float from_ring = (out_by - radius) / per_pixel;
	// The pen's end, where the line is now: round, and thinning to a point for a brush.
	float head_angle = drawn * TAU;
	float from_head = length(to_screen * (p - radius * vec2(sin(head_angle), -cos(head_angle))));
	float laid = step(round_by, drawn) * (drawn > 0.0 ? 1.0 : 0.0);
	if (brush && drawn < 1.0) wide *= mix(0.25, 1.0, smoothstep(0.0, 1.5 * ring_px * scale, from_head));
	float line = laid * clamp(wide * 0.5 + 0.5 - abs(from_ring), 0.0, 1.0);

	// Dry brush: short streaks along the ring drop out, more and more.
	if (broken > 0.0) {
		float row = floor((from_ring / max(wide, 1.0) + 0.5) * 4.0);
		float streak = hash(vec2(floor(round_by * 46.0 + 3.0 * hash(vec2(row, 7.0))), row));
		line *= step(broken, streak);
	}
	vec3 made = colour;
	float shown = line;

	if (inner > 0.0) {
		float inner_wide = max(inner_px * scale, 1.0);
		float second = (inner_whole ? 1.0 : laid) * clamp(inner_wide * 0.5 + 0.5 - abs(out_by - radius * inner) / per_pixel, 0.0, 1.0);
		if (broken > 0.0) second *= step(broken, hash(vec2(floor(round_by * 37.0), 19.0)));
		if (second > shown) {
			made = inner_colour;
			shown = second;
		}
	}
	if (centre > 0.0 && broken <= 0.0) {
		float solid = clamp((radius * centre - out_by) / per_pixel + 0.5, 0.0, 1.0);
		if (solid > shown) {
			made = colour;
			shown = solid;
		}
	}
	// The tick, over the ring.
	if (broken <= 0.0 && p.y < 0.0) {
		float across = abs(p.x) / max(length(vec2(dFdx(p.x), dFdy(p.x))), 1e-6);
		float tick = clamp(max(tick_px * scale, 1.0) * 0.5 + 0.5 - across, 0.0, 1.0)
			* clamp(tick_reach_px * scale + 0.5 - abs(from_ring), 0.0, 1.0);
		made = mix(made, ink, tick);
		shown = max(shown, tick);
	}
	if (shown <= 0.0) discard;
	ALBEDO = made;
	ALPHA = shown;
}
