// The chamber's ink lines (Chan's sketches: a clean black line on every edge; 01-world.md), a screen-wide pass after the solid
// scene: it compares each pixel of the room with its neighbours and inks it where
// - two different parts meet (each part's number rides in the roughness: ink_room.gdshader writes 1..100 of 127),
// - the surface folds (a box's edge, where the normals turn sharply),
// - or the depth steps off the surface's plane (an outline against what lies behind).
// Detail is stroke-hair and the outer contours stroke-line, the same on screen at any distance, so the room stays lighter than
// the fighters. Only the room's pixels take lines: the fighters' are ink_figures.gdshader's; a room piece in front of a fighter
// is still outlined against them.
shader_type spatial;
render_mode unshaded, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled, fog_disabled;

uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform sampler2D normal_tex : hint_normal_roughness_texture, filter_nearest, repeat_disable;
uniform vec3 ink : source_color;   // Brand.Ink, set by ChamberRoom
// Beyond pale_beyond metres from the camera the line is the far scenery's paler ink (Brand.RoomPaleBeyondM; 0 = nowhere).
uniform vec3 pale : source_color;
uniform float pale_beyond = 0.0;
// Line weights on a screen design_height pixels tall; they scale with it and are never under one pixel (InkPage.cs).
uniform float hair_px = 1.0;
uniform float line_px = 2.0;
uniform float design_height = 1080.0;
// A fold: the faces turn by more than this (its cosine). A step: off the plane by this share of the distance.
uniform float fold_cos = 0.82;
uniform float step_share = 0.015;

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

// The part's number at uv (1..100 = a room part; 0 or 101..127 = something else or nothing). Godot gives the roughness here
// already decoded (0..1), so a part's number is its 127ths.
int part_at(vec2 uv) {
	return int(round(texture(normal_tex, uv).a * 127.0));
}

vec3 normal_at(vec2 uv) {
	return normalize(texture(normal_tex, uv).xyz * 2.0 - 1.0);
}

// The view-space position at uv; nothing drawn there = very far.
vec3 view_at(vec2 uv, mat4 inv_projection) {
	float depth = texture(depth_tex, uv).r;
	if (depth <= 0.0) return vec3(0.0, 0.0, -1e6);
	vec4 v = inv_projection * vec4(uv * 2.0 - 1.0, depth, 1.0);
	return v.xyz / v.w;
}

// The floor's part number here (ChamberRoom.FloorPart 0, written as 1).
const int FLOOR_PART = 1;

bool is_room(int part) {
	return part >= 1 && part <= 100;
}

void fragment() {
	int part = part_at(SCREEN_UV);
	if (!is_room(part)) discard;
	float scale = VIEWPORT_SIZE.y / design_height;
	float hair = max(round(hair_px * scale), 1.0), wide = max(round(line_px * scale), 1.0);
	vec2 pixel = 1.0 / VIEWPORT_SIZE;
	vec3 here = view_at(SCREEN_UV, INV_PROJECTION_MATRIX);
	vec3 normal = normal_at(SCREEN_UV);
	float far = -here.z;
	float line = 0.0;
	// Right and down neighbours only, so an edge is inked on one side of it.
	vec2 detail[2] = { vec2(1.0, 0.0), vec2(0.0, 1.0) };

	for (int i = 0; i < 2; i++) {
		vec2 uv = SCREEN_UV + detail[i] * pixel * hair;
		int other = part_at(uv);
		vec3 there = view_at(uv, INV_PROJECTION_MATRIX);
		if (!is_room(other)) {
			if (-there.z > far * (1.0 + step_share)) line = 1.0;   // a fighter (or nothing) behind this piece
			continue;
		}
		if (other != part) line = 1.0;
		else if (dot(normal, normal_at(uv)) < fold_cos) line = 1.0;
		else if (abs(dot(there - here, normal)) > far * step_share) line = 1.0;
	}

	// Outer contours: all four ways, wider, inked only on the nearer side of a step.
	vec2 around[4] = { vec2(1.0, 0.0), vec2(-1.0, 0.0), vec2(0.0, 1.0), vec2(0.0, -1.0) };
	for (int i = 0; i < 4 && line < 1.0; i++) {
		vec2 uv = SCREEN_UV + around[i] * pixel * wide;
		vec3 there = view_at(uv, INV_PROJECTION_MATRIX);
		if (-there.z > far * (1.0 + 4.0 * step_share) + 0.05) line = 1.0;
	}

	if (line < 0.5) discard;
	// (the floor's own lines stay ink: ink-pale is for what a fighter can't reach, 01-world.md)
	ALBEDO = pale_beyond > 0.0 && far > pale_beyond && part != FLOOR_PART ? pale : ink;
	ALPHA = 1.0;
}
