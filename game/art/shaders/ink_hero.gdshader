// 智诛 drawn from his ink sheets (Chan, 2026-12-21: bring back the detail, every mark a deliberate line or flat shape):
// scripts/hero_sheets.py draws him flat, straight on from each side in his rest pose, and here each spot of the model is looked
// up by where it sits on him at rest (CUSTOM0, CUSTOM1: FighterModelHero.cs), whatever the pose. A sheet's channels are
// distances to the edge of a shape, so every edge is clean at any size, and lines are kept from thinning out far away.
// No light, no gradient: paper, ink and the hero's two greys (Brand.cs) only. For the hero alone.
shader_type spatial;
render_mode unshaded, specular_disabled;

#include "res://art/shaders/ink_sheets.gdshaderinc"

uniform vec3 paper : source_color;
uniform vec3 ink : source_color;
uniform vec3 robe : source_color;
uniform vec3 pale : source_color;
uniform int figure = 110;

// What this surface is: 0 his body and head, 1 the torn robe's panels, 2 the sash's tails.
uniform int part = 0;

uniform sampler2D front_sheet : filter_linear, repeat_disable;
uniform sampler2D back_sheet : filter_linear, repeat_disable;
uniform sampler2D side_sheet : filter_linear, repeat_disable;
uniform sampler2D head_sheet : filter_linear, repeat_disable;
// (this one's channels are the shares of its four flat tones: ink, the robe grey, the pale grey, paper)
uniform sampler2D robe_sheet : filter_linear, repeat_disable;

// The sheets' layout, in metres: as scripts/hero_sheets.py lays them out.
const vec2 SIDE_SIZE = vec2(1.90, 1.80), HEAD_SIZE = vec2(0.60, 0.56);
const vec2 HEAD_TILE = vec2(0.30, 0.28);
const float HEAD_TOP = 1.80, SIDE_HALF = 0.30, TAILS_AT = 1.20, TAILS_LEFT = -0.16, TAILS_TOP = 0.92;
const float FOOT_LEFT[2] = { -0.37, 0.15 };
const float FOOT_FRONT = 0.22, FOOT_AT = 0.40;
const vec4 ROBE_UV = vec4(0.42, 0.806, 0.574, 0.188);       // where the panels' UVs lie in the body's painting

// ink_figures.gdshader tells the parts by number: the head, his skin, and the pieces from 101 (the robe's, fingers, tails).
const int HEAD = 10, SKIN = 4;

varying vec3 rest;
varying vec3 rest_normal;
varying flat int piece;
varying flat float head;

void vertex() {
	rest = CUSTOM0.xyz;
	rest_normal = CUSTOM1.xyz;
	piece = int(round(CUSTOM0.w));
	head = UV2.x > 0.0 && UV2.x < 0.99 ? 1.0 : 0.0;
}

// (seen: how squarely the sheet's eye looked at this spot, 1 straight on)
vec4 body_at(vec3 n, out float seen) {
	if (rest.y < 0.08 && n.y > 0.3 && rest.z > 0.02) {
		int foot = rest.x < 0.0 ? 0 : 1;
		seen = 1.0;
		return texture(side_sheet, vec2(TAILS_AT + rest.x - FOOT_LEFT[foot], FOOT_AT * float(1 + foot) + FOOT_FRONT - rest.z) / SIDE_SIZE);
	}
	bool arm = abs(rest.x) > 0.24 && rest.y > 1.25;
	if (!arm && rest.y > 0.60 && rest.y < 1.48 && abs(n.x) > 1.5 * abs(n.z)) {
		seen = abs(n.x);
		float across = n.x > 0.0 ? SIDE_HALF - rest.z : 3.0 * SIDE_HALF + rest.z;
		return texture(side_sheet, vec2(across, BODY_SIZE.y - rest.y) / SIDE_SIZE);
	}
	seen = abs(n.z);
	float across = (n.z > 0.0 ? rest.x : -rest.x) + 0.5 * BODY_SIZE.x;
	vec2 uv = vec2(across, BODY_SIZE.y - rest.y) / BODY_SIZE;
	return n.z > 0.0 ? texture(front_sheet, uv) : texture(back_sheet, uv);
}

