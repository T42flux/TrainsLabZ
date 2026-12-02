"""build58_australia.py - reusable route base exporter (report 58).

Exports one route from extracted source files into the shared v2 asset tree:

  * terrain.bin      from the route mapfile.gnd (v13/v14, validated per section)
  * track/roads/fences/wires/trees bins + styles   copied from a struct22 export
  * catalog meshes/materials/textures   APPENDED (existing ids never move)
  * catalog/spline_assets.json          appended for every style in use
  * scenery.bin (TLSP v2)               from mapfile.obs placements/specials
  * consists.bin (TLCP v2)              from named consist configs (session order)
  * bridges.bin/portals.bin             empty TLBR/TLPT for structures material ids
  * maps/<id>/manifest.json             per-map identity + stats

Everything is driven by arguments; no British path or count is baked in.
Existing catalog bytes are hash-compared; the tool refuses a non-append export.
Null markers and camera records are inventoried separately. Turntables render
their source static pose; motion/locking remain unsupported. DNIm portals are
decoded by export62_records.py after the base export.

Usage (report 58):
  python build58_australia.py --route ja-lab/data/outback-australia/src/route \
      --map-id outback-australia --map-name "Outback Australia" \
      --route-kuid 447264:100005 --session-kuid 447264:100021 \
      --spline-export ja-lab/out/record58/probe-bins
"""
import argparse
import hashlib
import json
import math
import os
import struct
import sys
import time
from collections import defaultdict

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from build_v1_assets import (Corpus, AssetExtractor, extract_vehicle,  # noqa: E402
                             basename_lower, to_gl, SKIP_NAME_HINTS,
                             ARCHIVES)
from kuid_resolver import Resolver  # noqa: E402
from ja_format import JaArchive, JaError  # noqa: E402
from chump_read import parse_chump, ChumpError  # noqa: E402
from mesh_read import parse_jirf, flatten_mesh, MeshParseError  # noqa: E402
from texture_decode import decode_texture, png_bytes, TextureError  # noqa: E402
from gnd_read import parse_gnd  # noqa: E402
from native_attachments import (records, special_scenery, track_coordinate,  # noqa: E402
                                SPECIAL_SCENERY_TAGS, TRACKSIDE_TAGS)
from export_scene import build_terrain, validate_seams  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(HERE))
DUMP = r"C:\Users\tracy\Downloads\Trainz mobile\files\TrainzResources"


class ResolvedCorpus(Corpus):
    """Export reads and dependency audits use the same concrete asset."""
    def __init__(self, resources=DUMP):
        super().__init__()
        self.resources = resources
        self.resolver = Resolver(resources=resources, verbose=False)

    def _ja(self, rel):
        if rel not in self.archives:
            self.archives[rel] = JaArchive(os.path.join(self.resources, rel))
        return self.archives[rel]

    def find_dir(self, content_id, user_id=-1, revision=0):
        e = self.resolver.resolve((user_id, content_id, revision),
                                 referrer="route export asset")
        if e is not None:
            self.dir_archive[e.dir] = e.archive
        return (e.dir, e.archive) if e is not None else None


def find_asset(corpus, cid, user, revision=0):
    return corpus.find_dir(cid, user, revision)


def log(*p):
    print(" ".join(str(x) for x in p), flush=True)


def md5(b):
    return hashlib.md5(b).hexdigest()


