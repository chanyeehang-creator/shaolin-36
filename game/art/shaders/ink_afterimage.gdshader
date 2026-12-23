// The one contour a just dodge leaves where the dodger stood (Chan's ink brief, V5; Afterimage.cs): the body pushed out by the line's
// width on screen, drawn only where the body itself isn't (ink_afterimage_body.gdshader marked that). Nothing fades: it goes by
// breaking up, along the body, into dashes and then specks. Behind whatever is nearer the camera.
shader_type spatial;
render_mode unshaded, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
stencil_mode read, compare_not_equal, 1;

uniform vec3 ink : source_color;
uniform float width_px = 6.0;          // on a screen design_height pixels tall
uniform float design_height = 1080.0;
uniform float swell = 0.25;            // as the fighters' own contour: heavier below and to the right (ink_figures.gdshader)
uniform float worn = 1.0;              // 0 = whole, 1 = gone

const vec2 HEAVY_SIDE = vec2(0.5, -0.866);   // on screen, y up
const float DASH_M = 0.045;            // how long the pieces are it breaks into
const float NEARER_M = 0.2;            // it stands this much nearer than the body, or the floor would cover it under the feet
varying vec3 at;

float chance(vec3 cell) {
	cell = fract(cell * vec3(0.1031, 0.1030, 0.0973));
	cell += dot(cell, cell.yxz + 33.33);
	return fract((cell.x + cell.y) * cell.z);
}

float grain(vec3 p) {
	vec3 cell = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(mix(chance(cell), chance(cell + vec3(1, 0, 0)), f.x), mix(chance(cell + vec3(0, 1, 0)), chance(cell + vec3(1, 1, 0)), f.x), f.y),
		mix(mix(chance(cell + vec3(0, 0, 1)), chance(cell + vec3(1, 0, 1)), f.x), mix(chance(cell + vec3(0, 1, 1)), chance(cell + vec3(1, 1, 1)), f.x), f.y), f.z);
}

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz / DASH_M;
	vec4 clip = PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(VERTEX, 1.0));
	vec2 out_way = (MODELVIEW_NORMAL_MATRIX * NORMAL).xy;
	out_way = length(out_way) > 1e-4 ? normalize(out_way) : vec2(0.0);
	float px = width_px * (1.0 + swell * dot(out_way, HEAVY_SIDE)) * VIEWPORT_SIZE.y / design_height;
	vec4 near = MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	near.xyz -= normalize(near.xyz) * NEARER_M;
	near = PROJECTION_MATRIX * near;
	vec4 seen = vec4(clip.xy, near.z / near.w * clip.w, clip.w);
	// (clip space runs downward here, as the screen does: the projection turns y over)
	seen.xy += out_way * vec2(1.0, sign(PROJECTION_MATRIX[1][1])) * px * 2.0 / VIEWPORT_SIZE * clip.w;
	POSITION = seen;
}

void fragment() {
	if (worn > 0.0 && 0.7 * grain(at) + 0.3 * grain(at * 3.1) < mix(0.15, 0.9, worn)) discard;
	ALBEDO = ink;
	ALPHA = 1.0;
}
