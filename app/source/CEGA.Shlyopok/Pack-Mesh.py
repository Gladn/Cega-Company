"""Pack a Shlyopok V6 OBJ into the runtime mesh format (no dependencies).

Usage: python Pack-Mesh.py Shlyopok.obj mesh.bin
The V6 exporter uses matching position, normal and UV indices.
"""
import struct
import sys
from pathlib import Path

positions, normals, uvs, triangles = [], [], [], []
for line in Path(sys.argv[1]).read_text(encoding="utf-8-sig").splitlines():
    parts = line.split()
    if not parts:
        continue
    if parts[0] == "v":
        positions.append(tuple(map(float, parts[1:4])))
    elif parts[0] == "vn":
        normals.append(tuple(map(float, parts[1:4])))
    elif parts[0] == "vt":
        uvs.append(tuple(map(float, parts[1:3])))
    elif parts[0] == "f":
        face = []
        for item in parts[1:]:
            v, uv, n = map(int, item.split("/"))
            if not (v == uv == n and v > 0):
                raise ValueError("Expected matching, positive V6 indices")
            face.append(v - 1)
        if len(face) != 3:
            raise ValueError("Expected triangles")
        triangles.extend(face)

if not (len(positions) == len(normals) == len(uvs) == 9230):
    raise ValueError("Expected the V6 mesh with 9230 vertices")
if len(triangles) != 17920 * 3 or not all(0 <= i < len(positions) for i in triangles):
    raise ValueError("Invalid V6 triangles")
with Path(sys.argv[2]).open("wb") as out:
    out.write(struct.pack("<4siiiI", b"SHLP", 1, len(positions), len(triangles), 121 * 65))
    for p, n, uv in zip(positions, normals, uvs):
        out.write(struct.pack("<8f", *p, *n, *uv))
    out.write(struct.pack("<" + "i" * len(triangles), *triangles))