# --------------------------------------------------------------------------
# append-only catalog (existing ids never move)
# --------------------------------------------------------------------------
class CatalogAppender(object):
    """Catalog-like table that keeps every existing id and appends new ones."""

    def __init__(self, catalog_dir):
        self.dir = catalog_dir
        self.texdir = os.path.join(catalog_dir, "textures")
        man = json.load(open(os.path.join(catalog_dir, "manifest.json"),
                             encoding="utf-8"))
        self.materials = list(man["materials"])
        self.material_key = {}
        for m in self.materials:
            key = (m["name"], m["texture"], tuple(m["baseColor"]),
                   bool(m.get("doubleSided")))
            self.material_key[key] = m["id"]
        self.next_material = len(self.materials)
        self.texture_files = {}
        self.texture_reuse = {}
        self.texture_bytes = 0
        self.texture_next = 1
        self.texture_codecs = defaultdict(int)
        self.skipped = []
        self.added_textures = []
        self.added_materials = []
        for fn in sorted(os.listdir(self.texdir)):
            if not fn.lower().endswith(".png"):
                continue
            if fn.startswith('tex_') and fn[4:-4].isdigit():
                self.texture_next = max(self.texture_next,int(fn[4:-4])+1)
            p = os.path.join(self.texdir, fn)
            self.texture_bytes += os.path.getsize(p)
            from PIL import Image
            with Image.open(p) as im:
                rgba = im.convert("RGBA").tobytes()
            self.texture_reuse[md5(rgba)] = "textures/" + fn
        # ---- existing meshes / strings
        blob = open(os.path.join(catalog_dir, "meshes.bin"), "rb").read()
        self._old_blob = blob
        self.meshes = []
        self.mesh_hash = {}
        self.strings = []
        self.string_index = {}
        self._parse_meshes(blob)

    def _parse_meshes(self, blob):
        assert blob[:4] == b"TLCM"
        p = 4
        ver, cnt = struct.unpack_from("<II", blob, p)
        p += 8
        raw = []
        for _ in range(cnt):
            start = p
            nv, ni, mat = struct.unpack_from("<III", blob, p)
            p += 12
            vbytes = blob[p:p + nv * 32]
            p += nv * 32
            ibytes = blob[p:p + ni * 4]
            p += ni * 4
            name_idx = struct.unpack_from("<I", blob, p)[0]
            p += 4
            raw.append((start, p, nv, ni, mat, name_idx, vbytes, ibytes))
        sc = struct.unpack_from("<I", blob, p)[0]
        p += 4
        strings = []
        for _ in range(sc):
            ln = struct.unpack_from("<I", blob, p)[0]
            p += 4
            strings.append(blob[p:p + ln].decode("utf-8", "replace"))
            p += ln
        assert p == len(blob), (p, len(blob))
        self.strings = strings
        self.string_index = {s: i for i, s in enumerate(strings)}
        self._old_strings = list(strings)
        self._old_record_bytes = []
        for (start, end, nv, ni, mat, name_idx, vbytes, ibytes) in raw:
            self._old_record_bytes.append(blob[start:end])
            verts = np.frombuffer(vbytes, dtype="<f4").reshape(-1, 8)
            idx = np.frombuffer(ibytes, dtype="<u4").copy()
            self.meshes.append({"name": strings[name_idx], "verts": verts,
                                "idx": idx, "materialId": mat,
                                "nameIdx": name_idx})
            self.mesh_hash[self._hash_mesh(vbytes, idx, mat)] = len(self.meshes) - 1

    def _hash_mesh(self, verts_bytes, idx, material_id):
        h = hashlib.md5()
        h.update(verts_bytes)
        h.update(np.asarray(idx, dtype="<u4").tobytes())
        h.update(struct.pack("<I", material_id))
        return h.hexdigest()

    def string(self, s):
        idx = self.string_index.get(s)
        if idx is None:
            idx = len(self.strings)
            self.string_index[s] = idx
            self.strings.append(s)
        return idx

    def material(self, mat, texture_rel):
        color = [round(c, 4) for c in mat["color"]]
        if len(color) == 3:
            color = color + [1.0]
        key = (mat["name"], texture_rel, tuple(color),
               bool(mat.get("doubleSided", False)))
        mid = self.material_key.get(key)
        if mid is None:
            mid = len(self.materials)
            self.material_key[key] = mid
            m = {"id": mid, "name": mat["name"], "texture": texture_rel,
                 "baseColor": color, "doubleSided": bool(mat.get("doubleSided"))}
            self.materials.append(m)
            self.added_materials.append(mid)
        return mid

    def add_mesh_gl(self, name, inter_f32, idx, material_id):
        verts = np.asarray(inter_f32, dtype="<f4").reshape(-1, 8)
        idx = np.asarray(idx, dtype="<u4")
        key = self._hash_mesh(verts.tobytes(), idx, material_id)
        mid = self.mesh_hash.get(key)
        if mid is not None:
            return mid
        mid = len(self.meshes)
        self.mesh_hash[key] = mid
        self.meshes.append({"name": name, "verts": verts, "idx": idx,
                            "materialId": material_id,
                            "nameIdx": self.string(name)})
        return mid

    def add_mesh(self, name, verts, indices, material_id):
        out = np.empty((len(verts), 8), dtype="<f4")
        for i, v in enumerate(verts):
            gx, gy, gz = to_gl((v[0], v[1], v[2]))
            nx, ny, nz = to_gl((v[3], v[4], v[5]))
            out[i] = (gx, gy, gz, nx, ny, nz, v[6], v[7])
        return self.add_mesh_gl(name, out, indices, material_id)

    def texture_png(self, entry, archive=None):
        """V2Extractor-compatible: decode+append a source texture entry."""
        cache_key = (archive,entry)
        if cache_key in self.texture_files:
            return self.texture_files[cache_key]
        blob = None
        for rel in ([archive] if archive is not None else ARCHIVES):
            try:
                blob = CURRENT_CORPUS.read(rel, entry)
                break
            except KeyError:
                continue
        if blob is None:
            raise TextureError("texture entry not found: %s" % entry)
        try:
            rgba, codec, w, h = decode_texture(blob)
        except TextureError:
            return None
        hsh = md5(rgba.tobytes())
        rel = self.texture_reuse.get(hsh)
        if rel is None:
            name = "tex_%04d.png" % self.texture_next
            data = png_bytes(rgba)
            with open(os.path.join(self.texdir, name), "wb") as f:
                f.write(data)
            rel = "textures/" + name
            self.texture_next += 1
            self.texture_bytes += len(data)
            self.texture_codecs[codec] += 1
            self.texture_reuse[hsh] = rel
            self.added_textures.append(name)
        self.texture_files[cache_key] = rel
        return rel

    def save(self):
        """Rewrite meshes.bin/manifest.json; verify the old prefix is untouched."""
        out = bytearray()
        out += b"TLCM"
        out += struct.pack("<II", 1, len(self.meshes))
        for m in self.meshes:
            out += struct.pack("<III", len(m["verts"]), len(m["idx"]),
                               m["materialId"])
            out += m["verts"].astype("<f4").tobytes()
            out += m["idx"].astype("<u4").tobytes()
            out += struct.pack("<I", m["nameIdx"])
        out += struct.pack("<I", len(self.strings))
        for s in self.strings:
            b = s.encode("utf-8", "replace")
            out += struct.pack("<I", len(b))
            out += b
        old = self._old_blob
        ver, cnt = struct.unpack_from("<II", old, 4)
        assert cnt <= len(self.meshes)
        # verify the old mesh records are byte-identical in the new file
        p = 4 + 8
        old_ok = True
        for rec in self._old_record_bytes:
            if bytes(out[p:p + len(rec)]) != rec:
                old_ok = False
                break
            p += len(rec)
        append_only = (old_ok and
                       self.strings[:len(self._old_strings)] ==
                       self._old_strings)
        if not append_only:
            raise ValueError('Catalog mesh/string prefix changed; refusing to write')
        with open(os.path.join(self.dir, "meshes.bin"), "wb") as f:
            f.write(bytes(out))
        man = {"meshes": "meshes.bin", "texturesDir": "textures",
               "materials": self.materials}
        with open(os.path.join(self.dir, "manifest.json"), "w",
                  encoding="utf-8") as f:
            json.dump(man, f, indent=1)
        return {"oldMeshes": cnt, "newMeshes": len(self.meshes),
                "appendOnly": append_only,
                "oldMaterials": len(self.materials) - len(self.added_materials),
                "newMaterials": len(self.materials),
                "newTextures": len(self.added_textures),
                "oldBytes": len(old), "newBytes": len(out)}


CURRENT_CORPUS = None


# --------------------------------------------------------------------------
# extraction helpers
# --------------------------------------------------------------------------
def list_asset_files(corpus, archive, directory):
    return corpus.files_under(archive, directory)


def pick_texture_entry(files, tex_path):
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


