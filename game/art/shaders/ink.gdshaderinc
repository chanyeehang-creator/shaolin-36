// The ink look (docs/visual-update-plan.md, phase 1; 01-world.md): flat, no light on the body at all. Each tone of the model's
// painting becomes paper or ink by one threshold (Brand.cs, one per model; Chan, Q2 and Q30: the painting's own tones, never
// the light). The hero has a third flat tone: his robe's one grey (Q1). Shared by ink.gdshader (the outside only) and
// ink_cloth.gdshader (both sides). The colours come from Brand.cs, set by FighterModel.

uniform sampler2D tone : source_color, filter_linear_mipmap;
uniform vec3 paper : source_color;
uniform vec3 ink : source_color;
// Painted darker than this (as seen, 0 black .. 1 white) is ink.
uniform float ink_below : hint_range(0.0, 1.0) = 0.5;

// The hero's robe (robe_part: 0 none of this surface; 1 the trousers, where the vertex colour's red marks them; 2 all of it,
// the torn skirt; 3 the sash's tails, with ink_sash). In it: ink below robe_ink_below, the one robe grey above that, and, on the trousers
// only, paper from robe_paper_from up (the sash's white ties).
uniform int robe_part = 0;
uniform vec3 robe : source_color;
uniform float robe_ink_below : hint_range(0.0, 1.0) = 0.5;
uniform float robe_paper_from : hint_range(0.0, 1.0) = 1.0;
// The sash in solid ink, one large black shape: wound round his waist (the vertex colour's green), its knot (blue: the paper
// tones there) and its tails.
uniform bool ink_sash = false;

// The fighter's number, over the room's parts (1..100): FighterModel.Figure. The hero's head carries HEAD more, his skin SKIN more.
uniform int figure = 110;

// One small flat emblem in a token's pigment, with an ink line round it (allowed for an enemy later: Chan, Q2; none yet). The
// mask shares the painting's UVs: white = the pigment, black = its ink line, clear = no emblem.
uniform sampler2D emblem : hint_default_transparent, filter_linear_mipmap;
uniform vec3 emblem_colour : source_color;

// The developer tools' look (the hand and face studios and pose-shots: Chan, Q25, "leave them"): the painting's own greys, a
// hard light step, and the wind-up tell, as the game was drawn before the brand. Never on in the game.
uniform bool studio = false;
uniform sampler2D unlit : hint_default_black, filter_linear_mipmap;
uniform vec3 light_direction = vec3(0.35, -0.77, -0.53);
uniform float shadow : hint_range(0.0, 1.0) = 0.5;
uniform float step_at : hint_range(-1.0, 1.0) = 0.1;
uniform vec3 tell_color : source_color;
uniform float tell_amount : hint_range(0.0, 1.0) = 0.0;

varying vec3 world_normal;
// The hero's head piece (its UV2.x, the old outline's width, is under 1), numbered HEAD above the rest of him.
varying float head;
const int HEAD = 10;
// His bare skin (a model with a robe, outside it), numbered SKIN above: no fold lines there, so the bagua stays clear.
const int SKIN = 4;

void vertex() {
	head = UV2.x > 0.0 && UV2.x < 0.99 ? 1.0 : 0.0;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

// A painted tone as seen (0..1), from the linear value the texture gives.
float as_seen(float c) {
	return c <= 0.0031308 ? c * 12.92 : 1.055 * pow(c, 1.0 / 2.4) - 0.055;
}

// The painting made flat at one spot: ink, paper or the robe's grey, nothing between.
vec3 flat_at(vec2 uv, vec2 dx, vec2 dy, bool in_robe, vec2 in_sash) {
	float seen = as_seen(textureGrad(tone, uv, dx, dy).r);
	vec3 made = seen < ink_below ? ink : paper;
	if (in_robe) made = seen < robe_ink_below ? ink : (robe_part == 1 && seen >= robe_paper_from ? paper : robe);
	if (ink_sash && (robe_part == 3 || (robe_part == 1 && (in_sash.x > 0.5 || (in_sash.y > 0.5 && seen >= robe_paper_from))))) made = ink;
	vec4 mark = textureGrad(emblem, uv, dx, dy);
	if (mark.a > 0.5) made = mark.r > 0.5 ? emblem_colour : ink;
	return made;
}

vec3 studio_look(vec3 painted, bool front, vec3 normal, vec3 view, float no_step) {
	// Seen from behind (ink_cloth's insides), a face is lit as its inside: its normal turned round.
	vec3 facing = front ? world_normal : -world_normal;
	float lit = step(step_at, dot(normalize(facing), -normalize(light_direction)));
	vec3 inked = painted * mix(mix(shadow, 1.0, lit), 1.0, no_step);
	float rim = smoothstep(0.35, 0.8, 1.0 - clamp(dot(normalize(normal), normalize(view)), 0.0, 1.0));
	inked *= mix(vec3(1.0), tell_color, 0.55 * tell_amount);
	return mix(inked, tell_color, rim * tell_amount);
}

void fragment() {
	if (studio) {
		ALBEDO = studio_look(texture(tone, UV).rgb, FRONT_FACING, NORMAL, VIEW, texture(unlit, UV).r);
	} else {
		// Four spots in the pixel, each made flat first and then averaged: a thin painted line (a trigram's bar on his back)
		// stays a line from the fight camera. Averaged first, as a mipmap does, it would turn to grey and then to paper.
		bool in_robe = robe_part == 2 || (robe_part == 1 && COLOR.r > 0.5);
		vec2 dx = dFdx(UV), dy = dFdy(UV);
		vec2 fine_x = dx * 0.5, fine_y = dy * 0.5;
		vec3 flat_tone = flat_at(UV + dx * 0.125 + dy * 0.375, fine_x, fine_y, in_robe, COLOR.gb);
		flat_tone += flat_at(UV - dx * 0.125 - dy * 0.375, fine_x, fine_y, in_robe, COLOR.gb);
		flat_tone += flat_at(UV + dx * 0.375 - dy * 0.125, fine_x, fine_y, in_robe, COLOR.gb);
		flat_tone += flat_at(UV - dx * 0.375 + dy * 0.125, fine_x, fine_y, in_robe, COLOR.gb);
		ALBEDO = flat_tone * 0.25;
	}
	// Which fighter this is, for the pass that draws their lines (ink_figures.gdshader).
	bool skin = robe_part == 1 && COLOR.r <= 0.5;
	ROUGHNESS = float(figure + (head > 0.5 ? HEAD : skin ? SKIN : 0)) / 127.0;
}
