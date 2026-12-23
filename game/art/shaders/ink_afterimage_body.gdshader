// The afterimage's inside (Afterimage.cs): draws nothing, only marks the pixels the body covers, so that ink_afterimage.gdshader
// leaves them alone and just the contour round the whole figure is inked.
shader_type spatial;
render_mode unshaded, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled, fog_disabled;
stencil_mode write, compare_always, 1;

void fragment() {
	ALPHA = 0.0;
}
