// A fighter's lines (01-world.md; docs/visual-update-plan.md, phase 2), a pass after the solid scene over the part of the
// screen the fighter covers (FigureLines.cs sets the rectangle):
// - the outer contour, stroke-figure, drawn just outside the silhouette: the same width on screen at any distance, with a
//   slight swell like a brush line (heavier below and to the right, lighter above);
// - inside it, stroke-line, a third as wide: where one part of the body lies in front of another (an arm across the chest) and
//   where cloth creases sharply (a sash's fold, a hem), so they stay sparse.
// The fighter's pixels are known by their number in the roughness (ink.gdshaderinc writes figure of 127), so one fighter in
// front of the other keeps its contour against them, and anything nearer the camera (a railing) is never drawn over.
shader_type spatial;
render_mode unshaded, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled, fog_disabled;

uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform sampler2D normal_tex : hint_normal_roughness_texture, filter_nearest, repeat_disable;
uniform vec3 ink : source_color;
uniform vec3 paper : source_color;
uniform int figure = 110;
// The rectangle of the screen to work on: left, top, right, bottom, 0..1.
uniform vec4 area = vec4(0.0, 0.0, 1.0, 1.0);
// Line weights on a screen design_height pixels tall; they scale with it and are never under one pixel (Brand.cs).
uniform float figure_px = 6.0;
uniform float line_px = 2.0;
uniform float design_height = 1080.0;
uniform float swell : hint_range(0.0, 1.0) = 0.25;
// The hero's head's contour against his body's (Brand.HeadLine).
uniform float head_width = 1.0;
// A crease: the surface turns by more than this (its cosine) across the line's own width, between two smooth sides (each
// turning by less than SMOOTH over the same width again). Round little shapes like fingers turn all the way: no lines there.
uniform float crease_cos = 0.5;
const float SMOOTH = 0.9;
// A part in front of another: it stands this far off the other's surface, metres. (More than a finger off the next one.)
uniform float overlap_m = 0.05;
// A fighter drawn from ink sheets also numbers his pieces, pieces_from to pieces_to. The hero (ink_hero.gdshader), from 101: the
// robe's panels (101 to 103), his fingers (104 to 106) and the sash's tails (107 to 109). The opponent (ink_foe.gdshaderinc):
// fingers (122 to 124) and black cloth (125). One piece gets a line against the next, whatever their depth;
// fingers only while a pixel covers less than finger_lines_m of him, and against his palm only standing FINGER_M off it.
uniform bool pieces = false;
uniform int pieces_from = 101;
uniform int pieces_to = 109;
uniform int fingers = 104;
uniform float finger_lines_m = 0.002;
// Lines where his cloth creases sharply. (An enemy's folds are all in their sheets.)
uniform bool creases = true;
const float FINGER_M = 0.006;
const int HERO_PIECES_END = 109, BLACK_CLOTH = 125;

// An ink mark (ink_mark.gdshader): nobody's number. Behind a fighter it stops short of the contour, so ink never runs into ink:
// paper this many contours wide is left between them.
const int MARK = 127;
const float PAPER_RIM = 0.7;

