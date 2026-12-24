// An enemy drawn from their ink sheets, as the hero is from his (ink_hero.gdshader; Chan, 2026-12-21: "update enemies model the
// same way as the hero's"): scripts/enemy_sheets.py draws them flat, straight on from each side in the rest pose, and each spot
// of the model is looked up by where it sits at rest (CUSTOM0, CUSTOM1: FighterModelHero.cs). Paper and ink, and the hero's two flat
// greys where a sheet has them: shaved hair, the skillful enemy's sash and the shade in his robe (Chan, 2026-12-24).
// Shared by ink_foe.gdshader (the outside only) and ink_foe_cloth.gdshader (both sides).

#include "res://art/shaders/ink_sheets.gdshaderinc"

uniform vec3 paper : source_color;
uniform vec3 ink : source_color;
uniform vec3 pale : source_color;       // the hero's pale grey
uniform vec3 robe : source_color;       // and his darker one
uniform int figure = 111;

// A sheet's channels: red the lines (ink on paper, paper on black), green what is black, blue what is pale grey (green and
// blue together: the darker grey), alpha the fine marks (short
// folds in black cloth, the master's pattern and script), left out once a pixel is too big for them: black then stays one shape.
uniform sampler2D front_sheet : filter_linear, repeat_disable;
uniform sampler2D back_sheet : filter_linear, repeat_disable;
uniform sampler2D side_sheet : filter_linear, repeat_disable;
uniform sampler2D head_sheet : filter_linear, repeat_disable;

// One small flat emblem in a token's pigment, with an ink line round it (allowed for an enemy later: Chan, Q2; none yet). The mask
// shares the painting's UVs: white = the pigment, black = its ink line, clear = no emblem.
uniform sampler2D emblem : hint_default_transparent, filter_linear_mipmap;
uniform vec3 emblem_colour : source_color;

// Above their trousers' or robe's hem (metres up at rest) a surface facing sideways is drawn from the side.
uniform float side_from = 0.36;

// The sheets' layout, in metres: as scripts/enemy_sheets.py lays them out.
const vec2 SIDE_SIZE = vec2(1.20, 1.80), HEAD_SIZE = vec2(0.60, 0.72), HEAD_TILE = vec2(0.30, 0.36);
const float TOP = 1.80, SIDE_HALF = 0.30;
const float SIDE_TO = 1.375, SHOE_TO = 0.085, HEAD_FROM = 1.545, HEAD_HALF = 0.14, NECK_FROM = 1.505, NECK_HALF = 0.10;
const float BEARD_TO = 1.60, BEARD_FROM = 0.07;
// The fine marks show while a pixel covers less than this of them.
const float FINE_PX = 0.003;
const float ARM_OUT = 0.24, ARM_UP = 1.25, SLEEVE_OUT = 0.29, CLOTH_OUT = 0.09;

// ink_figures.gdshader tells the parts by number: the head, the fingers (122 to 124), black cloth.
const int HEAD = 10, FINGERS = 11, BLACK = 14;

// The 戒疤: six burn scars on the crown, two columns of three, the same on every enemy and never on the hero (Chan, 2026-12-24; laid
// out as on the skillful enemy's drawing). In metres at rest: how far each column is from the middle, the rows from front to back,
// a ring's radius and half its line. From afar a ring would blur away: a dot.
const float SCAR_OUT = 0.018, SCAR_ROWS[3] = {0.058, 0.033, 0.008}, SCAR = 0.0072, SCAR_LINE = 0.0013, SCAR_FROM = 1.74;

varying vec3 rest;
varying vec3 rest_normal;
varying flat int piece;
varying flat float far;     // 1 once a pixel covers more than FINE_PX of them, decided for the whole fighter at once

float scars() {
	float d = 1.0;
	for (int k = 0; k < 3; k++) d = min(d, length(vec2(abs(rest.x) - SCAR_OUT, rest.z - SCAR_ROWS[k])));
	return far > 0.5 ? SCAR - d : SCAR_LINE - abs(d - SCAR);
}

void vertex() {
	rest = CUSTOM0.xyz;
	rest_normal = CUSTOM1.xyz;
	piece = int(round(CUSTOM0.w));
	float pixel_m = 2.0 * abs(NODE_POSITION_VIEW.z / PROJECTION_MATRIX[1][1]) / VIEWPORT_SIZE.y;
	far = step(FINE_PX * length(MODEL_MATRIX[1].xyz), pixel_m);
}

