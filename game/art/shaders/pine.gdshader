// The old pine outside the summit courtyard (ChamberRoomSummit.cs): a flat brush picture (scripts/summit_scenery.py) that turns on its
// foot to face the camera. Its channels are ink (red), wash (green) and the whole shape (blue); every edge is drawn hard.
shader_type spatial;
render_mode unshaded, shadows_disabled, fog_disabled, cull_disabled;

uniform sampler2D picture : filter_linear_mipmap, repeat_disable;
uniform vec3 paper : source_color;
uniform vec3 wash : source_color;
uniform vec3 ink : source_color;

void vertex() {
	vec3 foot = MODEL_MATRIX[3].xyz, back = CAMERA_POSITION_WORLD - foot;
	back = normalize(vec3(back.x, 0.0, back.z));
	vec3 right = cross(vec3(0.0, 1.0, 0.0), back);
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(foot + right * VERTEX.x + vec3(0.0, VERTEX.y, 0.0), 1.0);
}

float past_half(float v) {
	return clamp((v - 0.5) / max(fwidth(v), 1e-4) + 0.5, 0.0, 1.0);
}

void fragment() {
	vec3 v = texture(picture, UV).rgb;
	if (v.b < 0.5) discard;
	ALBEDO = mix(mix(paper, wash, past_half(v.g)), ink, past_half(v.r));
}
