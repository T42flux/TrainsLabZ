"""export_scene.py - Trainz mobile route -> TrainzLab binary scene assets.

Reads (read-only):
  ja-lab/data/british-midlands/mapfile.gnd + mapfile.trk   (route working copy)
  <dump>/builtin/mobile-2.ja, Base.ja ...                  (.ja archives, train meshes)

Writes into <outdir> (default trainzlab/assets/british-midlands):
  terrain.bin   f32[vertexCount*9] interleaved p(3) n(3) rgb(3), then u32[indexCount]
  track.bin     f32[pointCount*3], then u32[segmentCount*2]
  train.bin     per car: f32[vertexCount*6] p(3) n(3), then u32[indexCount]
  manifest.json counts + section table + train car table

Coordinate convention (documented in README):
  Trainz is z-up right-handed. Export is OpenGL y-up: (x, y, z)_trainz -> (x, z, -y).
  1 unit = 1 metre. Heights are stored as float32 metres (no divisor).

Terrain placement (verified in ja-lab/scripts/diag_terrain.py):
  section world origin = (originH*720, originV*720); the usable grid is the
  76x76 classic vertex table rows/cols 2..74 (73 points, 10 m spacing); the
  3 margin columns/rows duplicate the neighbouring section and give the edge
  normals support. Shared edges of adjacent sections match to 0.000 m and the
  raw track z agrees with this surface (median 0.00 m, p90 0.40 m).

Usage:
    python export_scene.py [--route DIR] [--out DIR] [--dump DIR] [--no-train]
"""
import argparse
import json
import math
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gnd_read import parse_gnd  # noqa: E402
from trk_read import parse_vertices as parse_trk_vertices, build_segments  # noqa: E402
from im_read import parse_im  # noqa: E402
from ja_format import JaArchive  # noqa: E402

DEFAULT_ROUTE = r"C:\Users\tracy\trainsimarchive\ja-lab\data\british-midlands"
DEFAULT_OUT = r"C:\Users\tracy\trainsimarchive\trainzlab\assets\british-midlands"
DEFAULT_DUMP = r"C:\Users\tracy\Downloads\Trainz mobile\files\TrainzResources"

GRID = 76
USABLE = 73
COL_OFF = 2           # first usable column/row in the classic table
CELL = 10.0           # metres between grid points
TILE = 720.0          # metres per section

TRAIN_SOURCES = [
    # (archive relative path, entry path suffix, car name, allow_partial)
    # NOTE: every locomotive body in the dump is multi-segment CFIL and cannot
    # be fully decoded with the current tools; the logwagon body below is the
    # segment-1 prefix (low-LOD body chunk complete, trims missing).
    (r"builtin\android-1.ja",
     "hash-6F/kuid _1 100072/logwagon_test_body/logwagon_test_body_low.im",
     "logwagon_test_body_low", True),
    (r"builtin\mobile-2.ja", "hash-E4/kuid _1 101230/ger_coastercar_front.im",
     "ger_coastercar_front", False),
    (r"builtin\mobile-2.ja", "hash-E5/kuid _1 101231/ger_coastercar_middle.im",
     "ger_coastercar_middle", False),
]


def to_gl(x, y, z):
    return x, z, -y


def height_color(h, hmin, hmax, up):
    """Height/slope vertex colour; up = normal.y."""
    t = 0.0 if hmax <= hmin else max(0.0, min(1.0, (h - hmin) / (hmax - hmin)))
    if t < 0.5:
        k = t * 2.0
        r = 0.30 + (0.52 - 0.30) * k
        g = 0.45 + (0.55 - 0.45) * k
        b = 0.22 + (0.32 - 0.22) * k
    else:
        k = (t - 0.5) * 2.0
        r = 0.52 + (0.62 - 0.52) * k
        g = 0.55 + (0.58 - 0.55) * k
        b = 0.32 + (0.54 - 0.32) * k
    slope = max(0.0, min(1.0, 1.0 - up))
    shade = 1.0 - 0.35 * slope
    return r * shade, g * shade, b * shade