vec4 head_at(vec3 n) {
	vec2 tile = vec2(0.0);
	float across = rest.x;
	if (abs(rest.x) > 0.066 && length(vec2((rest.z + 0.037) / 0.024, (rest.y - 1.646) / 0.036)) < 1.0
			&& (n.z > 0.0 || abs(n.x) > 1.2 * abs(n.z))) {
		// An ear, as drawn from the side but for its back: split between two drawings it fell to pieces.
		tile = vec2(rest.x > 0.0 ? 0.0 : 1.0, 1.0);
		across = rest.x > 0.0 ? -rest.z : rest.z;
	} else if ((rest.z > 0.045 && rest.y < 1.72) || (rest.y < 1.575 && rest.z > 0.0 && abs(rest.x) < 0.03)) {
		// His face (and the dark under his chin), always as drawn from the front: an eye drawn from the side would be a sliver.
	} else if (abs(n.x) > (abs(rest.x) > 0.07 && rest.z < 0.01 ? 0.3 : 1.1) * abs(n.z)) {
		tile = vec2(n.x > 0.0 ? 0.0 : 1.0, 1.0);
		across = n.x > 0.0 ? -rest.z : rest.z;
	} else if (n.z < 0.0) {
		tile = vec2(1.0, 0.0);
		across = -rest.x;
	}
	return texture(head_sheet, (tile * HEAD_TILE + vec2(across + 0.5 * HEAD_TILE.x, HEAD_TOP - rest.y)) / HEAD_SIZE);
}

// The torn robe's old painted strokes: the strongest of the four tones at a spot.
vec3 strongest(vec2 uv) {
	vec4 t = texture(robe_sheet, uv);
	if (t.x >= max(t.y, max(t.z, t.w))) return ink;
	if (t.y >= max(t.z, t.w)) return robe;
	return t.z >= t.w ? pale : paper;
}

void fragment() {
	vec3 n = normalize(rest_normal);
	float px = 0.5 * (length(dFdx(rest)) + length(dFdy(rest)));
	bool cloth = part > 0 || (rest.y > 0.63 && rest.y < 1.12 && head < 0.5);
	vec3 tone = paper;
	vec4 d;
	// (a sheet can't tell further than its range: far away, a pixel wider than this would reach past it)
	px = min(px, (head > 0.5 ? HEAD_RANGE : RANGE) / (0.55 + KEEP));
	if (part == 1) {
		vec2 uv = (UV - ROBE_UV.xy) / ROBE_UV.zw;
		vec2 dx = dFdx(uv), dy = dFdy(uv);
		tone = 0.25 * (strongest(uv + dx * 0.125 + dy * 0.375) + strongest(uv - dx * 0.125 - dy * 0.375)
			+ strongest(uv + dx * 0.375 - dy * 0.125) + strongest(uv - dx * 0.375 + dy * 0.125));
		d = vec4(-1.0);
	} else if (part == 2) {
		d = metres(texture(side_sheet, vec2(TAILS_AT + rest.x - TAILS_LEFT, TAILS_TOP - rest.y) / SIDE_SIZE), RANGE);
	} else if (head > 0.5) {
		// (the shaved hair, and the iris)
		d = metres(head_at(n), HEAD_RANGE);
		tone = mix(tone, pale, covers(d.b, px));
		tone = mix(tone, robe, covers(d.g, px));
		d.b = -1.0;
		// The nose's line on its left side (the sheet's last channel), only when he is seen from his left: the way to the eye in his
		// rest pose, from how the spot lies on the screen and on him.
		vec3 rx = dFdx(rest), ry = dFdy(rest), vx = dFdx(VERTEX), vy = dFdy(VERTEX);
		mat3 on_screen = mat3(vx, vy, normalize(cross(vx, vy))), on_him = mat3(rx, ry, normalize(cross(rx, ry)));
		float from_left = (on_him * (inverse(on_screen) * normalize(-VERTEX))).x;
		d.a -= 0.006 * (1.0 - smoothstep(0.25, 0.4, from_left));
	} else {
		float seen;
		d = metres(body_at(n, seen), RANGE);
		// Where he turns away from the sheet its drawing stretches round him: a line keeps its width, and tapers off at the edge.
		if (!cloth) d.r -= 0.0020 * (1.0 / max(seen, 0.2) - 1.0);
		tone = mix(tone, robe, covers(d.g, px));
	}
	// A small shade shape on cloth: ink on the robe grey, the pale grey on paper.
	tone = mix(tone, d.g > 0.0 ? ink : pale, covers(d.b, px));
	tone = mix(tone, ink, lines(d.r + KEEP * px, px));
	tone = mix(tone, ink, lines(d.a, px));
	ALBEDO = tone;

	int is = figure + (head > 0.5 ? HEAD : cloth ? 0 : SKIN);
	if (part == 1) is = 101 + (piece - 1) % 3;
	else if (part == 2) is = 106 + piece;
	else if (piece > 0) is = 103 + piece;
	ROUGHNESS = float(is) / 127.0;
}
