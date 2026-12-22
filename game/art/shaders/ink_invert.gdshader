// The Ink theme (README.md:32, 02-interface.md:49-51): the same page inverted, for pause, defeat, and the frozen frames of a
// perfect clash or a KO. A pass over the 3D world under the HUD (the HUD draws itself in its own Ink colours on top): each
// pixel is read as a Paper-theme colour and given its Ink-theme value from tokens.json, as Brand.cs copies them in.
// - Paper, ink and the greys between them (paper-shade, the rooms' washes, ink-pale, ink-faded, the hero's two greys, the anti-aliased edge of an
//   ink line on paper) lie on one line from paper to ink. Each tone keeps its place on that line, mapped piece by piece through
//   the neutral tokens, so every token lands on its own Ink value and an edge between two of them stays an edge, with no fringe.
// - A pigment, or a pigment's edge against paper or ink, becomes that pigment's Ink value over the background's Ink value.
// - Anything else (today's coloured placeholder sparks and hit flashes, Q10) keeps its hue: its place on the grey line is turned
//   over as above and its colour is laid back on top, as the pigments keep theirs in the Ink theme (a red glow stays red).
// All its colours are uniforms set by ArenaInk.cs from Brand.cs; it holds none of its own.
shader_type canvas_item;
render_mode unshaded;

const int NEUTRALS = 8;
const int PIGMENTS = 6;

uniform sampler2D screen : hint_screen_texture, filter_nearest, repeat_disable;
// The neutral tokens from paper to ink in the Paper theme, the same tokens in the Ink theme, and where each lies on the line.
uniform vec3 neutral_paper[NEUTRALS];
uniform vec3 neutral_ink[NEUTRALS];
uniform float neutral_at[NEUTRALS];
// The pigments in the Paper theme and in the Ink theme.
uniform vec3 pigment_paper[PIGMENTS];
uniform vec3 pigment_ink[PIGMENTS];
// How far (0-1 per channel, straight-line) a pixel may sit from every line above and still be read as on one.
uniform float match_tolerance;

void fragment() {
	vec3 c = texture(screen, SCREEN_UV).rgb;

	// On the line from paper to ink: where, and how far off it.
	vec3 paper = neutral_paper[0];
	vec3 axis = neutral_paper[NEUTRALS - 1] - paper;
	float t = clamp(dot(c - paper, axis) / dot(axis, axis), 0.0, 1.0);
	vec3 hue = c - (paper + axis * t);
	float best = length(hue);
	vec3 grey = neutral_ink[NEUTRALS - 1];
	for (int i = 1; i < NEUTRALS; i++) {
		if (t <= neutral_at[i]) {
			float k = (t - neutral_at[i - 1]) / max(neutral_at[i] - neutral_at[i - 1], 1e-5);
			grey = mix(neutral_ink[i - 1], neutral_ink[i], k);
			// (The warm tones bow a little off the straight line: measured from the line through them, they are on the page.)
			best = min(best, distance(c, mix(neutral_paper[i - 1], neutral_paper[i], k)));
			break;
		}
	}
	vec3 result = grey;

	// A pigment over paper or over ink (its own colour at the far end): the nearest of them, if nearer than the grey line.
	// Only looked for where the pixel has colour at all: most of the page is paper, ink and grey (this laptop: Chan's target).
	if (best > match_tolerance * 0.25)
	for (int p = 0; p < PIGMENTS; p++) {
		for (int b = 0; b < 2; b++) {
			int bg = b == 0 ? 0 : NEUTRALS - 1;
			vec3 from = neutral_paper[bg];
			vec3 span = pigment_paper[p] - from;
			float a = clamp(dot(c - from, span) / dot(span, span), 0.0, 1.0);
			float off = distance(c, from + span * a);
			if (off < best) {
				best = off;
				result = mix(neutral_ink[bg], pigment_ink[p], a);
			}
		}
	}

	if (best > match_tolerance) {
		// Not the page's colour at all: its grey turned over, its colour laid back on.
		result = clamp(grey + hue, 0.0, 1.0);
	}
	COLOR = vec4(result, 1.0);
}
