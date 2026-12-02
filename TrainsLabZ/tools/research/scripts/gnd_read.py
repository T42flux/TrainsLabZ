"""gnd_read.py - read Trainz .gnd ground files, export terrain for the viewer.

Format ported from rileyzzz/TrainzMapFiles (GNDFile.cpp/h) and validated against
the British Midlands map (GND version 14).

Usage:
    python gnd_read.py <mapfile.gnd> <outdir>

Writes:
    terrain.bin      Float32 interleaved pos(3)+normal(3), Trainz coords (z up)
    terrain_idx.bin  Uint32 triangle indices (local to each section)
    terrain.json     section table (origin, vertex/index ranges, bbox, water)
"""
import json
import os
import struct
import sys


def u32(d, p):
    return struct.unpack_from("<I", d, p)[0]


def i32(d, p):
    return struct.unpack_from("<i", d, p)[0]


def f32(d, p):
    return struct.unpack_from("<f", d, p)[0]


class Section:
    def __init__(self):
        self.origin_h = 0
        self.origin_v = 0
        self.stype = b""
        self.vertex_offset = 0
        self.minimap_offset = 0
        self.tex_table = []
        self.water = []
        self.vertices = []
        self.heights = []


def read_texture_table(d, p):
    count = u32(d, p)
    p += 4
    table = []
    for _ in range(count):
        usage = f32(d, p)
        p += 4
        if usage != 0.0:
            low = u32(d, p)
            high = u32(d, p + 4)
            table.append({"usage": usage, "kuid_low": low, "kuid_high": high})
            p += 8
        else:
            table.append({"usage": 0.0})
    return table, p


def read_water(d, p):
    count = u32(d, p)
    p += 4
    water = []
    for _ in range(count):
        h, v = struct.unpack_from("<hh", d, p)
        height = f32(d, p + 4)
        water.append({"h": h, "v": v, "height": height})
        p += 8
    return water, p


def read_classic_vertices(d, p, version):
    """76*76 vertex records; see GNDFile::SerializeClassicVertexTable."""
    verts = []
    for _ in range(76 * 76):
        ident = d[p]
        if ident in (0xFD, 0xFE):
            p += 1
            texid = d[p]
            rot = d[p + 1]
            p += 2
            height = f32(d, p) if ident == 0xFD else 0.0
            if ident == 0xFD:
                p += 4
            verts.append((texid, rot, 0xFF, height))
        else:
            run = []
            while d[p] != 0xFF:
                run.append((d[p], d[p + 2], d[p + 1]))  # texid, rot, amount
                p += 3
            p += 1
            height = f32(d, p)
            p += 4
            first = run[0] if run else (0, 0, 0)
            verts.append(first + (height,))
    return verts, p


def parse_gnd(path):
    d = open(path, "rb").read()
    if d[:3] != b"GND":
        raise ValueError("not a GND file")
    version = d[3]
    p = 4
    count = u32(d, p)
    p += 4
    sections = []
    for _ in range(count):
        s = Section()
        s.origin_h = i32(d, p)
        s.origin_v = i32(d, p + 4)
        p += 8
        if version > 11:
            s.stype = d[p:p + 4]
            p += 4
        s.vertex_offset = u32(d, p)
        p += 4
        if version < 16:
            s.minimap_offset = u32(d, p)
            p += 4
        sections.append(s)

    meta = {"version": version, "file": os.path.basename(path), "sections": []}

    for s in sections:
        p2 = s.vertex_offset
        if version >= 13:
            s.tex_table, p2 = read_texture_table(d, p2)
        s.water, p2 = read_water(d, p2)
        s.vertices, p2 = read_classic_vertices(d, p2, version)
        heights = [v[3] for v in s.vertices]
        if len(heights) != 76 * 76:
            raise ValueError("vertex table truncated")
        s.heights = heights
        meta["sections"].append({
            "originH": s.origin_h,
            "originV": s.origin_v,
            "type": s.stype.decode("latin1"),
            "vertexOffset": s.vertex_offset,
            "minimapOffset": s.minimap_offset,
            "bytesConsumed": p2 - s.vertex_offset,
            "bytesToMinimap": (s.minimap_offset - s.vertex_offset) if s.minimap_offset else None,
            "textures": len([t for t in s.tex_table if t.get("usage")]),
            "water": len(s.water),
            "heightMin": round(min(heights), 2),
            "heightMax": round(max(heights), 2),
            "waterList": s.water,
        })
    return version, sections, meta


def build_mesh(sections, meta):
    positions, normals, indices = [], [], []
    for s, sm in zip(sections, meta["sections"]):
        h = s.heights
        base = len(positions) // 3
        sm["vertexStart"] = base
        sm["vertexCount"] = 73 * 73
        sm["indexStart"] = len(indices) // 3
        sm["worldX"] = s.origin_h * 720.0
        sm["worldY"] = s.origin_v * 720.0
        for y in range(2, 75):
            for x in range(2, 75):
                positions.append(((x - 2) * 10.0, (y - 2) * 10.0, h[x + y * 76]))
                xm, xp = max(2, x - 1), min(74, x + 1)
                ym, yp = max(2, y - 1), min(74, y + 1)
                dfdx = (h[xp + y * 76] - h[xm + y * 76]) / 20.0
                dfdy = (h[x + yp * 76] - h[x + ym * 76]) / 20.0
                nx, ny, nz = -dfdx, -dfdy, 1.0
                mag = (nx * nx + ny * ny + nz * nz) ** 0.5
                normals.append((nx / mag, ny / mag, nz / mag))
        lw = 73
        for ly in range(72):
            for lx in range(72):
                A = base + ly * lw + lx
                B = A + 1
                C = A + lw
                D = C + 1
                indices.extend((D, C, A, B, D, A))
        sm["indexCount"] = len(indices) - sm["indexStart"] * 3
    return positions, normals, indices


def main():
    if len(sys.argv) < 3:
        print(__doc__)
        return 2
    src, outdir = sys.argv[1], sys.argv[2]
    version, sections, meta = parse_gnd(src)
    positions, normals, indices = build_mesh(sections, meta)
    os.makedirs(outdir, exist_ok=True)
    with open(os.path.join(outdir, "terrain.bin"), "wb") as f:
        for pos, nrm in zip(positions, normals):
            f.write(struct.pack("<ffffff", pos[0], pos[1], pos[2], nrm[0], nrm[1], nrm[2]))
    with open(os.path.join(outdir, "terrain_idx.bin"), "wb") as f:
        f.write(struct.pack("<%dI" % len(indices), *indices))
    meta["vertexStrideFloats"] = 6
    meta["indexType"] = "uint32"
    meta["coords"] = "trainz z-up; viewer rotates -90deg X"
    with open(os.path.join(outdir, "terrain.json"), "w") as f:
        json.dump(meta, f, indent=1)
    print(f"GND v{version}: {len(sections)} sections, "
          f"{len(positions):,} vertices, {len(indices)//3:,} triangles")
    for sm in meta["sections"]:
        print("  section (%3d,%3d) %s verts=%d idx=%d heights %.1f..%.1f water=%d "
              "consumed=%d/%s" % (sm["originH"], sm["originV"], sm["type"],
                                  sm["vertexCount"], sm["indexCount"],
                                  sm["heightMin"], sm["heightMax"],
                                  sm["water"], sm["bytesConsumed"], sm["bytesToMinimap"]))
    return 0


if __name__ == "__main__":
    sys.exit(main())
