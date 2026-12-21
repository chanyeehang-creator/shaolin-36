// The chamber's ink paint (ChamberRoom.cs; docs/visual-update-plan.md, phase 1). Every surface is paper or ink, decided by one
// threshold on its tone (01-world.md: "Light is binary"); the sun changes nothing. The black lines are drawn over it by
// ink_lines.gdshader.
//
// What each vertex carries (ChamberRoom.Piece):
// - COLOR.r: the tone it was laid out in (0 ink black .. 1 paper white); COLOR.g: a seed, different for each piece.
// - UV: the pattern's own coordinates, in metres (grain, floor) or 0..1 across a face (carvings, books, lanterns).
// - UV2.x: the part's number for the line pass (written as roughness, see ink_lines.gdshader); UV2.y: the pattern kind.
shader_type spatial;
render_mode specular_disabled, ambient_light_disabled, shadows_disabled;

#include "res://art/shaders/ink_page.gdshaderinc"

// A surface laid out darker than this is ink, the rest paper (Brand.RoomInkBelow).
uniform float ink_below : hint_range(0.0, 1.0) = 0.5;
// Beyond pale_beyond metres from the camera the ink is the far scenery's ink-pale (Brand.RoomPaleBeyondM; 0 = nowhere), as in
// ink_lines.gdshader.
uniform vec3 pale : source_color;
uniform float pale_beyond = 0.0;
uniform sampler2D board_carving : filter_linear_mipmap, repeat_disable;
uniform sampler2D panel_carving : filter_linear_mipmap, repeat_disable;

// The floor's stone slabs (metres: along the far wall, across it), laid in staggered rows as in the sketches.
uniform vec2 slab = vec2(1.35, 0.9);

// (GRAIN marks timber, VOID the dark beyond a door, GLOW a window's paper, BOOK a spine: plain paper or ink for now.)
const int PLAIN = 0, GRAIN = 1, FLOOR = 2, SCROLL_END = 3, BOARD = 4, PANEL = 5, LANTERN = 6, VOID = 7, GLOW = 8, BOOK = 9;

varying vec3 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	int kind = int(UV2.y + 0.5);
	float black = 1.0 - step(ink_below, COLOR.r);

	if (kind == FLOOR) {
		// One quiet pattern: stone slabs in staggered rows, hair lines at the joints.
		vec2 p = world_pos.zx / slab;   // along the far wall, then across
		float row = floor(p.y);
		float along = p.x + 0.5 * mod(row, 2.0);
		float joint_along = (along - round(along)) * slab.x;   // metres from the nearest joint
		float joint_across = (p.y - round(p.y)) * slab.y;
		vec2 per_pixel = fwidth(world_pos.zx);
		black = max(black, stroke(joint_along, per_pixel.x, hair_px, VIEWPORT_SIZE.y));
		black = max(black, stroke(joint_across, per_pixel.y, hair_px, VIEWPORT_SIZE.y));
	} else if (kind == SCROLL_END) {
		// A rolled scroll seen end on: the rod's dark end in the middle.
		black = max(black, 1.0 - past(length(UV), 0.24));
	} else if (kind == BOARD || kind == PANEL) {
		float carved = kind == BOARD ? texture(board_carving, UV).r : texture(panel_carving, UV).r;
		black = max(black, 1.0 - past(carved, 0.5));
	} else if (kind == LANTERN) {
		// Paper panels, a dark frame at each corner and round the top and bottom, a hair line round the middle.
		float corner = 1.0 - past(abs(fract(UV.x + 0.5) - 0.5), 0.06);
		float band = max(1.0 - past(UV.y, 0.09), past(UV.y, 0.91));
		black = max(black, max(max(corner, band), stroke(UV.y - 0.5, fwidth(UV.y), hair_px, VIEWPORT_SIZE.y)));
	}

	// (never the floor: ink-pale is for what a fighter can't reach, 01-world.md)
	bool far = pale_beyond > 0.0 && -VERTEX.z > pale_beyond && kind != FLOOR;
	vec3 colour = mix(paper, far ? pale : ink, black);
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
