// The plain practice floor (F6, Arena.BuildFloor): paper with one quiet line pattern, a hair line every metre out from the
// middle and a heavier line round the fight floor's edge. See ink_page.gdshaderinc.
shader_type spatial;
render_mode specular_disabled, ambient_light_disabled, shadows_disabled;

#include "res://art/shaders/ink_page.gdshaderinc"

// The fight floor's half width, metres.
uniform float half_width = 6.0;

varying vec3 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 p = world_pos.xz;
	vec2 metre = p - round(p);
	vec2 per_pixel = fwidth(p);
	float black = max(stroke(metre.x, per_pixel.x, hair_px, VIEWPORT_SIZE.y), stroke(metre.y, per_pixel.y, hair_px, VIEWPORT_SIZE.y));
	float out_by = max(abs(p.x), abs(p.y)) - half_width;
	black *= 1.0 - past(out_by, 0.0);
	black = max(black, stroke(out_by, fwidth(out_by), line_px, VIEWPORT_SIZE.y));
	vec3 colour = mix(paper, ink, black);
	ALBEDO = colour;
	EMISSION = colour;
}

void light() {
	if (!LIGHT_IS_DIRECTIONAL) DIFFUSE_LIGHT += flash(LIGHT_COLOR, dot(NORMAL, LIGHT), ATTENUATION);
}