// ink.gdshaderinc numbers the hero's head and his bare skin this much higher.
const int HEAD = 10, SKIN = 4;
const int WAYS = 16;
// The ways round, and those half a step on (the graphics card is spared a sine and a cosine for each).
const vec2 ROUND[16] = { vec2(1.0000, 0.0000), vec2(0.9239, 0.3827), vec2(0.7071, 0.7071), vec2(0.3827, 0.9239), vec2(0.0000, 1.0000), vec2(-0.3827, 0.9239), vec2(-0.7071, 0.7071), vec2(-0.9239, 0.3827), vec2(-1.0000, 0.0000), vec2(-0.9239, -0.3827), vec2(-0.7071, -0.7071), vec2(-0.3827, -0.9239), vec2(-0.0000, -1.0000), vec2(0.3827, -0.9239), vec2(0.7071, -0.7071), vec2(0.9239, -0.3827) };
const vec2 BETWEEN[16] = { vec2(0.9808, 0.1951), vec2(0.8315, 0.5556), vec2(0.5556, 0.8315), vec2(0.1951, 0.9808), vec2(-0.1951, 0.9808), vec2(-0.5556, 0.8315), vec2(-0.8315, 0.5556), vec2(-0.9808, 0.1951), vec2(-0.9808, -0.1951), vec2(-0.8315, -0.5556), vec2(-0.5556, -0.8315), vec2(-0.1951, -0.9808), vec2(0.1951, -0.9808), vec2(0.5556, -0.8315), vec2(0.8315, -0.5556), vec2(0.9808, -0.1951) };
const vec2 HEAVY_SIDE = vec2(0.5, 0.866);   // on screen, y down
// The room just in front of a fighter (the floor before a foot) still takes the contour if it is at most this much nearer.
const float NEARER_M = 0.35;

void vertex() {
	// (clip space runs downward here, as the screen does)
	POSITION = vec4(mix(area.xy, area.zw, UV) * 2.0 - 1.0, 1.0, 1.0);
}

int figure_at(vec2 uv) {
	return int(round(textureLod(normal_tex, uv, 0.0).a * 127.0));
}

bool mine(int is) {
	return is == figure || is == figure + HEAD || is == figure + SKIN || (pieces && is >= pieces_from && is <= pieces_to);
}

bool finger(int is) {
	return is >= fingers && is < fingers + 3;
}

// His body, neither a loose piece of cloth nor a finger.
bool body(int is) {
	return is > HERO_PIECES_END && !finger(is);
}

// Whether the line between two of a fighter's pieces falls on this side of their edge (once only: on the one behind, or, side
// by side, on the lower number).
bool parted(int here_is, int there_is, float in_front, float metres_a_pixel) {
	if (here_is == there_is || (body(here_is) && body(there_is))) return false;
	bool by_finger = finger(here_is) || finger(there_is);
	if (by_finger && metres_a_pixel > finger_lines_m) return false;
	if (finger(here_is) != finger(there_is) && by_finger) return in_front > FINGER_M;
	// (where cloth and body pass through each other there is no edge to draw)
	bool cloth_by_body = body(here_is) != body(there_is);
	if (cloth_by_body && abs(in_front) < FINGER_M) return false;
	return abs(in_front) > FINGER_M ? in_front > 0.0 : here_is < there_is;
}

vec3 normal_at(vec2 uv) {
	return normalize(texture(normal_tex, uv).xyz * 2.0 - 1.0);
}

vec3 view_at(vec2 uv, mat4 inv_projection) {
	float depth = texture(depth_tex, uv).r;
	if (depth <= 0.0) return vec3(0.0, 0.0, -1e6);
	vec4 v = inv_projection * vec4(uv * 2.0 - 1.0, depth, 1.0);
	return v.xyz / v.w;
}

