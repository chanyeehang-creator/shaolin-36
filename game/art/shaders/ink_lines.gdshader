// The chamber's ink lines (Chan's sketches: a clean black line on every edge). A screen-wide pass after the solid scene:
// it compares each pixel of the room with its neighbours and inks it where
// - two different parts meet (each part's number rides in the roughness: ink_room.gdshader writes level 1..100),
// - the surface folds (a box's edge, where the normals turn sharply),
// - or the depth steps off the surface's plane (an outline against what lies behind).
// Detail lines are one pixel (at 720 lines; wider screens scale), outer contours wider, as in 姜云行's 白描. Only the
// room's pixels take lines: the fighters keep their own (the hero's ink outline), so they are never drawn over; a room
// piece in front of a fighter is still outlined against them.
shader_type spatial;
render_mode unshaded, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled, fog_disabled;

uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform sampler2D normal_tex : hint_normal_roughness_texture, filter_nearest, repeat_disable;
uniform vec3 ink : source_color;   // Brand.Ink, set by ChamberRoom
// The fine line's width and the contour's, in pixels at 720 lines.
uniform float detail_px = 1.0;
uniform float contour_px = 2.0;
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

bool is_room(int part) {
	return part >= 1 && part <= 100;
}

void fragment() {
	int part = part_at(SCREEN_UV);
	if (!is_room(part)) discard;
	float scale = max(VIEWPORT_SIZE.y / 720.0, 1.0);
	vec2 pixel = 1.0 / VIEWPORT_SIZE;
	vec3 here = view_at(SCREEN_UV, INV_PROJECTION_MATRIX);
	vec3 normal = normal_at(SCREEN_UV);
	float far = -here.z;
	float line = 0.0;

	// Detail: right and down neighbours only, so each edge is inked on one side, one pixel wide.
	vec2 detail[2] = { vec2(1.0, 0.0), vec2(0.0, 1.0) };
	for (int i = 0; i < 2; i++) {
		vec2 uv = SCREEN_UV + detail[i] * pixel * round(detail_px * scale);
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

	// Contour: all four ways, wider, inked only on the nearer side of a step.
	vec2 around[4] = { vec2(1.0, 0.0), vec2(-1.0, 0.0), vec2(0.0, 1.0), vec2(0.0, -1.0) };
	for (int i = 0; i < 4 && line < 1.0; i++) {
		vec2 uv = SCREEN_UV + around[i] * pixel * round(contour_px * scale);
		vec3 there = view_at(uv, INV_PROJECTION_MATRIX);
		if (-there.z > far * (1.0 + 4.0 * step_share) + 0.05) line = 1.0;
	}

	if (line < 0.5) discard;
	ALBEDO = ink;
	ALPHA = 1.0;
}
