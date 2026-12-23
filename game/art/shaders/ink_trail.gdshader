// The ink a limb leaves along a medium or heavy strike's path (Chan's ink brief, V2; StrikeTrail.cs): one brush stroke from Chan's
// sheet bent along the path, dry at its tail and full at its head. Cut out hard and drawn with the solid scene behind both fighters,
// as the bursts are (ink_mark.gdshader: the same backdrop, the same number 127 in the roughness).
// The mesh is a flat strip facing us, its x along the path and its y across it.
shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled, skip_vertex_transform;

const int POINTS = 24;
uniform sampler2D atlas : filter_linear_mipmap, repeat_disable;
uniform vec4 cell_rect = vec4(0.0);    // left, top, width, height in the atlas (0..1)
uniform vec3 ink : source_color;
uniform vec3 path[POINTS];             // the limb's way, evenly spaced, oldest first (world)
uniform float width_px = 0.0;          // across, on a screen 1080 pixels tall; 0 = nothing is drawn
uniform float worn = 0.0;              // 0 = whole, 1 = gone
uniform float behind_m = 10.0;

const float DESIGN_HEIGHT = 1080.0;
const float OVER_FLOOR = 0.02;
const float SHAPE_EDGE = 0.4;
const float DRY = 0.6;                 // under 1, the sheet's dry tail takes less of the way and its full ink more

vec3 seen(int i, mat4 view) {
	return (view * vec4(path[clamp(i, 0, POINTS - 1)], 1.0)).xyz;
}

void vertex() {
	NORMAL = vec3(0.0, 0.0, 1.0);
	if (width_px <= 0.0) {
		POSITION = vec4(2.0, 2.0, 2.0, 1.0);
	} else {
		float along = VERTEX.x * 0.5 + 0.5, across = VERTEX.y;
		float at_point = along * float(POINTS - 1);
		int i = min(int(at_point), POINTS - 2);
		vec3 at = mix(seen(i, VIEW_MATRIX), seen(i + 1, VIEW_MATRIX), at_point - float(i));
		// Which way the path runs on screen here.
		vec3 from = seen(i - 1, VIEW_MATRIX), to = seen(i + 2, VIEW_MATRIX);
		vec2 way = to.xy / -to.z - from.xy / -from.z;
		way = length(way) > 1e-5 ? normalize(way) : vec2(1.0, 0.0);
		float metres_a_pixel = -2.0 * at.z / (PROJECTION_MATRIX[1][1] * DESIGN_HEIGHT);
		float half_wide = 0.5 * width_px * metres_a_pixel * pow(along, 0.35);   // from nothing at the tail
		at.xy += vec2(-way.y, way.x) * across * half_wide;
		float reach = behind_m / -at.z;
		vec3 ray = (INV_VIEW_MATRIX * vec4(at, 0.0)).xyz;
		if (ray.y < -1e-4) reach = min(reach, (OVER_FLOOR - CAMERA_POSITION_WORLD.y) / ray.y);
		at *= reach;
		VERTEX = at;
		vec4 clip = PROJECTION_MATRIX * vec4(at, 1.0);
		POSITION = vec4(clip.xyz / clip.w, 1.0);
		UV = cell_rect.xy + vec2(pow(along, DRY), 0.5 - 0.5 * across) * cell_rect.zw;
	}
}

void fragment() {
	vec2 mark = texture(atlas, UV).rg;
	if (mark.r < SHAPE_EDGE || (worn > 0.0 && mark.g <= worn)) discard;
	ALBEDO = ink;
	ROUGHNESS = 1.0;
}