def build_terrain(sections, version):
    """Returns (float_list, u32_list, section_table)."""
    verts, indices, table = [], [], []
    hmin = min(min(s.heights) for s in sections)
    hmax = max(max(s.heights) for s in sections)
    for s in sections:
        h = s.heights
        base = len(verts) // 9
        table.append({
            "h": s.origin_h, "v": s.origin_v,
            "worldX": s.origin_h * TILE, "worldY": s.origin_v * TILE,
            "vertexStart": base, "vertexCount": USABLE * USABLE,
            "indexStart": len(indices) // 3,
            "heightMin": round(min(h), 3), "heightMax": round(max(h), 3),
            "water": len(s.water),
        })
        for gy in range(USABLE):
            for gx in range(USABLE):
                gxi, gyi = gx + COL_OFF, gy + COL_OFF
                hh = h[gyi * GRID + gxi]
                wx = s.origin_h * TILE + gx * CELL
                wy = s.origin_v * TILE + gy * CELL
                # normals from central differences on the full 76-grid
                xm, xp = max(0, gxi - 1), min(GRID - 1, gxi + 1)
                ym, yp = max(0, gyi - 1), min(GRID - 1, gyi + 1)
                dfdx = (h[gyi * GRID + xp] - h[gyi * GRID + xm]) / ((xp - xm) * CELL)
                dfdy = (h[yp * GRID + gxi] - h[ym * GRID + gxi]) / ((yp - ym) * CELL)
                nx, ny, nz = -dfdx, -dfdy, 1.0
                mag = math.sqrt(nx * nx + ny * ny + nz * nz)
                nx, ny, nz = nx / mag, ny / mag, nz / mag
                gx3, gy3, gz3 = to_gl(nx, ny, nz)
                r, g, b = height_color(hh, hmin, hmax, ny)
                verts.extend((wx, hh, -wy, gx3, gy3, gz3, r, g, b))
        for ly in range(USABLE - 1):
            for lx in range(USABLE - 1):
                a = base + ly * USABLE + lx
                b = a + 1
                c = a + USABLE
                d = c + 1
                indices.extend((d, c, a, b, d, a))   # CCW seen from +Y (above)
    return verts, indices, table, hmin, hmax


def validate_seams(sections):
    """Max height mismatch on every shared edge between adjacent sections,
    using the usable grid (rows/cols 2..74)."""
    by = {(s.origin_h, s.origin_v): s for s in sections}
    worst = 0.0
    checked = 0
    for s in sections:
        east = by.get((s.origin_h + 1, s.origin_v))
        if east:
            checked += 1
            for i in range(USABLE):
                a = s.heights[(i + COL_OFF) * GRID + (USABLE - 1 + COL_OFF)]
                b = east.heights[(i + COL_OFF) * GRID + COL_OFF]
                worst = max(worst, abs(a - b))
        north = by.get((s.origin_h, s.origin_v + 1))
        if north:
            checked += 1
            for i in range(USABLE):
                a = s.heights[(USABLE - 1 + COL_OFF) * GRID + (i + COL_OFF)]
                b = north.heights[COL_OFF * GRID + (i + COL_OFF)]
                worst = max(worst, abs(a - b))
    return checked, worst


TRACK_HALF_WIDTH = 0.4   # metres; segments exported as thin quads, not GL lines


