"""build_v1_assets.py - TrainzLab v1 data pipeline.

Exports the British Midlands route from the mobile dump into the engine-ready
binary assets defined by the v1 contract (see trainzlab/README + report 08):

  manifest.json   material table, counts, notes (terrain section preserved)
  track.bin       v2: TLTR + vertices + edges + junctions
  scenery.bin     v1: TLSC + mesh table + placements + string pool
  consist.bin     v1: TLCS + vehicles (body + bogey parts, attachment offsets)
  textures/*.png  decoded materials (RGBA8/DXT1/3/5)

Sources (all read-only):
  route:   ja-lab/data/british-midlands/mapfile.{gnd,trk,obs}
  session: Downloads/.../UserData/local/hash-B4/kuid _2 7464739/profile.dat
  archives: Downloads/.../TrainzResources/*.ja

Consist: the session stores an empty consist list (portal-spawned), so the
pipeline uses the corpus' named "UK Passenger Deltic" consist (kuid
447264:100013) - see report 08.
"""
import argparse
import json
import math
import os
import struct
import sys
import time
from collections import defaultdict

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ja_format import JaArchive, JaError  # noqa: E402
from chump_read import parse_chump, ChumpError  # noqa: E402
from mesh_read import parse_jirf, flatten_mesh, MeshParseError  # noqa: E402
from texture_decode import (decode_texture, png_bytes, TextureError,  # noqa: E402
                            parse_container, detect_codec)
from gnd_read import parse_gnd  # noqa: E402

ROOT = r"C:\Users\tracy\trainsimarchive"
ROUTE = os.path.join(ROOT, "ja-lab", "data", "british-midlands")
DUMP = r"C:\Users\tracy\Downloads\Trainz mobile\files\TrainzResources"
SESSION = r"C:\Users\tracy\Downloads\Trainz mobile\files\UserData\local\hash-B4\kuid _2 7464739"
OUT = os.path.join(ROOT, "trainzlab", "assets", "british-midlands")
INVENTORY = os.path.join(ROOT, "ja-lab", "out", "asset_inventory.json")

ARCHIVES = ["Base.ja", "Data.ja", "prebuilt.ja", r"builtin\android-1.ja",
            r"builtin\android-2.ja", r"builtin\mobile-1.ja",
            r"builtin\mobile-2.ja", r"builtin\mobile-3.ja"]

CONSIST_NAME = "UK Passenger Deltic"
CONSIST_KUID = "447264:100013"
VEHICLES = [(-1, 100030), (-1, 100106), (-1, 100107), (-1, 100108)]

TRACK_BIN = "track.bin"
SCENERY_BIN = "scenery.bin"
CONSIST_BIN = "consist.bin"

TEXTURE_BUDGET = 300 * 1024 * 1024
TRI_BUDGET = 2_500_000
MESH_BUDGET = 400
SKIP_NAME_HINTS = ("shadow", "art_icon", "art_512", "alpha_numbers")


def log(*parts):
    print(" ".join(str(p) for p in parts), flush=True)


# --------------------------------------------------------------------------
# Corpus access
# --------------------------------------------------------------------------
class Corpus:
    def __init__(self):
        self.archives = {}
        self.entry_cache = {}
        self.dir_archive = {}

    def load_inventory(self, path):
        inv = json.load(open(path, encoding="utf-8"))
        for key, info in inv["assets"].items():
            self.dir_archive[key] = info["archive"]
        self.inventory = inv["assets"]

    def _ja(self, rel):
        ja = self.archives.get(rel)
        if ja is None:
            ja = JaArchive(os.path.join(DUMP, rel))
            self.archives[rel] = ja
        return ja

    def archive_for_dir(self, d):
        return self.dir_archive.get(d)

    def find_dir(self, content_id, user_id=-1, revision=0):
        """Find asset dir for kuid user:content. Returns (dir, archive) or None."""
        suffix = "kuid _1 %d" % content_id if user_id == -1 else \
            "kuid %d %d" % (user_id, content_id)
        suffix2 = "kuid2 _1 %d" % content_id
        for key, arch in self.dir_archive.items():
            base = key.split("/")[-1]
            if base == suffix or base == suffix2:
                return key, arch
            if base.startswith(suffix + " ") or base.startswith(suffix2 + " "):
                return key, arch
        return None

    def read(self, archive, name):
        key = (archive, name)
        if key in self.entry_cache:
            return self.entry_cache[key]
        ja = self._ja(archive)
        for r in ja.records:
            if r["name"] == name:
                data, complete, detail = ja.get_data(r, allow_partial=False)
                self.entry_cache[key] = data
                return data
        raise KeyError("%s not in %s" % (name, archive))

    def files_under(self, archive, prefix):
        ja = self._ja(archive)
        return [r["name"] for r in ja.records if r["name"].startswith(prefix + "/")]

    def close(self):
        for ja in self.archives.values():
            ja.close()


