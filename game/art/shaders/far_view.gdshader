// The far view past a room's gate (ChamberRoomMoonGate.cs; the environment brief: flat layers, the farthest palest, paper gaps for
// mist, ink-pale hair lines only). The picture (scripts/room_carvings.py) is looked up by the way the camera looks through this
// pixel, so it lies at the sky's distance. Its channels are where the farthest ridge (red), the nearer ones (green) and the lines
// (blue) are; each edge is drawn hard.
shader_type spatial;
render_mode unshaded, shadows_disabled, fog_disabled;

uniform sampler2D view : filter_linear, repeat_disable;
uniform vec3 paper : source_color;
uniform vec3 farthest : source_color;
uniform vec3 nearer : source_color;
uniform vec3 line : source_color;
uniform vec3 outward;
// What the picture spans: this far either way (radians), and from this slope at the bottom to this at the top.
const float TURN = 1.35;
const vec2 SLOPE = vec2(-0.45, 0.225);

varying vec3 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float past_half(float v) {
	return clamp((v - 0.5) / max(fwidth(v), 1e-4) + 0.5, 0.0, 1.0);
}

void fragment() {
	vec3 way = world_pos - CAMERA_POSITION_WORLD;
	float along = dot(way.xz, vec2(-outward.z, outward.x)), out_by = dot(way.xz, outward.xz);
	vec2 uv = vec2(atan(along, out_by) / TURN * 0.5 + 0.5, 1.0 - (way.y / length(way.xz) - SLOPE.x) / (SLOPE.y - SLOPE.x));
	vec3 v = texture(view, uv).rgb;
	vec3 colour = mix(paper, farthest, past_half(v.r));
	colour = mix(colour, nearer, past_half(v.g));
	ALBEDO = mix(colour, line, past_half(v.b));
}