def validate_track_heights(sections, points):
    """Raw track z must sit on the exported terrain surface (rails ~0-0.4 m up)."""
    diffs = []
    outside = 0
    for p in points:
        wx, wy, wz = p["w"]
        h = None
        for s in sections:
            lx, ly = wx - s.origin_h * TILE, wy - s.origin_v * TILE
            if 0 <= lx <= TILE and 0 <= ly <= TILE:
                gx = lx / CELL + COL_OFF
                gy = ly / CELL + COL_OFF
                x0 = min(GRID - 2, int(gx))
                y0 = min(GRID - 2, int(gy))
                fx, fy = gx - x0, gy - y0
                def hh(ix, iy):
                    return s.heights[iy * GRID + ix]
                h = ((hh(x0, y0) * (1 - fx) + hh(x0 + 1, y0) * fx) * (1 - fy) +
                     (hh(x0, y0 + 1) * (1 - fx) + hh(x0 + 1, y0 + 1) * fx) * fy)
                break
        if h is None:
            outside += 1
        else:
            diffs.append(abs(wz - h))
    diffs.sort()
    n = len(diffs)
    median = diffs[n // 2] if n else float("nan")
    p90 = diffs[9 * n // 10] if n else float("nan")
    print("  track z vs terrain: median %.2f m, p90 %.2f m, %d/%d outside sections"
          % (median, p90, outside, len(points)))
    return median


def build_track(points):
    """Each nearest-neighbour edge becomes a 2-triangle quad of width 0.8 m."""
    verts, indices = [], []
    edges = build_segments(points)
    for a, b in sorted(edges):
        x0, y0, z0 = points[a]["w"]
        x1, y1, z1 = points[b]["w"]
        dx, dy = x1 - x0, y1 - y0
        length = math.hypot(dx, dy)
        if length < 1e-6:
            continue
        px = -dy / length * TRACK_HALF_WIDTH
        py = dx / length * TRACK_HALF_WIDTH
        base = len(verts) // 3
        for wx, wy, wz in ((x0 + px, y0 + py, z0), (x0 - px, y0 - py, z0),
                           (x1 + px, y1 + py, z1), (x1 - px, y1 - py, z1)):
            gx, gy, gz = to_gl(wx, wy, wz)
            verts.extend((gx, gy, gz))
        indices.extend((base, base + 1, base + 2, base + 1, base + 3, base + 2))
    return verts, indices, edges


def pick_spawn(points, edges):
    cx = sum(p["w"][0] for p in points) / len(points)
    cy = sum(p["w"][1] for p in points) / len(points)
    best = min(range(len(points)),
               key=lambda i: (points[i]["w"][0] - cx) ** 2 + (points[i]["w"][1] - cy) ** 2)
    heading = 0.0
    best_len = None
    for (a, b) in edges:
        if best in (a, b):
            j = b if a == best else a
            dx = points[j]["w"][0] - points[best]["w"][0]
            dy = points[j]["w"][1] - points[best]["w"][1]
            n = dx * dx + dy * dy
            if n > 0.01 and (best_len is None or n < best_len):
                best_len = n
                heading = math.atan2(dy, dx)
    return points[best]["w"], heading


def load_train_cars(dump):
    from im_read import parse_im_truncated
    cars = []
    for rel, suffix, name, allow_partial in TRAIN_SOURCES:
        path = os.path.join(dump, rel)
        with JaArchive(path) as ja:
            rec = next((r for r in ja.records if r["name"].endswith(suffix)), None)
            if rec is None:
                print("  !! entry not found: %s in %s" % (suffix, path))
                continue
            data, complete, detail = ja.get_data(rec, allow_partial=allow_partial)
            chk = ja.check(rec, data)
            if not complete and not allow_partial:
                print("  !! %s not complete (complete=%s crc=%s)" % (name, complete, chk))
                continue
            print("  %s: %s (%d bytes%s)" %
                  (name, detail, len(data),
                   "" if complete else ", PARTIAL - segment 2 unavailable"))
            tmp = os.path.join(os.environ.get("TEMP", "."), "_trainzlab_%s.im" % name)
            with open(tmp, "wb") as f:
                f.write(data)
            im = parse_im_truncated(tmp)
            os.remove(tmp)
        verts, indices = [], []
        lmin, lmax = [1e9] * 3, [-1e9] * 3
        for ch in im["meshes"]:
            g = ch["geom"]
            base = len(verts) // 6
            normals = g.get("normals") or []
            for i, p in enumerate(g["positions"]):
                gx, gy, gz = to_gl(*p)
                n = normals[i] if i < len(normals) else (0.0, 0.0, 1.0)
                n = to_gl(*n)
                verts.extend((gx, gy, gz, n[0], n[1], n[2]))
                for k in range(3):
                    lmin[k] = min(lmin[k], p[k])
                    lmax[k] = max(lmax[k], p[k])
            indices.extend(base + i for i in g["indices"])
        length = lmax[1] - lmin[1]          # trainz +Y = length axis
        cars.append({"name": name, "verts": verts, "indices": indices,
                     "length": round(length, 3), "partial": (not complete),
                     "source": "%s:%s" % (rel, suffix),
                     "boundsMin": [round(v, 3) for v in lmin],
                     "boundsMax": [round(v, 3) for v in lmax],
                     "tris": len(indices) // 3, "vertsN": len(verts) // 6})
    return cars


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--route", default=DEFAULT_ROUTE)
    ap.add_argument("--out", default=DEFAULT_OUT)
    ap.add_argument("--dump", default=DEFAULT_DUMP)
    ap.add_argument("--no-train", action="store_true")
    args = ap.parse_args()

    gnd_path = os.path.join(args.route, "mapfile.gnd")
    trk_path = os.path.join(args.route, "mapfile.trk")
    os.makedirs(args.out, exist_ok=True)

    print("GND:", gnd_path)
    version, sections, _ = parse_gnd(gnd_path)
    checked, worst = validate_seams(sections)
    print("  v%d, %d sections, %d shared edges, worst seam mismatch %.4f m"
          % (version, len(sections), checked, worst))
    if worst > 0.01:
        print("  !! seam validation FAILED - placement assumptions wrong")
        return 1

    verts, indices, table, hmin, hmax = build_terrain(sections, version)
    with open(os.path.join(args.out, "terrain.bin"), "wb") as f:
        f.write(struct.pack("<%df" % len(verts), *verts))
        f.write(struct.pack("<%dI" % len(indices), *indices))
    print("  terrain.bin: %d verts, %d tris, heights %.1f..%.1f m"
          % (len(verts) // 9, len(indices) // 3, hmin, hmax))

    print("TRK:", trk_path)
    trk_points = parse_trk_vertices(open(trk_path, "rb").read())
    median_error = validate_track_heights(sections, trk_points)
    if median_error > 2.0:
        print("  !! track/terrain agreement failed - grid mapping likely wrong")
        return 1
    tverts, tindices, tedges = build_track(trk_points)
    spawn, heading = pick_spawn(trk_points, tedges)
    sx, sy, sz = to_gl(*spawn)
    with open(os.path.join(args.out, "track.bin"), "wb") as f:
        f.write(struct.pack("<%df" % len(tverts), *tverts))
        f.write(struct.pack("<%dI" % len(tindices), *tindices))
    print("  track.bin: %d points, %d segments (%d quads), spawn (%.1f,%.1f,%.1f) heading %.3f rad"
          % (len(tverts) // 3, len(tedges), len(tindices) // 6, sx, sy, sz, heading))

    train_table = []
    if not args.no_train:
        print("train: extracting complete rolling-stock meshes from", args.dump)
        cars = load_train_cars(args.dump)
        if cars:
            with open(os.path.join(args.out, "train.bin"), "wb") as f:
                offset = 0
                for car in cars:
                    vbytes = struct.pack("<%df" % len(car["verts"]), *car["verts"])
                    ibytes = struct.pack("<%dI" % len(car["indices"]), *car["indices"])
                    f.write(vbytes)
                    f.write(ibytes)
                    train_table.append({
                        "name": car["name"], "byteOffset": offset,
                        "vertexStrideFloats": 6, "vertexCount": car["vertsN"],
                        "indexOffset": offset + len(vbytes), "indexCount": len(car["indices"]),
                        "tris": car["tris"], "length": car["length"],
                        "partial": car["partial"], "source": car["source"],
                        "boundsMin": car["boundsMin"], "boundsMax": car["boundsMax"],
                    })
                    offset += len(vbytes) + len(ibytes)
            print("  train.bin: %d cars, %d tris total" %
                  (len(cars), sum(c["tris"] for c in cars)))
        else:
            print("  !! no complete car meshes extracted")

    manifest = {
        "generator": "export_scene.py",
        "coords": "OpenGL y-up: (x,y,z)_trainz -> (x,z,-y); metres",
        "terrain": {
            "file": "terrain.bin", "vertexStrideFloats": 9, "indexType": "u32",
            "vertexCount": len(verts) // 9, "indexCount": len(indices),
            "indexByteOffset": len(verts) * 4,
            "heightMin": round(hmin, 3), "heightMax": round(hmax, 3),
            "tile": TILE, "cell": CELL, "usable": USABLE,
            "sections": table,
        },
        "track": {
            "file": "track.bin", "mode": "triangles", "vertexStrideFloats": 3,
            "pointCount": len(tverts) // 3, "segmentCount": len(tedges),
            "indexCount": len(tindices), "indexByteOffset": len(tverts) * 4,
            "indexType": "u32", "width": TRACK_HALF_WIDTH * 2,
            "spawn": {"position": [round(sx, 3), round(sy, 3), round(sz, 3)],
                      "heading": round(heading, 5)},
        },
        "train": {"file": "train.bin", "cars": train_table},
    }
    with open(os.path.join(args.out, "manifest.json"), "w") as f:
        json.dump(manifest, f, indent=1)
    print("manifest.json written to", args.out)
    return 0


def split_pairs(flat):
    return [(flat[i], flat[i + 1]) for i in range(0, len(flat), 2)]


if __name__ == "__main__":
    sys.exit(main())
