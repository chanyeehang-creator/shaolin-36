// The ink look (docs/art-direction.md): flat, no lighting from the scene. The texture already holds the three ink tones
// (black, grey, paper white); light adds one hard step on top: lit, or the shadow tone. The light comes from
// light_direction (a world direction the light travels, like a DirectionalLight3D's -Z), set by FighterModel.
// Shared by ink.gdshader (the outside only) and ink_cloth.gdshader (both sides).

uniform sampler2D tone : source_color, filter_linear_mipmap;
// Where the light's step doesn't reach (1 = shown as painted, never in shadow): the eyes' whites, irises and pupils, so
// they stay bright when the face is in shadow (Chan, 2026-12-10). FighterModel passes the material's emission texture;
// a model without one is lit everywhere as before.
uniform sampler2D unlit : hint_default_black, filter_linear_mipmap;
uniform vec3 light_direction = vec3(0.35, -0.77, -0.53);
// How dark the shadow side is, and where the step falls (the light's angle cosine, as in the Blender preview).
uniform float shadow : hint_range(0.0, 1.0) = 0.5;
uniform float step_at : hint_range(-1.0, 1.0) = 0.1;
// A wind-up tell (the cue colours, whose meanings stay as they are; set by FighterModel.Tell): tell_amount of tell_color,
// glowing in from the rim (the surfaces turning away from the camera) and tinting the paper and grey tones, so the black ink
// stays ink. 0 = none.
uniform vec3 tell_color : source_color = vec3(1.0);
uniform float tell_amount : hint_range(0.0, 1.0) = 0.0;

varying vec3 world_normal;

void vertex() {
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	// Seen from behind (ink_cloth's insides), a face is lit as its inside: its normal turned round.
	vec3 facing = FRONT_FACING ? world_normal : -world_normal;
	float lit = step(step_at, dot(normalize(facing), -normalize(light_direction)));
	vec3 inked = texture(tone, UV).rgb * mix(mix(shadow, 1.0, lit), 1.0, texture(unlit, UV).r);
	float rim = smoothstep(0.35, 0.8, 1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0));
	inked *= mix(vec3(1.0), tell_color, 0.55 * tell_amount);
	ALBEDO = mix(inked, tell_color, rim * tell_amount);
}
