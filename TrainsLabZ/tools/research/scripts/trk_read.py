"""trk_read.py - read Trainz .trk track files, export track points/segments.

Reversed from the British Midlands mapfile.trk:
  - xVkt records (61 bytes): tag + u32 -2 + u32 -1 + u32 41 + u32 3
    + i16 boardH + i16 boardV + f32 x,y,z (board-local metres) + ...
  - world position = board * 720 + local.
  - tSkt records (~50 bytes) are track spline metadata; connectivity is not
    yet decoded, so segments are approximated by nearest-neighbour edges
    (same board, distance < gate, max 3 edges/node, no duplicate points).

Usage:
    python trk_read.py <mapfile.trk> <outdir>

Writes track.json: {"points": [[x,y,z],...], "segments": [[i,j],...],
                    "boards": [...], "approx": true}
"""
import json
import os
import struct
import sys

TAG = b"xVkt"
REC = 61
GATE = 12.0


def parse_vertices(d):
    offs = []
    i = d.find(TAG)
    while i != -1:
        offs.append(i)
        i = d.find(TAG, i + 1)
    pts = []
    for o in offs:
        if o + REC > len(d):
            continue
        bh, bv = struct.unpack_from("<hh", d, o + 20)
        x, y, z = struct.unpack_from("<fff", d, o + 24)
        wx = bh * 720.0 + x
        wy = bv * 720.0 + y
        pts.append({"w": (wx, wy, z), "board": (bh, bv), "local": (x, y, z)})
    return pts


def build_segments(pts, gate=GATE, max_edges=3):
    """Nearest-neighbour approximation of track connectivity."""
    buckets = {}
    for i, p in enumerate(pts):
        buckets.setdefault(p["board"], []).append(i)
    edges = {}
    for board, idxs in buckets.items():
        for a in range(len(idxs)):
            i = idxs[a]
            cand = []
            for b in range(len(idxs)):
                if a == b:
                    continue
                j = idxs[b]
                dx = pts[i]["w"][0] - pts[j]["w"][0]
                dy = pts[i]["w"][1] - pts[j]["w"][1]
                dz = pts[i]["w"][2] - pts[j]["w"][2]
                d2 = dx * dx + dy * dy + dz * dz
                if d2 < gate * gate:
                    cand.append((d2, j))
            cand.sort()
            for d2, j in cand[:max_edges]:
                key = (min(i, j), max(i, j))
                edges[key] = d2 ** 0.5
    return edges


def main():
    if len(sys.argv) < 3:
        print(__doc__)
        return 2
    src, outdir = sys.argv[1], sys.argv[2]
    d = open(src, "rb").read()
    pts = parse_vertices(d)
    if not pts:
        print("no xVkt vertices found")
        return 1
    xs = [p["w"][0] for p in pts]
    ys = [p["w"][1] for p in pts]
    zs = [p["w"][2] for p in pts]
    edges = build_segments(pts)
    boards = {}
    for p in pts:
        boards[p["board"]] = boards.get(p["board"], 0) + 1
    print(f"xVkt vertices: {len(pts)}")
    print(f"  world x {min(xs):.1f}..{max(xs):.1f}  y {min(ys):.1f}..{max(ys):.1f} "
          f" z {min(zs):.1f}..{max(zs):.1f}")
    print(f"  boards: {len(boards)}; approx segments: {len(edges)}")
    lens = sorted(edges.values())
    if lens:
        print("  segment length median %.1f m max %.1f m" % (lens[len(lens)//2], lens[-1]))
    out = {
        "points": [[round(p["w"][0], 2), round(p["w"][1], 2), round(p["w"][2], 2)] for p in pts],
        "boards": [[p["board"][0], p["board"][1]] for p in pts],
        "segments": [[i, j] for (i, j) in sorted(edges)],
        "approx": True,
        "coords": "trainz z-up, world metres",
    }
    os.makedirs(outdir, exist_ok=True)
    with open(os.path.join(outdir, "track.json"), "w") as f:
        json.dump(out, f)
    print(f"wrote {os.path.join(outdir, 'track.json')}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
