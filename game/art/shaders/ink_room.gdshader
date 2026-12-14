// The chamber's ink paint (Chan's sketches, art-source/concept/20261209_concept_chamber_1.png and _2.png; ChamberRoom.cs).
// Flat ink tones on paper: each surface is its tone where the sun reaches it and `shade` of that in its shadow (the side
// turned away, or a cast shadow), with a short soft step between, like a grey wash. The black lines are drawn over it by
// ink_lines.gdshader.
//
// What each vertex carries (ChamberRoom.Piece):
// - COLOR.r: the tone as seen (0 ink black .. 1 paper white); COLOR.g: a seed, so the grain differs piece to piece.
// - UV: the pattern's own coordinates, in metres (grain, floor) or 0..1 across a face (carvings, books, lanterns).
// - UV2.x: the part's number for the line pass (written as roughness, see ink_lines.gdshader); UV2.y: the pattern kind.
shader_type spatial;
render_mode diffuse_lambert, specular_disabled, ambient_light_disabled;

// The shadow side's brightness against the lit side (as seen), and where and how softly the light gives way.
uniform float shade : hint_range(0.0, 1.0) = 0.8;
uniform float step_at : hint_range(-1.0, 1.0) = 0.0;
uniform float step_soft : hint_range(0.0, 1.0) = 0.22;
uniform vec3 ink : source_color = vec3(0.06);
uniform sampler2D board_carving : source_color, filter_linear_mipmap, repeat_disable;
uniform sampler2D panel_carving : source_color, filter_linear_mipmap, repeat_disable;

// The floor's stone slabs (metres: along the far wall, across it), laid in staggered rows as in the sketches.
uniform vec2 slab = vec2(1.35, 0.9);
// The walls round the floor (x: the door walls' face, y: the side walls' face): the floor greys a little toward them.
uniform vec2 walls = vec2(6.0, 8.0);
// The sun through the clerestory windows of the side wall it comes from: a lighter patch on the floor with the lattice's
// shadow in it (the sketches' window light). sun_dir: the way the light travels; window_z: that wall's face (0 = none);
// windows: x the first bay's start, y the bay's width, z the window's inset in its bay, w the lattice's cell; window_y: its
// bottom and top.
uniform vec3 sun_dir = vec3(0.32, -0.77, -0.56);
uniform float window_z = 0.0;
uniform vec4 windows = vec4(-8.0, 2.6, 0.35, 0.3);
uniform vec2 window_y = vec2(4.4, 6.3);

const int PLAIN = 0, GRAIN = 1, FLOOR = 2, SCROLL_END = 3, BOARD = 4, PANEL = 5, LANTERN = 6, VOID = 7, GLOW = 8, BOOK = 9;

varying vec3 world_pos;
varying float self_lit;
// The window light's gain on the floor here (lighter in the patch, darker on the lattice's shadow); only the sun gives it.
varying float window_gain;

