"""Shaolin 36: swap one embedded image in a GLB for a PNG, leaving everything else byte for byte as it was.

A Blender round trip would re-export the whole model (bones, both UV layers, materials); this only rewrites the image's
bytes in the binary chunk and moves the buffer views after it.

Usage: python -I scripts/glb_replace_image.py <in.glb> <image name> <new.png> <out.glb>
"""
import json, struct, sys

src, name, png, dst = sys.argv[1:5]
data = open(src, "rb").read()
magic, version, length = struct.unpack_from("<III", data, 0)
assert magic == 0x46546C67, "not a GLB"
jlen, jtype = struct.unpack_from("<II", data, 12)
doc = json.loads(data[20:20 + jlen])
off = 20 + jlen
blen, btype = struct.unpack_from("<II", data, off)
assert btype == 0x004E4942, "no BIN chunk"
binary = bytearray(data[off + 8:off + 8 + blen])

image = next(i for i in doc["images"] if i.get("name") == name)
view = doc["bufferViews"][image["bufferView"]]
start, old_len = view.get("byteOffset", 0), view["byteLength"]
new = open(png, "rb").read()
pad = (-len(new)) % 4
old_pad = (-old_len) % 4
binary[start:start + old_len + old_pad] = new + b"\0" * pad
shift = (len(new) + pad) - (old_len + old_pad)
view["byteLength"] = len(new)
image["mimeType"] = "image/png"
for v in doc["bufferViews"]:
    if v is not view and v.get("byteOffset", 0) > start:
        v["byteOffset"] = v.get("byteOffset", 0) + shift
doc["buffers"][0]["byteLength"] = len(binary)

js = json.dumps(doc, separators=(",", ":")).encode("utf-8")
js += b" " * ((-len(js)) % 4)
binary += b"\0" * ((-len(binary)) % 4)
out = struct.pack("<III", magic, version, 12 + 8 + len(js) + 8 + len(binary))
out += struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(binary), 0x004E4942) + bytes(binary)
open(dst, "wb").write(out)
print(f"replaced {name}: {old_len} -> {len(new)} bytes; {dst} is {len(out)} bytes")