// (seen: how squarely the sheet's eye looked at this spot, 1 straight on)
vec4 body_at(vec3 n, out float seen) {
	bool arm = (abs(rest.x) > ARM_OUT && rest.y > ARM_UP) || abs(rest.x) > SLEEVE_OUT;
	bool by_side = (rest.y > side_from && rest.y < SIDE_TO) || rest.y < SHOE_TO;
	// (near their widest the front's drawing has already turned the corner)
	// (a fold's inner face, turned toward the middle, isn't seen from the side)
	bool inner = n.x * rest.x < 0.0 && abs(rest.x) > 0.06;
	if (!arm && by_side && !inner && abs(n.x) > (abs(rest.x) > 0.20 ? 0.9 : 1.5) * abs(n.z)) {
		seen = abs(n.x);
		float across = n.x > 0.0 ? SIDE_HALF - rest.z : 3.0 * SIDE_HALF + rest.z;
		return texture(side_sheet, vec2(across, TOP - rest.y) / SIDE_SIZE);
	}
	seen = abs(n.z);
	// (cloth well before or behind the body is that side's, whichever way its folds turn)
	bool front = arm || abs(rest.z) < CLOTH_OUT ? n.z > 0.0 : rest.z > 0.0;
	vec2 uv = vec2((front ? rest.x : -rest.x) + 0.5 * BODY_SIZE.x, TOP - rest.y) / BODY_SIZE;
	return front ? texture(front_sheet, uv) : texture(back_sheet, uv);
}

vec4 head_at(vec3 n, out float seen) {
	seen = 1.0;
	vec2 tile = vec2(0.0);
	float across = rest.x;
	if (rest.z > 0.045 && rest.y < 1.72) {
		// The face, always as drawn from the front: an eye drawn from the side would be a sliver.
		seen = abs(n.z);
	} else if (abs(n.x) > (abs(rest.x) > 0.07 && rest.z < 0.01 ? 0.3 : 1.1) * abs(n.z)) {
		tile = vec2(n.x > 0.0 ? 0.0 : 1.0, 1.0);
		across = n.x > 0.0 ? -rest.z : rest.z;
	} else if (n.z < 0.0) {
		tile = vec2(1.0, 0.0);
		across = -rest.x;
	}
	return texture(head_sheet, (tile * HEAD_TILE + vec2(across + 0.5 * HEAD_TILE.x, TOP - rest.y)) / HEAD_SIZE);
}

void fragment() {
	vec3 n = normalize(rest_normal);
	float px = 0.5 * (length(dFdx(rest)) + length(dFdy(rest)));
	bool head = (rest.y > HEAD_FROM && abs(rest.x) < HEAD_HALF) || (rest.y > NECK_FROM && abs(rest.x) < NECK_HALF);
	float range = head ? HEAD_RANGE : RANGE, seen = 1.0;
	// (a sheet can't tell further than its range: far away, a pixel wider than this would reach past it)
	px = min(px, range / (0.55 + KEEP));
	vec4 d = metres(head ? head_at(n, seen) : body_at(n, seen), range);
	// Where they turn away from the sheet its drawing stretches round them: a line keeps its width, and tapers off at the edge.
	d.ra -= (head ? 0.0005 : 0.0014) * (1.0 / max(seen, 0.2) - 1.0);
	// (a sleeve's mouth, and the fine marks round a corner, would be smears)
	if (abs(rest.x) > SLEEVE_OUT && abs(n.x) > 0.55) d.ra = vec2(-range);
	if (seen < 0.45) d.a = -range;

	// (a beard's grey, from the front tile, isn't on the neck behind it)
	if ((head || abs(rest.x) < 0.04) && d.b > -range && rest.y > 1.44 && rest.y < BEARD_TO && rest.z > 0.0 && rest.z < BEARD_FROM) d.gb = vec2(-range);
	bool black = d.g > 0.0 && d.b <= 0.0;
	float mid = min(covers(d.g, px), covers(d.b, px)), dark = covers(d.g, px) - mid;
	if (FRONT_FACING) {
		float marks = max(lines(d.r + KEEP * px, px), far < 0.5 ? lines(d.a, px) : 0.0);
		dark = mix(dark, black ? 0.0 : 1.0, marks);
	}
	if (FRONT_FACING && rest.y > SCAR_FROM && rest_normal.y > 0.0) dark = max(dark, covers(scars() + KEEP * px, px));
	// (a crisper edge than one pixel's blend: paper and ink, with as little between as can be)
	dark = clamp(1.6 * (dark - 0.5) + 0.5, 0.0, 1.0);
	vec2 grey = clamp(1.6 * (vec2(covers(d.b, px), mid) - 0.5) + 0.5, 0.0, 1.0);
	ALBEDO = mix(mix(mix(paper, pale, grey.x), robe, grey.y), ink, dark);
	vec4 mark = texture(emblem, UV);
	if (mark.a > 0.5) ALBEDO = mark.r > 0.5 ? emblem_colour : ink;

	int is = figure + (piece > 0 ? FINGERS + piece - 1 : black ? BLACK : head ? HEAD : 0);
	ROUGHNESS = float(is) / 127.0;
}