# --------------------------------------------------------------------------
# Track graph
# --------------------------------------------------------------------------
def parse_trk_raw(path):
    d = open(path, "rb").read()
    verts, tail_id, tail_next = [], [], []
    offs = []
    i = d.find(b"xVkt")
    while i != -1:
        offs.append(i)
        i = d.find(b"xVkt", i + 1)
    for o in offs:
        bh, bv = struct.unpack_from("<hh", d, o + 20)
        x, y, z = struct.unpack_from("<fff", d, o + 24)
        verts.append((bh * 720.0 + x, bv * 720.0 + y, z))
        tail_id.append(struct.unpack_from("<H", d, o + 36)[0])
        tail_next.append(struct.unpack_from("<H", d, o + 41)[0])
    tskt, rbkt = [], []
    i = 16
    while i + 50 <= len(d):
        tag = d[i:i + 4]
        if tag == b"tSkt":
            tskt.append(struct.unpack_from("<12I", d, i + 4))
            i += 50
        elif tag == b"rBkt":
            rec = struct.unpack_from("<15I", d, i + 4)
            rbkt.append(rec)
            i += 67
        elif tag == b"xVkt":
            i += 61
        else:
            i += 1
    return verts, tail_id, tail_next, tskt, rbkt


def build_track_graph(route):
    verts, tail_id, tail_next, tskt, rbkt = parse_trk_raw(
        os.path.join(route, "mapfile.trk"))
    n = len(verts)
    P = np.array(verts, dtype=float)
    D = np.sqrt(((P[:, None, :] - P[None, :, :]) ** 2).sum(-1))
    edges = {}

    # 1) tSkt edges: ids are serial/2 - 1 (validated against xVkt tail serials);
    #    the table also carries long spline chords (up to 2.5 km) whose
    #    intermediate geometry is not present in xVkt, so cap at 150 m.
    tskt_ok = 0
    tskt_long = 0
    for r in tskt:
        a, b = r[4] // 2 - 1, r[5] // 2 - 1
        if 0 <= a < n and 0 <= b < n and a != b:
            dd = D[a, b]
            if dd <= 150.0:
                edges[(min(a, b), max(a, b))] = dd
                tskt_ok += 1
            else:
                tskt_long += 1

    # 2) Gabriel graph on xVkt positions (keeps genuine chains, drops jumps)
    gabriel = 0
    for a in range(n):
        for b in range(a + 1, n):
            r = D[a, b]
            if r > 30.0:
                continue
            mid = (P[a] + P[b]) / 2.0
            if not np.any(np.sqrt(((P - mid) ** 2).sum(-1)) < r / 2.0 - 1e-6):
                edges[(a, b)] = r
                gabriel += 1

    # 3) stitch loose ends up to 50 m (varied vertex spacing)
    adj = defaultdict(set)
    for a, b in edges:
        adj[a].add(b)
        adj[b].add(a)
    ends = [v for v in adj if len(adj[v]) == 1]
    stitched = 0
    for v in ends:
        if len(adj[v]) != 1:
            continue
        cand = [w for w in ends if w != v and w not in adj[v] and D[v, w] <= 30.0]
        if cand:
            w = min(cand, key=lambda w: D[v, w])
            adj[v].add(w)
            adj[w].add(v)
            edges[(min(v, w), max(v, w))] = D[v, w]
            stitched += 1

    junctions = sorted(v for v in adj if len(adj[v]) >= 3)
    total = sum(D[a, b] for a in adj for b in adj[a] if a < b)
    stats = {
        "vertices": n,
        "edges": len(edges),
        "junctions": len(junctions),
        "tskt_records": len(tskt),
        "tskt_edges_used": tskt_ok,
        "tskt_long_dropped": tskt_long,
        "gabriel_edges": gabriel,
        "stitched_ends": stitched,
        "total_length_m": round(float(total), 1),
    }
    return P, edges, junctions, stats


