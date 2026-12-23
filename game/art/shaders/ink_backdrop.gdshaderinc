// How deep the ink behind the fighters lies (ink_mark, ink_trail): just behind the farther one, but never past the floor or the
// edge of the fighting floor, so nothing of the room (a wall, a post, a shelf) cuts it and it never covers a body (they are inside).
// Worked out for each pixel, since the three meet at corners. All as 1 / depth, whose largest is the nearest.
uniform float behind_m = 10.0;     // how far from the camera the backdrop stands (just behind the farther fighter)
uniform vec4 room = vec4(1000.0, 1000.0, 1000.0, 1000.0);   // how far the ink may lie toward +x, -x, +z, -z (world)

uniform vec2 ledge = vec2(0.0);    // the summit's low wall: how far from the middle its face is, and how high it stands (0: none)

const float OVER_FLOOR = 0.02;
const float CLOSEST = 1.0;         // metres from the camera

float toward(float ray, float gap) {
	// (The camera at or past this side: whatever way leads out over it holds no body, so the ink there comes up to CLOSEST.)
	return clamp(ray / max(gap, 0.01), 0.0, 1.0 / CLOSEST);
}

float ink_depth(float nearest, vec2 screen_uv, mat4 projection, mat4 inv_view, vec3 eye) {
	vec2 on = screen_uv * 2.0 - 1.0;
	vec3 ray = mat3(inv_view) * vec3(on.x / projection[0][0], on.y / projection[1][1], -1.0);
	float near = max(nearest, toward(-ray.y, eye.y - OVER_FLOOR));
	near = max(near, max(toward(ray.x, room.x - eye.x), toward(-ray.x, room.y + eye.x)));
	near = max(near, max(toward(ray.z, room.z - eye.z), toward(-ray.z, room.w + eye.z)));
	if (ledge.y > 0.0) {
		// Only the ink that would lie below its top comes in front of it: a body struck there leans back over it.
		float over = max(max(toward(ray.x, ledge.x - eye.x), toward(-ray.x, ledge.x + eye.x)), max(toward(ray.z, ledge.x - eye.z), toward(-ray.z, ledge.x + eye.z)));
		if (over > 0.0 && eye.y + ray.y / over < ledge.y) near = max(near, over);
	}
	return projection[3][2] * near - projection[2][2];
}