float to_linear(float c) { return c <= 0.04045 ? c / 12.92 : pow((c + 0.055) / 1.055, 2.4); }
float hash1(float n) { return fract(sin(n * 127.1 + 1.7) * 43758.5453); }
float hash2(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

// 1 on a line `width` either side of d = 0 (d in any unit), smoothed over one pixel.
float line_at(float d, float width) {
	float aa = max(fwidth(d), 1e-5);
	return 1.0 - smoothstep(width - aa, width + aa, abs(d));
}

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float tone = COLOR.r;
	float seed = COLOR.g;
	int kind = int(UV2.y + 0.5);
	self_lit = 0.0;
	window_gain = 0.0;

	if (kind == GRAIN) {
		// Fine streaks along the timber (the sketches' pillars, beams and bars), broken here and there, fading out far away.
		float u = UV.x * 32.0 + 0.7 * sin(UV.y * 0.8 + seed * 6.2832);
		float cell = floor(u);
		float h = hash1(cell + seed * 113.0);
		float run = step(0.2, fract(UV.y * (0.22 + 0.2 * h) + h));
		float streak = line_at(fract(u) - 0.5, 0.07) * step(0.35, h) * run;
		streak *= 1.0 - smoothstep(0.01, 0.025, fwidth(UV.x));
		tone *= 1.0 - (0.2 + 0.25 * h) * streak;
	} else if (kind == FLOOR) {
		// Stone slabs in staggered rows, each a shade apart, fine grey joints.
		vec2 p = world_pos.zx;   // along the far wall, then across
		float row = floor(p.y / slab.y);
		float x = p.x / slab.x + 0.5 * mod(row, 2.0);
		float col = floor(x);
		float jx = (fract(x) - 0.5) * slab.x;       // metres from the slab's middle
		float jy = (fract(p.y / slab.y) - 0.5) * slab.y;
		float joint = max(line_at(slab.x * 0.5 - abs(jx), 0.006), line_at(slab.y * 0.5 - abs(jy), 0.006));
		tone *= 1.0 - 0.035 * hash2(vec2(col, row));
		tone = mix(tone, tone * 0.72, joint * (1.0 - smoothstep(0.004, 0.02, fwidth(p.y))));
		// greying toward the walls
		float to_wall = min(walls.x - abs(world_pos.x), walls.y - abs(world_pos.z));
		tone *= 1.0 - 0.1 * (1.0 - smoothstep(0.0, 1.6, to_wall));
		// the window light
		if (window_z != 0.0 && abs(sun_dir.z) > 0.05) {
			float t = (window_z - world_pos.z) / -sun_dir.z;
			if (t > 0.0) {
				vec3 q = world_pos - sun_dir * t;
				float bay = mod(q.x - windows.x, windows.y);
				float soft = 0.06;
				float in_x = smoothstep(windows.z - soft, windows.z + soft, bay)
					* (1.0 - smoothstep(windows.y - windows.z - soft, windows.y - windows.z + soft, bay));
				float in_y = smoothstep(window_y.x - soft, window_y.x + soft, q.y)
					* (1.0 - smoothstep(window_y.y - soft, window_y.y + soft, q.y));
				vec2 cell = vec2(bay - windows.z, q.y - window_y.x) / windows.w;
				vec2 off = (fract(cell + 0.5) - 0.5) * windows.w;   // metres from the nearest lattice bar
				float bar = max(line_at(off.x, 0.02), line_at(off.y, 0.02));
				window_gain = in_x * in_y * mix(0.14, -0.2, bar);
			}
		}
	} else if (kind == SCROLL_END) {
		// A rolled scroll seen end on: the rod's dark end in the middle, a ring of paper round it.
		float r = length(UV);
		tone = mix(tone, 0.1, 1.0 - smoothstep(0.22, 0.26, r));
		tone *= 1.0 - 0.3 * line_at(r - 0.62, 0.03);
	} else if (kind == BOARD || kind == PANEL) {
		float carved = kind == BOARD ? texture(board_carving, UV).r : texture(panel_carving, UV).r;
		tone = mix(ink.r, tone, carved);
	} else if (kind == LANTERN) {
		// Paper panels lit from inside, a dark frame at each corner and round the top and bottom.
		float corner = line_at(fract(UV.x + 0.5) - 0.5, 0.06);
		float band = max(1.0 - smoothstep(0.08, 0.1, UV.y), smoothstep(0.9, 0.92, UV.y));
		float mid = line_at(UV.y - 0.5, 0.012) * 0.6;
		tone = mix(tone, 0.12, max(max(corner, band), mid));
		self_lit = 1.0 - max(corner, band);
	} else if (kind == VOID) {
		self_lit = 1.0;
	} else if (kind == GLOW) {
		self_lit = 1.0;
	} else if (kind == BOOK) {
		// A band near each end of the spine.
		float bands = max(line_at(UV.y - 0.12, 0.018), line_at(UV.y - 0.88, 0.018));
		tone *= 1.0 - 0.35 * bands * (1.0 - smoothstep(0.02, 0.05, fwidth(UV.y)));
	}

	vec3 colour = vec3(to_linear(clamp(tone, 0.0, 1.0)));
	ALBEDO = colour;
	// The shadow tone is everywhere; the light adds the rest (light()). Self-lit paper is its tone outright.
	EMISSION = colour * mix(to_linear(shade), 1.0, self_lit);
	SPECULAR = 0.0;
	METALLIC = 0.0;
	// The part's number for the line pass: roughness level 1..100 (ink_lines.gdshader).
	ROUGHNESS = (floor(UV2.x + 0.5) + 1.0) / 127.0;
}

void light() {
	if (LIGHT_IS_DIRECTIONAL) {
		float facing = dot(NORMAL, LIGHT);
		float lit = smoothstep(step_at - step_soft * 0.5, step_at + step_soft, facing) * ATTENUATION;
		DIFFUSE_LIGHT += vec3(((1.0 - to_linear(shade)) * lit + window_gain * ATTENUATION) * (1.0 - self_lit));
	} else {
		// Short flashes (a hit's light): plain light, so the chamber still lights up round a blow.
		DIFFUSE_LIGHT += LIGHT_COLOR / PI * max(dot(NORMAL, LIGHT), 0.0) * ATTENUATION * 0.6;
	}
}