def to_gl(p):
    return (p[0], p[2], -p[1])


# --------------------------------------------------------------------------
# Mesh/material table
# --------------------------------------------------------------------------
class MeshTable:
    def __init__(self):
        self.meshes = []          # dicts: verts, indices, materialId, nameIdx
        self.materials = []       # dicts: name, texture, baseColor, doubleSided
        self.material_key = {}
        self.texture_files = {}   # entry name -> png rel path
        self.texture_bytes = 0
        self.texture_codecs = defaultdict(int)
        self.strings = []
        self.string_index = {}
        self.names = []
        self.skipped = []

    def string(self, s):
        idx = self.string_index.get(s)
        if idx is None:
            idx = len(self.strings)
            self.string_index[s] = idx
            self.strings.append(s)
        return idx

    def material(self, mat, texture_rel):
        key = (mat["name"], texture_rel, tuple(mat["color"]),
               mat.get("doubleSided", False))
        mid = self.material_key.get(key)
        if mid is None:
            mid = len(self.materials)
            self.material_key[key] = mid
            self.materials.append({
                "id": mid,
                "name": mat["name"],
                "texture": texture_rel,
                "baseColor": [round(c, 4) for c in mat["color"]],
                "doubleSided": bool(mat.get("doubleSided")),
            })
        return mid

    def add_mesh(self, name, verts, indices, material_id):
        self.meshes.append({
            "name": name, "verts": verts, "indices": indices,
            "materialId": material_id, "nameIdx": self.string(name),
        })
        return len(self.meshes) - 1

    def tri_count(self):
        return sum(len(m["indices"]) // 3 for m in self.meshes)


def basename_lower(path):
    return path.replace("\\", "/").rsplit("/", 1)[-1].lower()


class AssetExtractor:
    """Extracts meshes + textures for one asset dir into the shared table."""

    def __init__(self, corpus, meshtable, outdir):
        self.c = corpus
        self.mt = meshtable
        self.outdir = outdir
        self.texdir = os.path.join(outdir, "textures")
        os.makedirs(self.texdir, exist_ok=True)

    def list_asset_files(self, directory, archive):
        return self.c.files_under(archive, directory)

    def pick_texture_entry(self, files, tex_path):
        base = basename_lower(tex_path)
        for f in files:
            if basename_lower(f) == base:
                return f
        stem = base.rsplit(".", 1)[0]
        for f in files:
            fb = basename_lower(f)
            if fb.rsplit(".", 1)[0] == stem:
                return f
        return None

    def texture_png(self, entry):
        if entry in self.mt.texture_files:
            return self.mt.texture_files[entry]
        if self.mt.texture_bytes >= TEXTURE_BUDGET:
            raise TextureError("texture budget exhausted")
        blob = None
        for rel in ARCHIVES:
            try:
                blob = self.c.read(rel, entry)
                break
            except KeyError:
                continue
        if blob is None:
            raise TextureError("texture entry not found: %s" % entry)
        try:
            rgba, codec, w, h = decode_texture(blob)
        except TextureError:
            return None
        name = "tex_%04d.png" % (len(self.mt.texture_files) + 1)
        data = png_bytes(rgba)
        with open(os.path.join(self.texdir, name), "wb") as f:
            f.write(data)
        rel = "textures/" + name
        self.mt.texture_files[entry] = rel
        self.mt.texture_bytes += len(data)
        self.mt.texture_codecs[codec] += 1
        return rel

    def extract_asset(self, directory, archive, name_prefix, include_shadow=False):
        """Add all meshes of an asset to the table. Returns [mesh ids]."""
        files = self.list_asset_files(directory, archive)
        mesh_files = [f for f in files
                      if f.lower().endswith((".im", ".pm"))
                      and f.lower().startswith(directory.lower() + "/")]
        if not include_shadow:
            mesh_files = [f for f in mesh_files
                          if not any(h in f.lower() for h in SKIP_NAME_HINTS)]
        mesh_files.sort(key=lambda f: -self._stored_size(f))
        ids = []
        for mf in mesh_files:
            try:
                data = self.c.read(archive, mf)
                parsed = parse_jirf(data)
            except (KeyError, JaError, MeshParseError) as e:
                self.mt.skipped.append("%s: %s" % (mf, e))
                continue
            for mesh in flatten_mesh(parsed, name_prefix):
                tex_rel = None
                for tex in mesh["material"]["textures"]:
                    entry = self.pick_texture_entry(files, tex)
                    if entry is None:
                        continue
                    try:
                        tex_rel = self.texture_png(entry)
                    except (TextureError, JaError, KeyError) as e:
                        self.mt.skipped.append("tex %s: %s" % (entry, e))
                        continue
                    if tex_rel:
                        break
                mid = self.mt.material(mesh["material"], tex_rel)
                mid_id = self.mt.add_mesh(mesh["name"], mesh["verts"],
                                          mesh["indices"], mid)
                ids.append(mid_id)
        return ids

    def _stored_size(self, name):
        return len(name)


# --------------------------------------------------------------------------
# OBJ (obs) parser
# --------------------------------------------------------------------------
def parse_obs(path):
    """Parse mapfile.obs JBOm (64 B) and sbom (61 B) placements.

    Record layouts (offsets relative to record start; little-endian):
      JBOm: 4CC, u32 content, i32 user, u32 ver=44, u32 4, 6 bytes flags,
            f32 x,y,z, f32 rotation (rad), ... u32 serial at +60
      sbom: 4CC, u32 content, i32 user, u32 ver=41, 5 bytes flags,
            f32 x,y,z, f32 rotation (rad), ... u32 serial at +57
    """
    d = open(path, "rb").read()
    placements = []
    skipped = defaultdict(int)
    pos = 0
    n = len(d)
    while pos + 4 <= n:
        tag = d[pos:pos + 4]
        if tag == b"JBOm" and pos + 64 <= n:
            cid = struct.unpack_from("<I", d, pos + 4)[0]
            user = struct.unpack_from("<i", d, pos + 8)[0]
            x, y, z, rot = struct.unpack_from("<4f", d, pos + 30)
            placements.append({"content": cid, "user": user,
                               "pos": (x, y, z), "rot": rot, "tag": "JBOm"})
            pos += 64
        elif tag == b"sbom" and pos + 61 <= n:
            cid = struct.unpack_from("<I", d, pos + 4)[0]
            user = struct.unpack_from("<i", d, pos + 8)[0]
            x, y, z, rot = struct.unpack_from("<4f", d, pos + 21)
            placements.append({"content": cid, "user": user,
                               "pos": (x, y, z), "rot": rot, "tag": "sbom"})
            pos += 61
        else:
            skipped[tag.decode("latin1", "replace")] += 1
            # skip unknown record: find next known tag
            nxt = None
            for t in (b"JBOm", b"sbom"):
                i = d.find(t, pos + 4)
                if i != -1 and (nxt is None or i < nxt):
                    nxt = i
            if nxt is None:
                break
            pos = nxt
    return placements, dict(skipped)


# --------------------------------------------------------------------------
# Binary writers (contract v1)
# --------------------------------------------------------------------------
def write_track(path, P, edges, junctions):
    with open(path, "wb") as f:
        f.write(b"TLTR")
        f.write(struct.pack("<I", 2))
        f.write(struct.pack("<I", len(P)))
        for p in P:
            gx, gy, gz = to_gl(p)
            f.write(struct.pack("<3f", gx, gy, gz))
        edge_list = sorted(edges.keys())
        f.write(struct.pack("<I", len(edge_list)))
        for a, b in edge_list:
            f.write(struct.pack("<2I", a, b))
        f.write(struct.pack("<I", len(junctions)))
        for j in junctions:
            f.write(struct.pack("<I", j))


def write_scenery(path, mt, placements):
    with open(path, "wb") as f:
        f.write(b"TLSC")
        f.write(struct.pack("<I", 1))
        f.write(struct.pack("<I", len(mt.meshes)))
        for m in mt.meshes:
            verts = m["verts"]
            idx = m["indices"]
            f.write(struct.pack("<II", len(verts), len(idx)))
            f.write(struct.pack("<I", m["materialId"]))
            flat = []
            for v in verts:
                gx, gy, gz = to_gl((v[0], v[1], v[2]))
                nx, ny, nz = to_gl((v[3], v[4], v[5]))
                flat.extend((gx, gy, gz, nx, ny, nz, v[6], v[7]))
            f.write(struct.pack("<%df" % len(flat), *flat))
            f.write(struct.pack("<%dI" % len(idx), *idx))
            f.write(struct.pack("<I", m["nameIdx"]))
        f.write(struct.pack("<I", len(placements)))
        for p in placements:
            gx, gy, gz = to_gl(p["pos"])
            f.write(struct.pack("<If", p["meshId"], gx))
            f.write(struct.pack("<2f", gy, gz))
            f.write(struct.pack("<f", p["yawDeg"]))
            f.write(struct.pack("<f", p["scale"]))
            f.write(struct.pack("<I", p["nameIdx"]))
        strings = mt.strings
        f.write(struct.pack("<I", len(strings)))
        for s in strings:
            b = s.encode("utf-8", "replace")
            f.write(struct.pack("<I", len(b)))
            f.write(b)


def write_consist(path, vehicles, mt):
    with open(path, "wb") as f:
        f.write(b"TLCS")
        f.write(struct.pack("<I", 1))
        f.write(struct.pack("<I", len(vehicles)))
        part_start = 0
        all_parts = []
        for v in vehicles:
            gx, gy, gz = to_gl(v["worldPos"])
            f.write(struct.pack("<I", mt.string(v["name"])))
            f.write(struct.pack("<3f", gx, gy, gz))
            f.write(struct.pack("<f", v["worldYawDeg"]))
            f.write(struct.pack("<II", part_start, len(v["parts"])))
            for p in v["parts"]:
                px, py, pz = to_gl(p["offset"])
                all_parts.append((p["meshId"], mt.string(p["name"]),
                                  p["isBogey"], (px, py, pz), p["yawDeg"]))
            part_start += len(v["parts"])
        f.write(struct.pack("<I", len(all_parts)))
        for meshId, nameIdx, isBogey, off, yaw in all_parts:
            f.write(struct.pack("<II", meshId, nameIdx))
            f.write(struct.pack("<B3x", 1 if isBogey else 0))
            f.write(struct.pack("<3f", *off))
            f.write(struct.pack("<f", yaw))


# --------------------------------------------------------------------------
# Consist construction
# --------------------------------------------------------------------------
def find_bogey_kuid(cfg, value):
    # Legacy scalar bogey values are content IDs, not kuid-table indices.
    # F7's bogey [0] means -1:0; table entry "0" is its enginespec.
    from kuid_resolver import parse_kuid
    if isinstance(value, dict) or isinstance(value, str) and ':' in value:
        return parse_kuid(value)[:2]
    kt = cfg.get("kuid-table") or {}
    for ref in kt.values():
        if isinstance(ref, dict):
            user, cid, _rev = parse_kuid(ref)
            if user == -1 and cid == int(value):
                return user, cid
    return -1, int(value)


def extract_vehicle(extractor, corpus, user, cid, name_override=None, revision=0):
    found = corpus.find_dir(cid, user, revision)
    if not found:
        log("  !! vehicle %d:%d not found" % (user, cid))
        return None
    directory, archive = found
    cfg_name = directory + "/config.chump"
    try:
        cfg = parse_chump(corpus.read(archive, cfg_name))
    except (KeyError, ChumpError, JaError) as e:
        log("  !! vehicle %s config: %s" % (directory, e))
        return None
    name = name_override or cfg.get("username") or cfg.get("name") or directory
    body_ids = extractor.extract_asset(directory, archive, name)
    parts = [{"meshId": i, "name": "body", "isBogey": False,
              "offset": (0.0, 0.0, 0.0), "yawDeg": 0.0} for i in body_ids]

    # attachment offsets from the body file(s)
    body_files = [f for f in corpus.files_under(archive, directory)
                  if f.lower().endswith((".im", ".pm"))
                  and "shadow" not in f.lower()]
    atts = []
    for bf in body_files:
        try:
            parsed = parse_jirf(corpus.read(archive, bf))
            atts.extend(parsed["attachments"])
        except Exception:  # noqa: BLE001
            continue
    bog_offsets = {}
    for a in atts:
        low = a["name"].lower()
        if "bog" in low:
            bog_offsets[a["name"]] = a["position"]

    bogey_refs = cfg.get("bogey")
    reversed_bogeys = []
    if bogey_refs is not None and not isinstance(bogey_refs, list):
        # Older articulated locomotives export a separate bogey-1 etc,
        # rather than the later numbered bogeys container. Preserve each
        # attachment ordinal (Big Boy front/rear drive groups differ).
        numbered = {0: (bogey_refs, False)}
        for key, value in cfg.items():
            if not key.startswith("bogey-"):
                continue
            slot = key[6:]
            reversed_mount = slot.endswith("-r")
            if reversed_mount:
                slot = slot[:-2]
            if slot.isdigit():
                ordinal = int(slot)
                # The native config reader tries the normal key before the -r fallback.
                if not reversed_mount or ordinal not in numbered:
                    numbered[ordinal] = (value, reversed_mount)
        if len(numbered) > 1:
            ordered = [entry for _, entry in sorted(numbered.items())]
            bogey_refs = [value for value, _ in ordered]
            reversed_bogeys = [flag for _, flag in ordered]
    if bogey_refs is None and isinstance(cfg.get("bogeys"), dict):
        # Modern stock (e.g. the original UP DD40X) uses numbered containers.
        entries = sorted(cfg["bogeys"].items(), key=lambda pair:
                         (0, int(pair[0])) if pair[0].isdigit() else (1, pair[0]))
        bogey_refs = []
        for key, entry in entries:
            if not isinstance(entry, dict) or entry.get("bogey") is None:
                continue
            bogey_refs.append(entry["bogey"])
            flag = entry.get("reversed", 0)
            if isinstance(flag, list):
                flag = flag[0] if flag else 0
            reversed_bogeys.append(bool(flag))
    if bogey_refs is not None and not isinstance(bogey_refs, list):
        bogey_refs = [bogey_refs]
    if isinstance(bogey_refs, list) and bogey_refs:
        from kuid_resolver import parse_kuid
        offsets = [p for _, p in sorted(bog_offsets.items())] or [(0.0, 0.0, 0.0)]
        extracted = {}
        for ai, off in enumerate(offsets):
            value = bogey_refs[min(ai, len(bogey_refs) - 1)]
            buser, bcid = find_bogey_kuid(cfg, value)
            ref = value if isinstance(value, dict) else next(
                (v for v in (cfg.get('kuid-table') or {}).values()
                 if isinstance(v, dict) and parse_kuid(v)[:2] == (buser, bcid)), None)
            brev = parse_kuid(ref)[2] if ref else 0
            bfound = corpus.find_dir(bcid, buser, brev)
            if not bfound:
                log("  !! unresolved bogey %d:%d for %s" % (buser, bcid, name))
                continue
            bdir, barch = bfound
            if bdir not in extracted:
                bcfg = parse_chump(corpus.read(barch, bdir + '/config.chump'))
                if bcfg.get('kind') != 'bogey':
                    raise ValueError('Bogey resolved to non-bogey asset: ' + bdir)
                extracted[bdir] = extractor.extract_asset(bdir, barch, "%s_bogey" % name)
            for k, mid in enumerate(extracted[bdir]):
                parts.append({"meshId": mid, "name": "bogey%d_%d" % (ai, k),
                              "isBogey": True, "offset": off,
                              "yawDeg": 180.0 if ai < len(reversed_bogeys)
                              and reversed_bogeys[ai] else 0.0})
    return {"name": name, "parts": parts, "kuid": "%d:%d" % (user, cid)}


def place_consist(vehicles, P, edges):
    """Fallback spawn: walk the longest edge chain, space by vehicle length."""
    adj = defaultdict(list)
    for (a, b), dd in edges.items():
        adj[a].append((b, dd))
        adj[b].append((a, dd))
    if not adj:
        return
    # longest shortest-path chain via double BFS
    def bfs(start):
        dist = {start: 0.0}
        prev = {}
        stack = [start]
        far = start
        while stack:
            x = stack.pop()
            for y, dd in adj[x]:
                if y not in dist:
                    dist[y] = dist[x] + dd
                    prev[y] = x
                    stack.append(y)
                    if dist[y] > dist[far]:
                        far = y
        return far, prev, dist
    a = next(iter(adj))
    b, _, _ = bfs(a)
    c, prev, dist = bfs(b)
    chain = [c]
    while chain[-1] in prev:
        chain.append(prev[chain[-1]])
    chain.reverse()

    segs = []
    cum = 0.0
    for k in range(len(chain) - 1):
        key = (min(chain[k], chain[k + 1]), max(chain[k], chain[k + 1]))
        if key not in edges:
            continue
        segs.append((cum, cum + edges[key], P[chain[k]], P[chain[k + 1]]))
        cum = segs[-1][1]
    if not segs:
        return

    pos = 0.0
    for v in vehicles:
        vlen = v.get("length", 20.0)
        target = pos + vlen / 2.0
        seg = segs[-1]
        for s in segs:
            if s[0] <= target <= s[1]:
                seg = s
                break
        t = (target - seg[0]) / max(1e-6, seg[1] - seg[0])
        p0, p1 = seg[2], seg[3]
        wx = p0[0] + (p1[0] - p0[0]) * t
        wy = p0[1] + (p1[1] - p0[1]) * t
        wz = p0[2] + (p1[2] - p0[2]) * t
        v["worldPos"] = (wx, wy, wz)
        # GL y-up: forward is -Z; yaw 0 faces -Z, positive turns right (OpenTK)
        dgx = p1[0] - p0[0]
        dgz = -(p1[1] - p0[1])
        v["worldYawDeg"] = round(math.degrees(math.atan2(dgx, -dgz)), 3)
        pos += vlen + 0.8


# --------------------------------------------------------------------------
# Main
# --------------------------------------------------------------------------
def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--route", default=ROUTE)
    ap.add_argument("--out", default=OUT)
    ap.add_argument("--dump", default=DUMP)
    ap.add_argument("--no-scenery", action="store_true")
    args = ap.parse_args()
    t0 = time.time()
    os.makedirs(args.out, exist_ok=True)
    os.makedirs(os.path.join(args.out, "textures"), exist_ok=True)

    corpus = Corpus()
    corpus.load_inventory(INVENTORY)

    # ---- track ----------------------------------------------------------
    log("track: parsing", os.path.join(args.route, "mapfile.trk"))
    P, edges, junctions, tstats = build_track_graph(args.route)
    write_track(os.path.join(args.out, TRACK_BIN), P, edges, junctions)
    log("  %s: %s" % (TRACK_BIN, tstats))

    # ---- consist --------------------------------------------------------
    mt = MeshTable()
    ex = AssetExtractor(corpus, mt, args.out)
    vehicles = []
    for user, cid in VEHICLES:
        v = extract_vehicle(ex, corpus, user, cid)
        if v:
            # length from body bounds
            body_meshes = [mt.meshes[part["meshId"]] for part in v["parts"]
                           if not part["isBogey"]]
            # mesh verts are still in Trainz coords here; +Y is the length axis
            ys = [vert[1] for m in body_meshes for vert in m["verts"]]
            v["length"] = (max(ys) - min(ys)) if ys else 20.0
            vehicles.append(v)
            log("  vehicle %s (%d parts)" % (v["name"], len(v["parts"])))
    if vehicles:
        place_consist(vehicles, P, edges)
        write_consist(os.path.join(args.out, CONSIST_BIN), vehicles, mt)
        log("  %s: %d vehicles, %d triangles" %
            (CONSIST_BIN, len(vehicles), mt.tri_count()))
    else:
        log("  !! no vehicles extracted")

    # ---- scenery --------------------------------------------------------
    scenery_placements = []
    used_assets = []
    skipped_assets = []
    prio = []
    if args.no_scenery:
        log("scenery: skipped (--no-scenery)")
    else:
        placements_raw, skipped = parse_obs(os.path.join(args.route, "mapfile.obs"))
        log("obs: %d placements (skipped tags: %s)" %
            (len(placements_raw), skipped))
        unique = {}
        for p in placements_raw:
            key = (p["user"], p["content"])
            unique.setdefault(key, []).append(p)
        # priority: min distance of any placement to a track vertex
        track_xy = P[:, :2]
        for key in unique:
            ps = unique[key]
            best = 1e18
            for p in ps[:: max(1, len(ps) // 20)]:
                d2 = ((track_xy[:, 0] - p["pos"][0]) ** 2 +
                      (track_xy[:, 1] - p["pos"][1]) ** 2).min()
                best = min(best, float(d2))
            prio.append((best, key))
        prio.sort()

        for dist2, key in prio:
            if mt.tri_count() >= TRI_BUDGET or len(mt.meshes) >= MESH_BUDGET \
                    or mt.texture_bytes >= TEXTURE_BUDGET:
                skipped_assets.append((key, "budget"))
                continue
            user, cid = key
            found = corpus.find_dir(cid, user)
            if not found:
                skipped_assets.append((key, "not found"))
                continue
            directory, archive = found
            try:
                cfg_name = directory + "/config.chump"
                cfg = parse_chump(corpus.read(archive, cfg_name))
                name = cfg.get("username") or cfg.get("name") or \
                    directory.rsplit("/", 1)[-1]
            except (KeyError, ChumpError, JaError):
                name = directory.rsplit("/", 1)[-1]
            ids = ex.extract_asset(directory, archive, name)
            if not ids:
                skipped_assets.append((key, "no meshes"))
                continue
            used_assets.append((key, name, len(ids)))
            for p in unique[key]:
                for mid in ids:
                    scenery_placements.append({
                        "meshId": mid,
                        "pos": p["pos"],
                        "yawDeg": math.degrees(p["rot"]),
                        "scale": 1.0,
                        "nameIdx": mt.meshes[mid]["nameIdx"],
                    })
    write_scenery(os.path.join(args.out, SCENERY_BIN), mt, scenery_placements)
    log("scenery: %d assets, %d placements, %d meshes, %d tris, %.1f MB png"
        % (len(used_assets), len(scenery_placements), len(mt.meshes),
           mt.tri_count(), mt.texture_bytes / 1048576.0))
    log("  skipped assets: %d (%s)" %
        (len(skipped_assets), skipped_assets[:6]))
    if mt.skipped:
        log("  extraction notes: %d (first: %s)" % (len(mt.skipped), mt.skipped[:3]))

    # ---- manifest -------------------------------------------------------
    old_manifest = {}
    old_path = os.path.join(args.out, "manifest.json")
    if os.path.exists(old_path):
        try:
            old_manifest = json.load(open(old_path, encoding="utf-8"))
        except json.JSONDecodeError:
            old_manifest = {}
    terrain = old_manifest.get("terrain", {})
    count_stats = {
        "trackVertices": tstats["vertices"],
        "trackEdges": tstats["edges"],
        "trackJunctions": tstats["junctions"],
        "sceneryMeshes": len(mt.meshes),
        "sceneryPlacements": len(scenery_placements),
        "sceneryTriangles": mt.tri_count(),
        "materials": len(mt.materials),
        "textures": len(mt.texture_files),
        "textureBytes": mt.texture_bytes,
        "consistVehicles": len(vehicles),
        "consistParts": sum(len(v["parts"]) for v in vehicles),
        "textureCodecs": dict(mt.texture_codecs),
    }
    manifest = {
        "generator": "build_v1_assets.py (ja-lab v1 pipeline)",
        "coords": "OpenGL y-up: (x,y,z)_trainz -> (x,z,-y); metres",
        "terrain": terrain,
        "track": {"file": TRACK_BIN, "version": 2, **tstats},
        "scenery": {"file": SCENERY_BIN, "version": 1},
        "consist": {"file": CONSIST_BIN, "version": 1,
                    "name": CONSIST_NAME, "kuid": CONSIST_KUID,
                    "note": "session consist list empty; representative UK set"},
        "materials": mt.materials,
        "counts": count_stats,
        "notes": ("v1 pipeline: full CFIL decode; .pm/.im bodies with ATCH "
                  "bogey offsets; textures RGBA8 + ETC1 (fmt 1/28; DXT1/3/5 "
                  "capable). fmt 28 is ETC1, NOT DXT1 (see report 09); "
                  "scenery %d/%d assets" %
                  (len(used_assets), len(prio))),
    }
    with open(old_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=1)
    log("manifest.json: %s" % json.dumps(count_stats))
    log("done in %.1fs" % (time.time() - t0))
    corpus.close()
    return 0


if __name__ == "__main__":
    sys.exit(main())
