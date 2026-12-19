// The page (docs/visual-update-plan.md, phase 1): what the chamber (ink_room) and the plain floor (ink_floor) share. A surface
// is paper or ink, nothing between, whatever the light does: no shade side, no cast shadow, no ambient. The colours and line
// weights are the brand's, set from Brand.cs (InkPage.cs).

uniform vec3 paper : source_color;
uniform vec3 ink : source_color;
// Line weights in pixels on a screen design_height pixels tall; they scale with the screen and are never under one pixel.
uniform float hair_px = 1.0;
uniform float line_px = 2.0;
uniform float design_height = 1080.0;

const float NEVER_ZERO = 1e-6;
// How strongly a hit flash tints the paper (as strong as before the brand update).
const float FLASH = 0.19;

// How much of this pixel a line `px` wide covers (0..1): d is how far this pixel is from the line, and per_pixel how much d
// changes from one pixel to the next (fwidth of the coordinate it is measured in, before any folding: a folded distance jumps
// halfway between two lines). The same width on screen at any distance.
float stroke(float d, float per_pixel, float px, float screen_height) {
	float wide = max(px * screen_height / design_height, 1.0);
	return clamp(wide * 0.5 + 0.5 - abs(d) / max(per_pixel, NEVER_ZERO), 0.0, 1.0);
}

// 1 where v is past edge, with a one-pixel step between (no ramp).
float past(float v, float edge) {
	return clamp((v - edge) / max(fwidth(v), NEVER_ZERO) + 0.5, 0.0, 1.0);
}

// A hit flash (a placeholder until the ink marks are built: Chan, Q10): an OmniLight tints the paper round the blow toward its
// colour. What it adds to DIFFUSE_LIGHT is negative where the light has less of a channel, so paper takes the tint instead of
// blowing out to white, and ink stays ink.
vec3 flash(vec3 light_colour, float facing, float attenuation) {
	float peak = max(light_colour.r, max(light_colour.g, light_colour.b));
	if (peak <= 0.0) return vec3(0.0);
	return (light_colour / peak - 1.0) * clamp(peak * FLASH * max(facing, 0.0) * attenuation, 0.0, 1.0);
}
