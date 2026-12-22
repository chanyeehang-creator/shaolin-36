// The chamber's paint (ChamberRoom.cs; the environment brief, 2026-12-22). Every surface is one of five flat tones: paper, three
// warm washes, ink. A face turned away from the room's one sun, or in something's cast shadow, goes one step darker; the step is
// always hard-edged, and nothing is graded. The cast shadows are a picture drawn once when the room is built (RoomShadow.cs).
// The black lines are drawn over it by ink_lines.gdshader.
//
// What each vertex carries (ChamberRoom.Piece):
// - COLOR.r: its tone, 1 paper, 0.75 wash-pale, 0.5 wash-mid, 0.25 wash-dark, 0 ink; COLOR.g: a seed, different for each piece.
// - UV: the pattern's own coordinates, in metres (grain) or 0..1 across a face (writing).
// - UV2.x: the part's number for the line pass (written as roughness, see ink_lines.gdshader); UV2.y: the pattern kind.
shader_type spatial;
render_mode specular_disabled, ambient_light_disabled, shadows_disabled;

#include "res://art/shaders/ink_page.gdshaderinc"

// The washes between paper and ink (Brand.cs).
uniform vec3 wash_pale : source_color;
uniform vec3 wash_mid : source_color;
uniform vec3 wash_dark : source_color;
// The shadow picture (RoomShadow.cs): how far along the sunlight the first thing is, its axes (dots per metre) and the dot at the
// room's middle; the way the light travels.
uniform sampler2D shadow_picture : filter_nearest, repeat_disable;
uniform vec3 shadow_across;
uniform vec3 shadow_up;
uniform vec2 shadow_middle;
uniform vec2 shadow_dot;   // one dot, as a share of the picture
uniform vec3 sun_travel;
// A face whose slant to the sun (its cosine) is under this is turned away.
const float TURNED_AWAY = 0.05;
// Off the surface before looking up its shadow (metres), so a face never shades itself.
const float LIFT = 0.03;
// A hanging scroll's strokes (scripts/room_carvings.py), and the border band's two edges (metres from the room's middle).
uniform sampler2D writing : filter_linear_mipmap, repeat_disable;
uniform vec2 border;
// The Buddha's paper lines (scripts/buddha_lines.py).
uniform sampler2D statue_lines : filter_linear_mipmap, repeat_disable, hint_default_black;

// The floor's stone slabs (metres: along the far wall, across it), laid in staggered rows.
uniform vec2 slab = vec2(2.0, 1.8);

// (GRAIN marks timber, VOID the dark beyond a door: plain tones for now.)
const int PLAIN = 0, GRAIN = 1, FLOOR = 2, SCROLL_END = 3, BORDER = 4, WRITING = 5, VOID = 6, STATUE = 7, BRICK = 8;

varying vec3 world_pos;
// Worked out at each corner, so a pixel only blends them: the surface's tone in the light and one step down, how it faces the
// sun, and where it lies in the shadow picture (dots, and metres along the light).
varying flat vec3 lit;
varying flat vec3 shaded;
varying flat float can_darken;
varying float sunward;
varying vec3 shadow_at;

vec3 tone(int steps) {
	return steps <= 0 ? paper : steps == 1 ? wash_pale : steps == 2 ? wash_mid : steps == 3 ? wash_dark : ink;
}

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 facing = normalize(MODEL_NORMAL_MATRIX * NORMAL);
	sunward = -dot(facing, sun_travel);
	vec3 lifted = world_pos + facing * LIFT;
	shadow_at = vec3(vec2(dot(lifted, shadow_across), dot(lifted, shadow_up)) + shadow_middle - 0.5, dot(lifted, sun_travel) - LIFT);
	// One step down, but light alone never makes wash-dark or ink: those are chosen.
	int steps = int(round((1.0 - COLOR.r) * 4.0));
	can_darken = steps < 2 ? 1.0 : 0.0;
	lit = tone(steps);
	shaded = tone(steps < 2 ? steps + 1 : steps);
}

// 1 in a cast shadow: is something nearer the sun at this spot's dot of the picture? The four dots round the spot nearly always
// agree, and then that is the answer. Where they don't, an edge runs through: the sixteen dots round it are blended (weights of a
// smooth hump), which irons out the dots' own staircase, and the line between lit and shaded is drawn hard, one pixel wide.
// p: the spot in dots; soft: how much the blend changes from one pixel to the next.
float in_shadow(vec2 p, float far, float soft) {
	vec2 corner = floor(p), f = p - corner;
	float four = dot(step(textureGather(shadow_picture, (corner + 1.0) * shadow_dot), vec4(far)), vec4(1.0));
	if (four < 0.5) return 0.0;
	if (four > 3.5) return 1.0;
	vec2 g = 1.0 - f;
	// (a cubic hump: how much each of the four columns, and rows, counts)
	vec4 wx = vec4(g.x * g.x * g.x, 4.0 - 3.0 * f.x * f.x * (2.0 - f.x), 4.0 - 3.0 * g.x * g.x * (2.0 - g.x), f.x * f.x * f.x) / 6.0;
	vec4 wy = vec4(g.y * g.y * g.y, 4.0 - 3.0 * f.y * f.y * (2.0 - f.y), 4.0 - 3.0 * g.y * g.y * (2.0 - g.y), f.y * f.y * f.y) / 6.0;
	float dark = 0.0;
	for (int j = 0; j < 2; j++)
		for (int i = 0; i < 2; i++) {
			// textureGather gives (left, top), (right, top), (right, bottom), (left, bottom) with "top" the higher row.
			vec4 s = step(textureGather(shadow_picture, (corner + vec2(float(i), float(j)) * 2.0) * shadow_dot), vec4(far));
			vec2 cx = i == 0 ? wx.xy : wx.zw, cy = j == 0 ? wy.xy : wy.zw;
			dark += cy.y * (s.x * cx.x + s.y * cx.y) + cy.x * (s.w * cx.x + s.z * cx.y);
		}
	return clamp((dark - 0.5) / soft + 0.5, 0.0, 1.0);
}