def extract_meshes(appender, corpus, archive, directory, name_prefix,
                    mesh_basenames=None):
    """[(mesh_id, name, gl_z_length)] for one asset dir; catalog appends."""
    files = list_asset_files(corpus, archive, directory)
    mesh_files = [f for f in files
                  if f.lower().endswith((".im", ".pm"))
                  and f.lower().startswith(directory.lower() + "/")]
    mesh_files = [f for f in mesh_files
                  if not any(h in f.lower() for h in SKIP_NAME_HINTS)]
    if mesh_basenames is not None:
        mesh_files = [f for f in mesh_files
                      if basename_lower(f) in mesh_basenames]
    mesh_files.sort(key=lambda f: -stored_size(corpus, f))
    out = []
    for mf in mesh_files:
        try:
            data = corpus.read(archive, mf)
            parsed = parse_jirf(data)
        except (KeyError, JaError, MeshParseError) as e:
            appender.skipped.append("%s: %s" % (mf, e))
            continue
        for mesh in flatten_mesh(parsed, name_prefix):
            tex_rel = None
            for tex in mesh["material"]["textures"]:
                entry = pick_texture_entry(files, tex)
                if entry is None:
                    continue
                try:
                    tex_rel = appender.texture_png(entry,archive)
                except (TextureError, JaError, KeyError) as e:
                    appender.skipped.append("tex %s: %s" % (entry, e))
                    continue
                if tex_rel:
                    break
            if tex_rel is None:
                if not mesh['material']['textures']:
                    # A genuinely untextured material retains its source
                    # diffuse colour. Missing declared textures still fail.
                    name = 'untextured-white.png'
                    target = os.path.join(appender.texdir, name)
                    if not os.path.exists(target):
                        with open(target,'wb') as f:
                            f.write(png_bytes(np.full((1,1,4),255,dtype=np.uint8)))
                    tex_rel = 'textures/' + name
            if tex_rel is None:
                appender.skipped.append(
                    "no-texture material %r in %s" %
                    (mesh["material"].get("name"), directory))
                continue
            mid = appender.material(mesh["material"], tex_rel)
            m_id = appender.add_mesh(mesh["name"], mesh["verts"],
                                     mesh["indices"], mid)
            verts = appender.meshes[m_id]["verts"]
            zlen = float(verts[:, 2].max() - verts[:, 2].min()) \
                if len(verts) else 0.0
            out.append((m_id, mesh["name"], zlen))
            if not hasattr(appender,'mesh_sources'): appender.mesh_sources={}
            appender.mesh_sources[m_id]=mf[len(directory)+1:].replace('\\','/')
            if not hasattr(appender,'mesh_parents'): appender.mesh_parents={}
            appender.mesh_parents[(m_id,appender.mesh_sources[m_id])]=mesh.get('parent')
    return out


def authored_spline_asset(appender, corpus, archive, directory, cfg, clazz):
    """Explicit file roles from legacy track configs, with concrete mesh ids."""
    name = cfg.get('username') or cfg.get('name') or directory
    files = [f for f in corpus.files_under(archive,directory)
             if f.lower().endswith(('.im','.pm')) and 'shadow' not in f.lower()]
    roles = {}; entries = {}
    references = {'body':cfg.get('asset-filename')}
    references.update({k:cfg.get(k) for k in ('initiator','divider','terminator')})
    for role,ref in references.items():
        if not isinstance(ref,str) or not ref: continue
        ref = ref.replace('\\','/').lower().strip('/')
        ref_stem = ref.rsplit('.',1)[0] if ref.endswith(('.im','.pm')) else ref
        candidates = [f for f in files if f[len(directory)+1:].lower().rsplit('.',1)[0]==ref_stem
                      or f[len(directory)+1:].lower().startswith(ref_stem+'/')]
        if not candidates: raise ValueError(f'Missing {role} mesh {ref}: {directory}')
        ids=[]
        for f in candidates:
            info = extract_meshes(appender,corpus,archive,directory,
                                  str(name)+'/'+f.rsplit('/',1)[-1],
                                  {basename_lower(f)})
            if not info: raise ValueError(f'Unrenderable {role} mesh {f}')
            for mid,_n,length in info:
                ids.append(mid); entries[mid]={'file':f,'meshId':mid,'lengthM':length}
        roles[role]=sorted(set(ids))
    if not roles: raise ValueError(f'Unsupported spline roles: {directory}')
    def scalar(k,default=0):
        v=cfg.get(k,default); return v[0] if isinstance(v,list) and v else v
    return {'class':clazz,'spline':True,
        'segmentLengthM':float(scalar('length')), 'upright':int(scalar('upright')),
        'meshes':list(entries.values()),'roles':roles,
        'configSummary':{k:cfg.get(k) for k in ('username','kind','type','length','istrack','initiator','divider','terminator','upright')}}


def stored_size(corpus, name):
    archive = None
    for rel, arch in corpus.dir_archive.items():
        if name.startswith(rel + "/") or name.startswith(rel + "\\"):
            archive = arch
            break
    if archive is None:
        return 0
    ja = corpus._ja(archive)
    for r in ja.records:
        if r["name"] == name:
            return r["stored"]
    return 0


def read_hlst_kuids(path):
    d = open(path, "rb").read()
    assert d[:4] == b"HLST"
    count = struct.unpack_from("<I", d, 4)[0]
    p = 8
    out = []
    for _ in range(count):
        start, vc, content, user = struct.unpack_from("<IIIi", d, p)
        p += 16
        out.append((start, vc, "%d:%d" % (user, content)))
    return out


# --------------------------------------------------------------------------
# writers
# --------------------------------------------------------------------------
def write_scenery(path, appender, placements):
    with open(path, "wb") as f:
        f.write(b"TLSP")
        f.write(struct.pack("<II", 2, len(placements)))
        for mid, pos, yaw, scale, nidx in placements:
            f.write(struct.pack("<I5fI", mid, pos[0], pos[1], pos[2], yaw,
                                scale, nidx))
        f.write(struct.pack("<I", len(appender.strings)))
        for s in appender.strings:
            b = s.encode("utf-8", "replace")
            f.write(struct.pack("<I", len(b)))
            f.write(b)


def write_consists(path, appender, consists):
    veh_total = sum(len(c["vehicles"]) for c in consists)
    part_total = sum(len(v["parts"]) for c in consists for v in c["vehicles"])
    with open(path, "wb") as f:
        f.write(b"TLCP")
        f.write(struct.pack("<II", 2, len(consists)))
        v_start = 0
        for c in consists:
            f.write(struct.pack("<I", appender.string(c["name"])))
            f.write(struct.pack("<3f", *c["worldPos"]))
            f.write(struct.pack("<f", c["worldYawDeg"]))
            f.write(struct.pack("<II", v_start, len(c["vehicles"])))
            v_start += len(c["vehicles"])
        f.write(struct.pack("<I", veh_total))
        p_start = 0
        for c in consists:
            for v in c["vehicles"]:
                f.write(struct.pack("<I", appender.string(v["name"])))
                f.write(struct.pack("<3f", *v["worldPos"]))
                f.write(struct.pack("<f", v["worldYawDeg"]))
                f.write(struct.pack("<II", p_start, len(v["parts"])))
                p_start += len(v["parts"])
        f.write(struct.pack("<I", part_total))
        for c in consists:
            for v in c["vehicles"]:
                for p in v["parts"]:
                    f.write(struct.pack("<II", p["meshId"],
                                        appender.string(p["name"])))
                    f.write(struct.pack("<B3x", 1 if p["isBogey"] else 0))
                    f.write(struct.pack("<3f", *p["offset"]))
                    f.write(struct.pack("<f", p["yawDeg"]))


