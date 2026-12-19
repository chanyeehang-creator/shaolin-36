// The ink outline: an inverted hull (the back faces of a copy pushed out along the normals), drawn black. Its width is
// outline_m metres, but never thinner than outline_px pixels on screen, so the figure keeps its line from the game camera.
// UV2.x scales it per vertex (the head carries 0.84, so its lines match the head-only preview Chan picked).
// UV2.y sinks it per vertex: (1 - UV2.y) times sink_m behind the surface along the line of sight (Blender's UV v, which
// its glTF export writes as 1 - v). On screen the shell's
// edge stays where it was (the outline round the silhouette), but it no longer pokes through the folds and hollows in
// front of it (a face's eyes, nostrils and lips drew black shards there). v = 0 in Blender (the body) = no sinking.
shader_type spatial;
render_mode unshaded, cull_front, specular_disabled, shadows_disabled;

uniform vec3 ink : source_color;   // Brand.Ink, set by FighterModel
uniform float outline_m = 0.006;
uniform float outline_px = 1.6;
uniform float sink_m = 0.01;
// A wind-up tell (FighterModel.Tell, in the developer tools only): the line takes on tell_color and thickens, tell_amount of the way. 0 = black ink.
uniform vec3 tell_color : source_color;
uniform float tell_amount : hint_range(0.0, 1.0) = 0.0;

void vertex() {
	float depth = max(-(MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).z, 0.05);
	// The size of one pixel at that depth, in metres.
	float pixel = 2.0 * depth / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y);
	VERTEX += normalize(NORMAL) * max(outline_m, outline_px * pixel) * UV2.x * (1.0 + 1.5 * tell_amount);
	vec4 seen = MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	seen.xyz += normalize(seen.xyz) * sink_m * clamp(1.0 - UV2.y, 0.0, 1.0);
	POSITION = PROJECTION_MATRIX * seen;
}

void fragment() {
	ALBEDO = mix(ink, tell_color, clamp(tell_amount * 1.25, 0.0, 1.0));
}