// One joint between two slabs, from corner to corner: a stretch of it that starts at one of the corners (so the slabs can be
// read), as long as that joint's number says; a few have none.
// t: 0..1 along the joint; which: the joint's own number.
float broken(float t, vec2 which) {
	vec2 r = fract(sin(vec2(dot(which, vec2(12.9898, 78.233)), dot(which, vec2(39.346, 11.135)))) * 43758.5453);
	return r.y < 0.1 ? 0.0 : step(r.x < 0.5 ? t : 1.0 - t, 0.45 + 0.5 * r.y);
}

void fragment() {
	int kind = int(UV2.y + 0.5);
	float black = 0.0;
	float shade = 1.0 - past(sunward, TURNED_AWAY);
	vec2 moved = fwidth(shadow_at.xy);
	// (Only where a shadow can show: a face in the sun, laid in a tone that light can darken.)
	if (can_darken * (1.0 - shade) > 0.0)
		shade = max(shade, in_shadow(shadow_at.xy, shadow_at.z, clamp(0.6 * max(moved.x, moved.y), 0.05, 1.0)));

	if (kind == FLOOR) {
		// One quiet pattern: large stone slabs in staggered rows, short broken hair lines at the joints.
		vec2 p = world_pos.zx / slab;   // along the far wall, then across
		float row = floor(p.y), seam = round(p.y);
		float along = p.x + 0.5 * mod(row, 2.0), column = round(along);
		vec2 per_pixel = fwidth(world_pos.zx);
		black = stroke((along - column) * slab.x, per_pixel.x, hair_px, VIEWPORT_SIZE.y) * broken(p.y - row, vec2(column, row));
		black = max(black, stroke((p.y - seam) * slab.y, per_pixel.y, hair_px, VIEWPORT_SIZE.y) * broken(fract(p.x * 2.0), vec2(floor(p.x * 2.0) + 57.0, seam)));
	} else if (kind == BORDER) {
		// The band's two ink lines, along its edges.
		vec2 d = abs(world_pos.xz);
		float out_from_middle = max(d.x, d.y), per_pixel = d.x > d.y ? fwidth(world_pos.x) : fwidth(world_pos.z);
		black = max(stroke(out_from_middle - border.x, per_pixel, 2.0 * line_px, VIEWPORT_SIZE.y),
				stroke(out_from_middle - border.y, per_pixel, 2.0 * line_px, VIEWPORT_SIZE.y));
	} else if (kind == SCROLL_END) {
		// A rolled scroll seen end on: its dark middle, and a turn of the paper round it while there is room to see one.
		float r = length(UV), per_pixel = fwidth(r);
		black = 1.0 - past(r, 0.2);
		if (per_pixel < 0.16) black = max(black, stroke(r - 0.58, per_pixel, hair_px, VIEWPORT_SIZE.y));
	} else if (kind == BRICK) {
		// Courses of long stones, each half a stone on from the last, their joints short broken hair lines like the floor's.
		vec2 p = UV / vec2(0.62, 0.22), per_pixel = fwidth(UV);
		float row = floor(p.y), seam = round(p.y), along = p.x + 0.5 * mod(row, 2.0), column = round(along);
		black = stroke((along - column) * 0.62, per_pixel.x, hair_px, VIEWPORT_SIZE.y) * broken(p.y - row, vec2(column, row + 31.0));
		black = max(black, stroke((p.y - seam) * 0.22, per_pixel.y, hair_px, VIEWPORT_SIZE.y) * broken(fract(p.x), vec2(floor(p.x) + 91.0, seam)));
	} else if (kind == WRITING) {
		black = 1.0 - past(texture(writing, UV).r, 0.5);
	}

	vec3 colour = mix(lit, shaded, shade);
	colour = mix(colour, ink, black);
	if (kind == STATUE) colour = mix(colour, paper, past(texture(statue_lines, UV).r, 0.5));
	ALBEDO = colour;
	EMISSION = colour;
	SPECULAR = 0.0;
	METALLIC = 0.0;
	// The part's number for the line pass: roughness level 1..100 (ink_lines.gdshader).
	ROUGHNESS = (floor(UV2.x + 0.5) + 1.0) / 127.0;
}

void light() {
	if (!LIGHT_IS_DIRECTIONAL) DIFFUSE_LIGHT += flash(LIGHT_COLOR, dot(NORMAL, LIGHT), ATTENUATION);
}
