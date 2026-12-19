// A flat plate on the floor (a door's pad, ArenaRun.cs): one flat fill inside an ink line the same width on screen at any
// distance. The quad's UVs run 0..1 across it. See ink_page.gdshaderinc.
shader_type spatial;
render_mode unshaded, shadows_disabled;

#include "res://art/shaders/ink_page.gdshaderinc"

uniform vec3 fill : source_color;

void fragment() {
	vec2 from_edge = (0.5 - abs(UV - 0.5)) / max(fwidth(UV), vec2(NEVER_ZERO));   // in pixels
	float wide = max(line_px * VIEWPORT_SIZE.y / design_height, 1.0);
	ALBEDO = mix(ink, fill, clamp(min(from_edge.x, from_edge.y) - wide + 0.5, 0.0, 1.0));
}