def parse_track_bin(path):
    d = open(path, "rb").read()
    assert d[:4] == b"TLTR"
    ver, n = struct.unpack_from("<II", d, 4)
    p = 12
    V = np.frombuffer(d, dtype="<f4", count=n * 3, offset=p).reshape(-1, 3).copy()
    p += n * 12
    ecount = struct.unpack_from("<I", d, p)[0]
    p += 4
    edges = [tuple(struct.unpack_from("<2I", d, p + 8 * i))
             for i in range(ecount)]
    return ver, V, edges


def track_components(V, edges):
    adj = defaultdict(set)
    for a, b in edges:
        adj[a].add(b)
        adj[b].add(a)
    seen = set()
    comps = []
    for start in range(len(V)):
        if start in seen:
            continue
        stack = [start]
        seen.add(start)
        comp = []
        while stack:
            v = stack.pop()
            comp.append(v)
            for w in adj[v]:
                if w not in seen:
                    seen.add(w)
                    stack.append(w)
        comps.append(comp)
    ordered = []
    for comp in comps:
        cset = set(comp)
        ends = [v for v in comp if len(adj[v] & cset) == 1]
        start = ends[0] if ends else comp[0]
        path = [start]
        visited = {start}
        cur = start
        while True:
            nxts = [w for w in adj[cur] if w in cset and w not in visited]
            if not nxts:
                break
            nxt = nxts[0]
            path.append(nxt)
            visited.add(nxt)
            cur = nxt
            if len(path) > len(comp) + 2:
                break
        ordered.append(path)
    return ordered


def point_and_dir(V, run, s_target):
    cum = 0.0
    for k in range(len(run) - 1):
        a, b = V[run[k]], V[run[k + 1]]
        seg = float(np.linalg.norm(b - a))
        if s_target <= cum + seg or k == len(run) - 2:
            t = min(1.0, max(0.0, (s_target - cum) / max(seg, 1e-6)))
            p = a + (b - a) * t
            d = (b - a) / max(seg, 1e-6)
            return p, d
        cum += seg
    return V[run[-1]], np.array([0.0, 0.0, 1.0])


def gl_yaw(d):
    return math.degrees(math.atan2(float(d[0]), -float(d[2])))


# --------------------------------------------------------------------------
# scenery export from mapfile.obs
# --------------------------------------------------------------------------
def export_scenery(route, appender, corpus, track_pts_stub=None):
    obs = open(os.path.join(route, "mapfile.obs"), "rb").read()
    placements = []
    unsupported = defaultdict(int)
    reasons = {}
    ledger = []

    def mark(tag, kuid, reason):
        unsupported[(tag, kuid, reason)] += 1
        reasons[kuid] = reason

    def name_and_meshes(user, cid):
        found = find_asset(corpus, cid, user)
        if not found:
            return None
        directory, archive = found
        try:
            cfg = parse_chump(corpus.read(archive, directory + "/config.chump"))
        except (KeyError, ChumpError, JaError):
            cfg = {}
        name = cfg.get("username") or cfg.get("name") or \
            directory.rsplit("/", 1)[-1]
        if isinstance(name, list):
            name = str(name[0]) if name else directory.rsplit("/", 1)[-1]
        return name, directory, archive, cfg

    mesh_cache = {}

    def meshes_for(user, cid, tag):
        key = (user, cid)
        if key in mesh_cache:
            return mesh_cache[key]
        got = name_and_meshes(user, cid)
        if got is None:
            mark(tag, "%d:%d" % (user, cid), "asset not found in corpus")
            mesh_cache[key] = None
            return None
        name, directory, archive, cfg = got
        # Extraction retains on-demand entries; auto-create controls placement.
        ids = extract_meshes(appender, corpus, archive, directory, name,
                             None)
        if not hasattr(appender,'scenery_assembly'): appender.scenery_assembly={}
        appender.scenery_assembly[f'{user}:{cid}']={
            'name':name,'directory':directory,'archive':archive,
            'meshTable':cfg.get('mesh-table'),
            'meshes':[{'meshId':mid,'file':appender.mesh_sources[mid],
                       'parent':appender.mesh_parents.get((mid,appender.mesh_sources[mid]))}
                      for mid,_n,_l in ids]}
        if isinstance(cfg.get('mesh-table'),dict):
            from spline_semantics import scalar
            automatic={basename_lower(e['mesh']) for e in cfg['mesh-table'].values()
                       if isinstance(e,dict) and e.get('mesh') and
                       (scalar(e.get('auto-create')) or
                        (scalar(cfg.get('collate-meshes')) and e is cfg['mesh-table'].get('collate')))}
            ids=[item for item in ids if basename_lower(appender.mesh_sources[item[0]]) in automatic]
        if not ids:
            mark(tag, "%d:%d" % (user, cid), "no extractable meshes")
            mesh_cache[key] = None
            return None
        mesh_cache[key] = (name, ids)
        return mesh_cache[key]

    def place(tag, user, cid, gl_pos, yaw_deg, scale=1.0):
        got = meshes_for(user, cid, tag)
        if got is None:
            return 0
        name, ids = got
        nidx = appender.string(name)
        for mid, _n, _l in ids:
            placements.append((mid, tuple(gl_pos), yaw_deg, scale, nidx))
        return len(ids)

    counts = defaultdict(int)
    for p, tag, end in records(obs):
        cid, user = struct.unpack_from("<Ii", obs, p + 4)
        entry={'recordOffset':p,'recordId':struct.unpack_from('<I',obs,p-4)[0],
               'tag':tag.decode('latin1'),'kuid':f'{user}:{cid}','placementIndices':[]}
        ledger.append(entry)
        start=len(placements)
        if cid == 0xFFFFFFFF:
            mark(tag.decode("latin1"), "null", "NULL placement marker (content 0xFFFFFFFF)")
            continue
        if tag in (b"bOmc", b"DNIm"):
            mark(tag.decode("latin1"), "%d:%d" % (user, cid),
                 "metadata record without world scenery placement")
            continue
        if tag == b"bOtt":
            from source_semantics62 import _base
            row,_q=_base(obs[p+16:end])
            counts['bOtt']+=1
            place('bOtt',user,cid,row['position'],row['yawDeg'])
            entry['placementIndices']=list(range(start,len(placements)))
            entry['runtimeSupported']=False
            mark('bOtt',f'{user}:{cid}','static source pose only; deck motion and locking unproved')
            continue
        if tag in SPECIAL_SCENERY_TAGS:
            row = special_scenery(obs, p, tag, end)
            counts[tag.decode()] += 1
            yaw = math.degrees(row["rotation"])
            place(tag.decode(), user, cid, row["position"], yaw)
        elif tag == b"JBOm":
            # The existing versioned MOScenery reader retains the optional
            # authored Chump and variable-length name before the same anchor.
            from source_semantics62 import _base
            row, consumed = _base(obs[p+16:end])
            if consumed != end-(p+16):
                raise ValueError("Unconsumed JBOm source state at %d" % p)
            counts["JBOm"] += 1
            place("JBOm", user, cid, row['position'], row['yawDeg'])
        elif tag == b"sbom":
            h, v = struct.unpack_from("<hh", obs, p + 17)
            x, y, z = struct.unpack_from("<fff", obs, p + 21)
            rot = struct.unpack_from("<f", obs, p + 33)[0]
            counts["sbom"] += 1
            place("sbom", user, cid, (h * 720.0 + x, z, -(v * 720.0 + y)),
                  math.degrees(rot))
        else:
            mark(tag.decode("latin1"), "%d:%d" % (user, cid),
                 "unknown OBS tag")
        entry['placementIndices']=list(range(start,len(placements)))
    for entry in ledger:
        if not entry['placementIndices']:
            entry['reason']=next((k[2] for k in unsupported if k[0]==entry['tag'] and
                                 k[1] in (entry['kuid'],'null')), 'no rendered pieces')
    appender._assembly_placement_meshes=[p[0] for p in placements]
    return placements, counts, unsupported, ledger


