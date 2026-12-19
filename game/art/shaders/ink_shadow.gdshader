// A fighter's shadow (FootShadow.cs; 01-world.md: "a solid ink pool under the feet ... never soft and never graded"): an ink
// oval on a flat quad, hard edged (one pixel of anti-aliasing). Phase 4 gives it its ragged brush edge.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform vec3 ink : source_color;

void fragment() {
	float r = length(UV * 2.0 - 1.0);
	ALBEDO = ink;
	ALPHA = clamp((1.0 - r) / max(fwidth(r), 1e-6) + 0.5, 0.0, 1.0);
}
