// The ink look (ink.gdshaderinc) on both sides of each face, for a model whose cloth hangs on chains (a long robe, wide
// sleeves: FighterModel): lifted or folded, its inside shows, and is drawn as cloth (lit as an inside) instead of leaving
// ink_outline's black shell showing through (the shell lies behind the inside, so it only edges the silhouette).
shader_type spatial;
render_mode unshaded, specular_disabled, cull_disabled;

#include "res://art/shaders/ink.gdshaderinc"