# --------------------------------------------------------------------------
# consists
# --------------------------------------------------------------------------
def consist_members(corpus, user, cid):
    found = find_asset(corpus, cid, user)
    if not found:
        return None
    directory, archive = found
    try:
        cfg = parse_chump(corpus.read(archive, directory + "/config.chump"))
    except (KeyError, ChumpError, JaError):
        return None
    cl = cfg.get("consist-list")
    if not isinstance(cl, dict):
        return None
    out = []
    keys = sorted(cl.keys(),
                  key=lambda s: int("".join(ch for ch in s if ch.isdigit()) or 0))
    for k in keys:
        e = cl[k]
        ck = e.get("car-kuid", {})
        if isinstance(ck, dict):
            ck = ck.get("kuid")
        cu, cc = str(ck).split(":")
        cd = e.get("car-dir")
        if isinstance(cd, list):
            cd = cd[0] if cd else 1
        try:
            cd = int(cd)
        except (TypeError, ValueError):
            cd = 1
        out.append((int(cu), int(cc), cd))
    return out


class AppendExtractor(object):
    """AssetExtractor-shaped adapter over extract_meshes (catalog appends)."""

    def __init__(self, appender, corpus):
        self.a = appender
        self.c = corpus

    def extract_asset(self, directory, archive, name_prefix):
        return [mid for mid, _n, _l in
                extract_meshes(self.a, self.c, archive, directory, name_prefix)]


