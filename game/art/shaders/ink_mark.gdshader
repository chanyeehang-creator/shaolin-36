// The ink a strike throws on the page (Chan's ink brief, 2026-12-23; InkMarks.cs): bursts and droplets, every one an instance of
// one mesh in one draw. A mark is cut out hard and drawn with the solid scene, so nothing is blended or sorted.
// - The atlas (scripts/ink_atlas.py) holds each mark's shape in red and its wear in green: a pixel of the shape is ink while its
//   wear is over one number, which rises with the mark's age.
// - A droplet's flight is a sum of its start, its velocity and its age: the CPU does nothing for it after its birth.
// - Behind the fighters a mark is a backdrop in two joined parts: upright just behind the farther one, lying just over the floor
//   below that, so neither the floor nor a body cuts it. It keeps its place and size on screen.
// Its number in the roughness (127) is nobody's: ink_lines draws nothing on it, ink_figures leaves a paper rim round a fighter there.
//
// An instance's transform carries its numbers, not a transform: origin = where it starts (world);
// x = the way it is thrown (a droplet's: metres a frame); y = radius of its ink (metres), cell, birth;
// z = life (frames), 1 behind the fighters + 2 a droplet + 4 cut flat ahead of it, 1 mirrored + 2 x pigment (0 ink, 1 gamboge, 2 azurite).
shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled, skip_vertex_transform;

const int CELLS = 64;
uniform sampler2D atlas : filter_linear_mipmap, repeat_disable;
uniform vec4 cell_rect[CELLS];     // left, top, width, height in the atlas (0..1)
uniform vec4 cell_size[CELLS];     // width and height, and the contact point in it, for a mark whose ink is a blot of radius 1
uniform vec3 pigments[3] : source_color;
uniform float clock = 0.0;         // the fight's screen time, frames
uniform float behind_m = 10.0;     // how far from the camera the backdrop stands (just behind the farther fighter)

const float DRAG = 0.13;           // a droplet slows by this share a frame
const float FALL = 0.0018;         // metres a frame, a frame
const float OVER_FLOOR = 0.02;
// A burst cut flat (two energies meeting): nothing past this many of its radii ahead, and its cut edge in its pigment this wide.
const float CUT = 0.9;                 // (InkMarks.cs has it too)
const float CUT_EDGE = 0.07;
const float SHAPE_EDGE = 0.4;      // (a little under half, so thin bristles hold when the mark is drawn small)

varying flat vec2 mark_is;             // how worn; its pigment, + 4 if it is cut flat
varying vec4 place;                    // where in the atlas; where in the mark, in its radii (x: ahead)

void vertex() {
	vec3 thrown = MODEL_MATRIX[0].xyz;
	float radius = MODEL_MATRIX[1].x, birth = MODEL_MATRIX[1].z;
	int cell = int(MODEL_MATRIX[1].y + 0.5);
	float life = MODEL_MATRIX[2].x;
	int kind = int(MODEL_MATRIX[2].y + 0.5), looks = int(MODEL_MATRIX[2].z + 0.5);
	bool behind = (kind & 1) == 1, drop = (kind & 2) == 2;
	float age = clock - birth;
	float worn = 0.0;
	place = vec4(0.0);
	NORMAL = vec3(0.0, 0.0, 1.0);
	if (life <= 0.0 || age < 0.0 || age >= life) {
		POSITION = vec4(2.0, 2.0, 2.0, 1.0);   // gone: no surface at all
	} else {
		float share = age / life;
		vec3 where = MODEL_MATRIX[3].xyz, heading = normalize(thrown);
		if (drop) {
			where += thrown * (1.0 - exp(-DRAG * age)) / DRAG - vec3(0.0, 0.5 * FALL * age * age, 0.0);
			heading = normalize(thrown * exp(-DRAG * age) - vec3(0.0, FALL * age, 0.0));
			radius *= 1.0 - share * share;   // a droplet shrinks to nothing
		} else {
			worn = share;
		}
		vec3 at = (VIEW_MATRIX * vec4(where, 1.0)).xyz;
		vec3 ahead = (VIEW_MATRIX * vec4(where + heading * 0.05, 1.0)).xyz;
		// Which way it is thrown, on screen.
		vec2 along = ahead.xy / ahead.z * at.z - at.xy;
		along = length(along) > 1e-4 ? normalize(along) : vec2(1.0, 0.0);
		vec2 uv = VERTEX.xy * vec2(0.5, -0.5) + 0.5;
		vec4 rect = cell_rect[cell], size = cell_size[cell];
		vec2 off = (uv * size.xy - size.zw) * radius * vec2(1.0, -1.0);
		place.zw = off / max(radius, 1e-4);
		if ((looks & 1) == 1) off.y = -off.y;
		if (drop) off = vec2(-off.y, off.x);   // (its tail points up in the sheet: it trails)
		at.xy += along * off.x + vec2(-along.y, along.x) * off.y;
		// Along the line of sight to the backdrop, or no farther than just over the floor.
		float reach = behind ? behind_m / -at.z : 1.0;
		vec3 ray = (INV_VIEW_MATRIX * vec4(at, 0.0)).xyz;
		if (behind && drop) reach *= 0.995;   // (over its burst, or its pigment is lost in the black)
		if (ray.y < -1e-4) reach = min(reach, (OVER_FLOOR - CAMERA_POSITION_WORLD.y) / ray.y);
		at *= reach;
		VERTEX = at;
		vec4 clip = PROJECTION_MATRIX * vec4(at, 1.0);
		POSITION = vec4(clip.xyz / clip.w, 1.0);   // (flat on the screen: the picture doesn't bend where the backdrop folds)
		place.xy = rect.xy + uv * rect.zw;
	}
	mark_is = vec2(worn, float(looks / 2 + (kind & 4)));
}

void fragment() {
	vec2 mark = texture(atlas, place.xy).rg;
	if (mark.r < SHAPE_EDGE || (mark_is.x > 0.0 && mark.g <= mark_is.x)) discard;
	int pigment = int(mark_is.y + 0.5);
	ALBEDO = pigments[pigment >= 4 ? 0 : pigment];
	if (pigment >= 4) {
		// The edge is a brush's, not a ruler's: uneven, and its pigment lies in broken strokes along it.
		float y = place.w, uneven = 0.05 * sin(y * 7.0 + 1.0) + 0.04 * sin(y * 19.0) + 0.03 * sin(y * 47.0 + 2.0);
		float past = place.z - CUT + abs(uneven);
		if (past > 0.0) discard;
		if (past > -CUT_EDGE * (0.5 + 1.2 * sin(y * 5.0 + 0.7) + 0.6 * sin(y * 31.0))) ALBEDO = pigments[pigment - 4];
	}
	ROUGHNESS = 1.0;
}