void fragment() {
	float scale = VIEWPORT_SIZE.y / design_height;
	vec2 pixel = 1.0 / VIEWPORT_SIZE;
	int here_is = figure_at(SCREEN_UV);
	vec3 here = view_at(SCREEN_UV, INV_PROJECTION_MATRIX);
	float line = 0.0;
	vec3 pen = ink;

	if (mine(here_is)) {
		float wide = max(round(line_px * scale), 1.0);
		vec3 normal = normal_at(SCREEN_UV);
		float metres_a_pixel = 2.0 * abs(here.z * INV_PROJECTION_MATRIX[1][1]) / VIEWPORT_SIZE.y;
		vec2 around[4] = { vec2(1.0, 0.0), vec2(0.0, 1.0), vec2(-1.0, 0.0), vec2(0.0, -1.0) };
		for (int i = 0; i < 4 && line < 1.0; i++) {
			vec2 step_uv = around[i] * pixel * wide;
			vec2 uv = SCREEN_UV + step_uv;
			int there_is = figure_at(uv);
			if (!mine(there_is)) continue;
			vec3 there = view_at(uv, INV_PROJECTION_MATRIX);
			// (small on screen, one step along his skin already dips this far: ask for more)
			float overlap = pieces ? max(overlap_m, 4.0 * wide * metres_a_pixel) : overlap_m;
			if (there.z > here.z && dot(there - here, normal) > overlap) line = 1.0;
			else if (pieces && parted(here_is, there_is, there.z - here.z, metres_a_pixel)) line = 1.0;
			else if (creases && i < 2 && here_is == figure) {   // (on cloth; a crease is inked on one side of it only)
				vec3 over = normal_at(uv);
				if (dot(normal, over) < crease_cos && dot(over, normal_at(uv + step_uv)) > SMOOTH
					&& dot(normal, normal_at(SCREEN_UV - step_uv)) > SMOOTH) line = 1.0;
			}
			// Black in front of black: the line between them is left in paper, as an ink drawing does.
			if (line > 0.0 && here_is == BLACK_CLOTH && there_is == BLACK_CLOTH) pen = paper;
		}
	} else {
		// Outside: is the fighter within the contour's width, some way round? At the far edge, half covered. (The figure's edge is
		// half a pixel out from its last pixel's middle, so a contour 6 wide reaches 6 from it, and half of one more.)
		float wide = max(figure_px * scale, 1.0);
		vec2 nearest = vec2(0.0);
		// Most of the picture is nowhere near the fighter, and close up it is a lot of picture (Chan's PC draws it with the
		// processor's own graphics): twelve looks round tell, eight as far as the contour can reach and four half way.
		bool near = false;
		float far = wide * (1.0 + swell) + 1.0;
		for (int i = 0; i < 8 && !near; i++) near = mine(figure_at(SCREEN_UV + ROUND[i * 2] * pixel * far));
		for (int i = 0; i < 4 && !near; i++) near = mine(figure_at(SCREEN_UV + ROUND[i * 4 + 2] * pixel * far * 0.5));
		for (int ring = 0; ring < 4 && near && line < 1.0; ring++) {
			for (int i = 0; i < WAYS && line < 1.0; i++) {
				vec2 way = (ring & 1) == 0 ? ROUND[(i + ring / 2) & 15] : BETWEEN[(i + ring / 2) & 15];
				float reach = wide * (1.0 + swell * dot(-way, HEAVY_SIDE));
				float out_by = ring == 0 ? reach * 0.33 : ring == 1 ? reach * 0.66 : ring == 2 ? reach : reach + 1.0;
				vec2 uv = SCREEN_UV + way * pixel * max(out_by, 1.0);
				int is = figure_at(uv);
				if (!mine(is) || (is == figure + HEAD && out_by > reach * head_width)) continue;
				line = ring < 3 ? 1.0 : 0.5;
				nearest = uv;
				if (ring == 3) break;
			}
		}
		if (line < 1.0 && here_is == MARK) {
			for (int i = 0; i < WAYS; i++) {
				vec2 uv = SCREEN_UV + ROUND[i] * pixel * wide * (1.0 + PAPER_RIM);
				if (!mine(figure_at(uv))) continue;
				pen = line > 0.0 ? mix(paper, ink, line) : paper;
				line = 1.0;
				nearest = uv;
				break;
			}
		}
		if (line > 0.0) {
			float theirs = -view_at(nearest, INV_PROJECTION_MATRIX).z, ours = -here.z;
			// The other fighter takes it only where they are behind; the room also a little in front.
			bool other = here_is > 100;
			if (ours < theirs - (other ? 0.0 : NEARER_M)) line = 0.0;
		}
	}

	if (line <= 0.0) discard;
	ALBEDO = pen;
	ALPHA = line;
}