def build_consists(corpus, extractor, appender, V, edges, spec, base=20.0):
    """spec: [(name, kuid string)]. Ordered, reversed cars from the config.

    A consist is placed on a component that can hold its whole length; runs
    that are too short are never chosen and the train always fits inside the
    exported graph.
    """
    comps = track_components(V, edges)

    def comp_len(c):
        return sum(float(np.linalg.norm(V[c[k + 1]] - V[c[k]]))
                   for k in range(len(c) - 1))
    comps = [c for c in comps if len(c) >= 2]
    comps.sort(key=lambda c: -comp_len(c))
    consists = []
    placed = []  # (id(run), startS, totalM) - keep consists apart
    for ci, (name, kuid_s) in enumerate(spec):
        user, cid = [int(x) for x in kuid_s.split(":")]
        members = consist_members(corpus, user, cid)
        if not members:
            raise RuntimeError("consist %s not found" % kuid_s)
        templates = {}
        for u, c, _d in members:
            if (u, c) not in templates:
                v = extract_vehicle(extractor, corpus, u, c)
                if v is None:
                    raise RuntimeError("vehicle %d:%d not found" % (u, c))
                body = [appender.meshes[p["meshId"]] for p in v["parts"]
                        if not p["isBogey"]]
                zs = [q[2] for m in body for q in m["verts"]]
                v["length"] = (max(zs) - min(zs)) if zs else 20.0
                for p in v["parts"]:
                    if p["isBogey"]:
                        ox, oy, oz = p["offset"]
                        p["offset"] = (ox, oz, -oy)
                templates[(u, c)] = v
        vehicles = []
        for u, c, d in members:
            v = dict(templates[(u, c)])
            v["parts"] = [dict(p) for p in v["parts"]]
            v["reversed"] = (d == 0)
            vehicles.append(v)
        total = sum(v["length"] + 0.8 for v in vehicles)
        # The sim binder builds a spine of at least 80 m + the rake length
        # around the lead; require the whole consist plus that margin to lie
        # on one component so every vehicle projects monotonically.
        need = max(320.0, 80.0 + total + 80.0)
        fits = [c for c in comps if comp_len(c) >= need]
        if not fits:
            raise RuntimeError("consist %s (%.0f m) fits no exported run" %
                               (name, total))

        junctions = set()
        deg = defaultdict(int)
        for a, b in edges:
            deg[a] += 1
            deg[b] += 1
        junctions = {v for v, d in deg.items() if d >= 3}
        # welded duplicate positions form switches too; treat every vertex
        # sharing an exact position with another as a switch candidate.
        pos_key = defaultdict(list)
        for i in range(len(V)):
            key = (round(float(V[i][0]), 4), round(float(V[i][1]), 4),
                   round(float(V[i][2]), 4))
            pos_key[key].append(i)
        for ids in pos_key.values():
            if len(ids) > 1:
                junctions.update(ids)
        run_meta = {}

        def meta_for(run):
            key = id(run)
            m = run_meta.get(key)
            if m is not None:
                return m
            cum = [0.0]
            for k in range(len(run) - 1):
                cum.append(cum[-1] + float(np.linalg.norm(
                    V[run[k + 1]] - V[run[k]])))
            spans = []
            for k in range(len(run) - 1):
                if run[k] in junctions or run[k + 1] in junctions:
                    # include the switch vertex; keep a longer clean run-out
                    # ahead so the rake never starts against a switch set
                    # for the wrong branch.
                    spans.append((max(0.0, cum[k] - 20.0),
                                  min(cum[-1], cum[k + 1] + 250.0)))
            run_meta[key] = (cum, spans)
            return run_meta[key]

        def window_badness(run, s0):
            """Max heading change over the placement window (hairpins), plus a
            hard rejection when the rake would straddle a junction switch."""
            worst = 0.0
            prev = None
            s = max(0.0, s0)
            end = min(comp_len(run), s0 + total)
            while s <= end:
                _p, d = point_and_dir(V, run, s)
                y = gl_yaw(d)
                if prev is not None:
                    dy = abs(((y - prev + 540.0) % 360.0) - 180.0)
                    worst = max(worst, dy)
                prev = y
                s += 5.0
            _cum, spans = meta_for(run)
            for lo, hi in spans:
                if lo < s0 + total + 20.0 and hi > s0 - 20.0:
                    worst = max(worst, 999.0)
                    break
            return worst

        best = None
        # Longest run first, distributed offsets: the exported consist
        # coordinates are historical anchors (the sim projects them onto the
        # current curves); offsets keep the rakes apart on one line.
        order = fits
        want = base + ci * 700.0
        for run in order[:8]:
            spare = comp_len(run) - total
            if spare < 140.0:
                continue
            for step in range(0, max(1, int((spare - 120.0) // 50.0)) + 1):
                s0 = min(want + step * 50.0, spare - 120.0)
                if s0 + total + 120.0 > comp_len(run):
                    continue
                if any(id(run) == pid and not (
                        s0 + total + 60.0 < ps0 or
                        ps0 + ptotal + 60.0 < s0)
                       for pid, ps0, ptotal in placed):
                    continue
                bad = window_badness(run, s0)
                if best is None or bad < best[0] - 1.0:
                    best = (bad, run, max(0.0, s0))
                if best[0] <= 45.0:
                    break
            if best is not None and best[0] <= 45.0:
                break
        if best is None or best[0] > 90.0:
            # Keep the historical anchor rather than failing the whole export;
            # the sim binder projects it onto the current curves.
            fallback = fits[0]
            spare = max(0.0, comp_len(fallback) - total - 5.0)
            best = (999.0, fallback, min(base, spare))
            print("warning: consist %s (%.0f m): no clean window "
                  "(worst heading change %.0f deg) - fallback anchor at "
                  "s=%.0f m" % (name, total,
                                window_badness(fallback, best[2]),
                                best[2]))
        _bad, run, s = best
        placed.append((id(run), s, total))
        cons = {"name": name, "vehicles": vehicles}
        for v in vehicles:
            target = s + v["length"] / 2.0
            p, d = point_and_dir(V, run, target)
            yaw = gl_yaw(d)
            if v.get("reversed"):
                yaw += 180.0
            v["worldPos"] = (float(p[0]), float(p[1]), float(p[2]))
            v["worldYawDeg"] = round(yaw, 3)
            s += v["length"] + 0.8
        cons["worldPos"] = cons["vehicles"][0]["worldPos"]
        cons["worldYawDeg"] = cons["vehicles"][0]["worldYawDeg"]
        consists.append(cons)
    return consists


# --------------------------------------------------------------------------
# main
# --------------------------------------------------------------------------
def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--route", required=True)
    ap.add_argument("--resources", default=DUMP)
    ap.add_argument("--map-id", required=True)
    ap.add_argument("--map-name", required=True)
    ap.add_argument("--route-kuid", required=True)
    ap.add_argument("--session-kuid", default=None)
    ap.add_argument("--session-source", default=None,
                    help="Extracted authored profile.dat directory; templates are preview-only")
    ap.add_argument("--assets", default=os.path.join(ROOT, "trainzlab",
                                                     "assets"))
    ap.add_argument("--spline-export",
                    default=os.path.join(ROOT, "ja-lab", "out", "record58",
                                         "probe-bins"))
    ap.add_argument("--map-dir", default=None)
    ap.add_argument("--inventory",
                    default=os.path.join(ROOT, "ja-lab", "out",
                                         "asset_inventory.json"))
    ap.add_argument("--consist", action="append", default=[],
                    help="name=kuid; repeatable")
    ap.add_argument("--consist-base", type=float, default=20.0,
                    help="arclength offset of the first consist along its run")
    ap.add_argument("--out", default=os.path.join(ROOT, "ja-lab", "out",
                                                  "record58", "australia"))
    args = ap.parse_args()
    t0 = time.time()
    os.makedirs(args.out, exist_ok=True)
    map_dir = args.map_dir or os.path.join(args.assets, "maps", args.map_id)
    os.makedirs(map_dir, exist_ok=True)
    catalog_dir = os.path.join(args.assets, "catalog")

    global CURRENT_CORPUS
    corpus = CURRENT_CORPUS = ResolvedCorpus(args.resources)
    corpus.load_inventory(args.inventory)
    appender = CatalogAppender(catalog_dir)

    audit = {"schema": "route-base-export/1", "route": args.route_kuid,
             "session": args.session_kuid, "mapId": args.map_id,
             "mapName": args.map_name}

    # ---- terrain ---------------------------------------------------------
    version, sections, _ = parse_gnd(os.path.join(args.route, "mapfile.gnd"))
    checked, worst = validate_seams(sections)
    verts, indices, table, hmin, hmax = build_terrain(sections, version)
    with open(os.path.join(map_dir, "terrain.bin"), "wb") as f:
        f.write(struct.pack("<%df" % len(verts), *verts))
        f.write(struct.pack("<%dI" % len(indices), *indices))
    audit["terrain"] = {"gndVersion": version, "sections": len(sections),
                        "seamChecks": checked, "worstSeamM": round(worst, 6),
                        "vertices": len(verts) // 9, "indices": len(indices),
                        "heightMin": round(hmin, 3), "heightMax": round(hmax, 3)}
    log("terrain: gnd v%d, %d sections, worst seam %.6f m, %d verts" %
        (version, len(sections), worst, len(verts) // 9))

    # ---- geometry bins from the struct22 export -------------------------
    spline_export = args.spline_export
    copied = []
    for fn in ("track.bin", "track_styles.bin", "roads.bin", "roads_styles.bin",
               "fences.bin", "fences_styles.bin", "wires.bin",
               "wires_styles.bin", "trees.bin", "trees_styles.bin",
               "other.bin", "other_styles.bin", "bridges2.bin",
               "link_handles.json", "curve_geometry.json",
               "build22_audit.json", "source_style_classes.json"):
        src = os.path.join(spline_export, fn)
        if os.path.exists(src):
            import shutil
            shutil.copy2(src, os.path.join(map_dir, fn))
            copied.append(fn)
    log("geometry bins copied:", ", ".join(copied))
    audit["geometryBins"] = copied
    build22 = json.load(open(os.path.join(spline_export,
                                          "build22_audit.json")))
    style_classes = json.load(open(os.path.join(spline_export,
                                                "source_style_classes.json")))

    # ---- catalog append: spline assets -----------------------------------
    spline_assets_path = os.path.join(catalog_dir, "spline_assets.json")
    spline_assets = json.load(open(spline_assets_path, encoding="utf-8"))
    new_splines = {}
    for cls, fname in (("rail", "track_styles.bin"),
                       ("road", "roads_styles.bin"),
                       ("fence", "fences_styles.bin"),
                       ("wire", "wires_styles.bin"),
                       ("trees", "trees_styles.bin"),
                       ("other", "other_styles.bin")):
        src = os.path.join(map_dir, fname)
        if not os.path.exists(src):
            continue
        for start, vc, kuid in read_hlst_kuids(src):
            if kuid in spline_assets and (cls!='other' or spline_assets[kuid].get('roles')):
                # Upgrade username-only role metadata without replacing any
                # catalog payload/ID. Older exports already keep real paths.
                existing=spline_assets[kuid]
                if all(str(m.get('file','')).lower().endswith(('.im','.pm')) for m in existing['meshes']):
                    source_class=style_classes.get(kuid,{})
                    if source_class.get('kind')=='bridge' and not source_class.get('missingCarriedTrack'):
                        # A formerly unresolved carrier may now be identified
                        # by an obsolete-table successor. Keep mesh IDs/bytes,
                        # update the semantic class for the freshly built runs.
                        existing['class']='bridge'
                        existing['carriedClass']=source_class.get('class')
                    continue
            user, content = [int(x) for x in kuid.split(":")]
            found = find_asset(corpus, content, user)
            if not found:
                audit.setdefault("catalogMissing", []).append(kuid)
                continue
            directory, archive = found
            try:
                cfg = parse_chump(corpus.read(archive, directory +
                                              "/config.chump"))
            except (KeyError, ChumpError, JaError):
                cfg = {}
            name = cfg.get("username") or cfg.get("name") or kuid
            if isinstance(name, list):
                name = str(name[0]) if name else kuid
            klass = style_classes.get(kuid, {}).get("class", cls)
            if cfg.get("kind") == "bridge" and not style_classes.get(kuid, {}).get("missingCarriedTrack"):
                klass = "bridge"
            mesh_info = extract_meshes(appender, corpus, archive, directory,
                                       name)
            length = None
            if isinstance(cfg.get("length"), list) and cfg["length"]:
                length = float(cfg["length"][0])
            entry = {
                "class": klass,
                "spline": cfg.get("kind") == "track",
                "segmentLengthM": length,
                "meshes": [{"file": appender.mesh_sources[mid], "meshId": mid,
                            "lengthM": round(zl, 3)}
                           for mid, _n, zl in mesh_info],
                "textures": [],
                "configSummary": {k: cfg.get(k) for k in
                                  ("username", "kind", "type", "length",
                                   "istrack", "isroad", "bridgetrack", "initiator", "divider", "terminator", "asset-filename")},
            }
            if klass == 'other':
                entry = authored_spline_asset(appender,corpus,archive,directory,cfg,klass)
            spline_assets[kuid] = entry
            new_splines[kuid] = {"class": klass, "meshes": len(mesh_info)}
    # Keep new references private until the corresponding append-only mesh and
    # material catalogue has actually been published. An interrupted scenery
    # import must not leave mesh IDs which a retry mistakes for installed data.
    log("spline assets appended: %d (catalog now %d)" %
        (len(new_splines), len(spline_assets)))
    audit["splineAssetsAppended"] = new_splines

    # ---- structures materials (from this route's own assets) -------------
    struct_defs = {
        "bridgeMaterialStone": ("rail", "-1:100293"),
        "bridgeMaterialSteel": ("rail", "-1:100295"),
        "portalMaterial": ("rail", "-1:100399"),
        "roadMaterial": ("road", "-1:100409"),
    }
    structure_ids = {}
    for field, (cls, kuid) in struct_defs.items():
        user, content = [int(x) for x in kuid.split(":")]
        found = find_asset(corpus, content, user)
        if not found:
            continue
        directory, archive = found
        files = list_asset_files(corpus, archive, directory)
        texs = [f for f in files
                if f.lower().endswith((".texture", ".tga", ".bmp", ".jpg"))]
        rel = None
        for t in texs:
            try:
                rel = appender.texture_png(t,archive)
            except (TextureError, KeyError, JaError):
                continue
            if rel:
                break
        if rel is None:
            # procedural structure material: keep the shared catalog material
            # rather than registering a texture-less one.
            continue
        mid = appender.material(
            {"name": "structure.%s" % field, "color": [1.0, 1.0, 1.0, 1.0],
             "doubleSided": False}, rel)
        structure_ids[field] = mid
    structure_ids.setdefault("bridgeMaterialStone", 347)
    structure_ids.setdefault("bridgeMaterialSteel", 349)
    structure_ids.setdefault("portalMaterial", 348)
    structure_ids.setdefault("roadMaterial", 350)
    log("structures materials:", structure_ids)

    # ---- scenery ---------------------------------------------------------
    placements, obs_counts, unsupported, ledger = export_scenery(args.route, appender,
                                                         corpus)
    write_scenery(os.path.join(map_dir, "scenery.bin"), appender, placements)
    from scenery_assembly62 import write_assembly
    write_assembly(map_dir,appender,corpus,ledger)
    with open(os.path.join(map_dir,'source_scenery.json'),'w',encoding='utf-8') as f:
        json.dump({'schema':'source-scenery/1','records':ledger,
                   'extractionSkipped':appender.skipped},f,indent=1)
    log("scenery: %d placements; obs %s" % (len(placements), dict(obs_counts)))
    audit["scenery"] = {
        "placements": len(placements), "sourceRecords": dict(obs_counts),
        "unsupported": [{"tag": k[0], "kuid": k[1], "reason": k[2],
                         "count": v}
                        for k, v in sorted(unsupported.items())],
        "extractionSkipped": appender.skipped[:40],
    }

    # ---- consists --------------------------------------------------------
    _, V, edges = parse_track_bin(os.path.join(map_dir, "track.bin"))
    spec = []
    for item in args.consist:
        name, kuid_s = item.split("=", 1)
        spec.append((name, kuid_s))
    if args.session_source:
        from build60_session import build_session
        consists, session_report = build_session(args.session_source,map_dir,appender,corpus)
        with open(os.path.join(args.session_source, 'config.json'), encoding='utf-8') as f:
            session_config = json.load(f)
        with open(os.path.join(map_dir, 'session_catalog.json'), 'w', encoding='utf-8') as f:
            json.dump({'schema':'route-session-catalog/1', 'primaryKuid':args.session_kuid,
                       'primaryName':session_config.get('username', 'Free drive'),
                       'scenarioExecution':'unavailable', 'drivingMode':'local-sandbox'}, f, indent=2)
        write_consists(os.path.join(map_dir,'consists.bin'),appender,consists)
        with open(os.path.join(map_dir,'source_session.json'),'w',encoding='utf-8') as f:
            json.dump(session_report,f,indent=1)
        audit['session']=session_report
    elif spec:
        consist_extractor = AppendExtractor(appender, corpus)
        consists = build_consists(corpus, consist_extractor, appender, V, edges,
                                  spec, base=args.consist_base)
        write_consists(os.path.join(map_dir, "consists.bin"), appender,
                       consists)
        audit["consists"] = [
            {"name": c["name"], "vehicles": len(c["vehicles"]),
             "first": [round(x, 2) for x in c["worldPos"]]}
            for c in consists]
        log("consists: %d" % len(consists))
    else:
        write_consists(os.path.join(map_dir, "consists.bin"), appender, [])
        audit["consists"] = []

    # ---- empty legacy structures (TLBR/TLPT v1) --------------------------
    with open(os.path.join(map_dir, "bridges.bin"), "wb") as f:
        f.write(b"TLBR" + struct.pack("<II", 1, 0))
    with open(os.path.join(map_dir, "portals.bin"), "wb") as f:
        f.write(b"TLPT" + struct.pack("<II", 1, 0))

    # ---- catalog save (append-only verified) ------------------------------
    save_stats = appender.save()
    audit["catalog"] = save_stats
    if not save_stats["appendOnly"]:
        raise RuntimeError("catalog export is not append-only; old bytes differ")
    for source_asset in spline_assets.values():
        for source_mesh in source_asset.get("meshes", []):
            if not 0 <= source_mesh["meshId"] < len(appender.meshes):
                raise RuntimeError("spline reference is outside the published catalogue")
    pending_splines = spline_assets_path + ".pending"
    with open(pending_splines, "w", encoding="utf-8") as f:
        json.dump(spline_assets, f, indent=1)
    os.replace(pending_splines, spline_assets_path)
    log("catalog: %d -> %d meshes, %d -> %d materials, +%d textures, "
        "append-only=%s" %
        (save_stats["oldMeshes"], save_stats["newMeshes"],
         save_stats["newMaterials"] - len(appender.added_materials),
         save_stats["newMaterials"], save_stats["newTextures"],
         save_stats["appendOnly"]))

    # ---- manifest --------------------------------------------------------
    def class_block(cls, fname, styles_file):
        out = dict(build22["outputs"].get(cls, {}))
        out["file"] = fname
        out["stylesFile"] = styles_file
        kuids = []
        path = os.path.join(map_dir, styles_file)
        if os.path.exists(path):
            for _s, _v, k in read_hlst_kuids(path):
                if k not in kuids:
                    kuids.append(k)
        out["styleKuidClasses"] = kuids
        return out

    def has_vertices(fname):
        p = os.path.join(map_dir, fname)
        if not os.path.exists(p):
            return False
        with open(p, "rb") as f:
            head = f.read(12)
        if head[:4] != b"TLTR":
            return False
        return struct.unpack_from("<I", head, 8)[0] > 0

    spline_blocks = {}
    optional_keys = {}
    for cls, fname, styles_file, key in (
            ("rail", "track.bin", "track_styles.bin", "track"),
            ("road", "roads.bin", "roads_styles.bin", "roads"),
            ("fence", "fences.bin", "fences_styles.bin", "fences"),
            ("wire", "wires.bin", "wires_styles.bin", "wires"),
            ("trees", "trees.bin", "trees_styles.bin", "trees"),
            ("other", "other.bin", "other_styles.bin", "other")):
        if not has_vertices(fname):
            # an empty class is omitted, not declared with an empty style table
            continue
        spline_blocks[cls] = class_block(cls, fname, styles_file)
        if key != "track":
            optional_keys[key] = fname

    manifest = {
        "id": args.map_id, "name": args.map_name,
        "connectorPolicy": "explicit",
        "linkHandles": "link_handles.json",
        "linkVerdicts": [],
        "terrain": "terrain.bin", "track": "track.bin",
        "scenery": "scenery.bin", "consists": "consists.bin",
        "bridges": "bridges.bin", "bridges2": "bridges2.bin",
        "portals": "portals.bin",
        "structures": dict(structure_ids, schema="report58 base export"),
        "splineClasses": spline_blocks,
        "splineIdentityModel": "record-prefix",
        "sourceRoute": {"kuid": args.route_kuid,
                        "config": os.path.relpath(args.route, ROOT)
                        .replace("\\", "/")},
        "sourceSession": args.session_kuid,
        "sessionPlacementModel": 'authored-profile-v3-track-coordinate-v2' if args.session_source else 'preview-template',
        "sourceSessionFile": 'source_session.json' if args.session_source else None,
        "notes": ("Report 58 reusable base export: source record IDs, native "
                  "knots/carriers/port groups; append-only shared catalog."),
    }
    from export_water import export_water
    manifest["water"] = export_water(args.route, map_dir, resolver=corpus.resolver)
    manifest.update(optional_keys)
    json.dump(manifest, open(os.path.join(map_dir, "manifest.json"), "w",
                             encoding="utf-8"), indent=1)
    from audit_route_quality import audit as audit_route_quality
    quality = audit_route_quality(map_dir)
    json.dump(quality, open(os.path.join(map_dir, "route_quality.json"), "w", encoding="utf-8"), indent=1)
    if not quality['mechanicalPassed']:
        raise ValueError('Route geometry closure failed: ' + str(quality['errors']))
    audit['quality'] = {'mechanicalPassed':True, 'nativeParityVerified':False,
                        'linksChecked':quality['linksChecked']}
    audit["files"] = sorted(os.listdir(map_dir))
    corpus.resolver.write_report(os.path.join(args.out, "export_asset_resolution.json"))
    with open(os.path.join(args.out, "base_export_audit.json"), "w",
              encoding="utf-8") as f:
        json.dump(audit, f, indent=1)
    log("done in %.1fs -> %s" % (time.time() - t0, map_dir))
    return 0


if __name__ == "__main__":
    sys.exit(main())
