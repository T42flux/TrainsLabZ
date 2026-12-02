"""build55_crossing_anim.py - source crossing animation + attachment data.

Read-only over the archives. For each route level-crossing asset
(`-1:3577` Tside_Crossing2, `-1:100735` Tside_Crossing1) it decodes:

  * the asset's `.im` chunks: per-chunk parent bone (`GEOM.parent`) and MATL
    name, so the engine can find its gate/base meshes in the catalog;
  * `anim.kin` (JIRF): ANIMINFO, the BONE skeleton and the per-frame
    translation+quaternion of each bone. The barrier gates animate over
    `frames` steps; frame 0 is the authored (closed, horizontal) bind pose.

For each placed crossing instance it decodes the map's own `rCbo` record
(`mapfile.obs`): world placement (board h,v + local x,y,z), the yaw the v2
pipeline dropped (hardcoded rot=0 - report 32), and the attached-track
handle list. Handles are joined to `link_handles.json`; rail handles are
matched to `track.bin` edges by endpoint position (the report-52 corrected
record identities).

Writes `trainzlab/assets/maps/british-midlands/crossing_data.json`
(schema `trainzlab-crossing-data/1`) consumed by both the engine renderer
and the Python sidecar.
"""
import json
import math
import os
import struct
import sys
import argparse

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from ja_format import JaArchive  # noqa: E402
import im_read  # noqa: E402
from chump_read import parse_chump
from build57_attachments import inventory_kuid
from kuid_resolver import Resolver

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
DUMP = r"C:\Users\tracy\Downloads\Trainz mobile\files\TrainzResources"
PRIMARY = os.path.join(DUMP, "builtin", "mobile-1.ja")
TRK = os.path.join(ROOT, "ja-lab", "data", "british-midlands", "mapfile.trk")
OBS = os.path.join(ROOT, "ja-lab", "data", "british-midlands", "mapfile.obs")
MAP = os.path.join(ROOT, "trainzlab", "assets", "maps", "british-midlands")
OUT = os.path.join(MAP, "crossing_data.json")

ASSETS = {
    "-1:3577": {"dir": "hash-F4/kuid _1 3577", "username": "Tside_Crossing2",
                "im": "level_crossing/level_crossing.im",
                "kin": "level_crossing/anim.kin"},
    "-1:100735": {"dir": "hash-F7/kuid _1 100735", "username": "Tside_Crossing1",
                  "im": "level_crossing_1track/level_crossing_1track.im",
                  "kin": "level_crossing_1track/anim.kin"},
}

# Trainz (x, y, z) -> engine GL (x, z, -y), as the catalog export uses.
C = np.array([[1.0, 0.0, 0.0], [0.0, 0.0, 1.0], [0.0, -1.0, 0.0]])
CINV = np.linalg.inv(C)


def quat_matrix(q):
    """(x, y, z, w) -> 3x3 rotation matrix (right-handed)."""
    x, y, z, w = q
    n = math.sqrt(x * x + y * y + z * z + w * w) or 1.0
    x, y, z, w = x / n, y / n, z / n, w / n
    return np.array([
        [1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
        [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
        [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)],
    ])


class Kin(object):
    def __init__(self, data):
        self.data = data
        self.info = {}
        self.bones = []          # [{name, children:[...]}]
        self.frames = []         # per frame: {bone_name: (T3, quat4)}
        self._parse()

    def _chunks(self, pos, end):
        while pos + 8 <= end:
            if self.data[pos:pos + 8] == b"ANIMINFO":
                size = struct.unpack_from("<I", self.data, pos + 8)[0]
                yield "ANIMINFO", pos + 12, pos + 12 + size
                pos = pos + 12 + size
                continue
            tag = bytes(self.data[pos:pos + 4])
            size = struct.unpack_from("<I", self.data, pos + 4)[0]
            body = pos + 8
            if body + size > end:
                break
            yield tag.decode("latin1"), body, body + size
            pos = body + size

    def _bone(self, p, end):
        ver, = struct.unpack_from("<I", self.data, p)
        name_len, = struct.unpack_from("<I", self.data, p + 4)
        name = self.data[p + 8:p + 8 + name_len].split(b"\x00")[0].decode()
        child_count, = struct.unpack_from("<I", self.data, p + 8 + name_len)
        node = {"name": name, "version": ver, "children": []}
        q = p + 12 + name_len
        for _ in range(child_count):
            tag = bytes(self.data[q:q + 4])
            size, = struct.unpack_from("<I", self.data, q + 4)
            assert tag == b"BONE", tag
            child = self._bone(q + 8, q + 8 + size)
            node["children"].append(child)
            q = q + 8 + size
        return node

    def _parse(self):
        assert self.data[:4] == b"JIRF"
        body_len, = struct.unpack_from("<I", self.data, 4)
        start, end = 8, 8 + body_len
        for tag, body, nxt in self._chunks(start, end):
            if tag == "ANIMINFO":
                ver, name_len = struct.unpack_from("<II", self.data, body)
                self.info["version"] = ver
                self.info["name"] = self.data[body + 8:body + 8 + name_len] \
                    .split(b"\x00")[0].decode()
                off = body + 8 + name_len
                frames, fps = struct.unpack_from("<II", self.data, off)
                self.info["frames"] = frames
                self.info["fps"] = fps
            elif tag == "EVNT":
                count, = struct.unpack_from("<I", self.data, body + 4)
                self.info["events"] = count
            elif tag == "SKEL":
                ver, = struct.unpack_from("<I", self.data, body)
                p = body + 4
                tag2 = bytes(self.data[p:p + 4])
                size, = struct.unpack_from("<I", self.data, p + 4)
                assert tag2 == b"BONE", tag2
                self.bones = [self._bone(p + 8, p + 8 + size)]
            elif tag == "FRAM":
                ver, idx = struct.unpack_from("<II", self.data, body)
                flat = list(self.bones)
                order = []

                def walk(n):
                    order.append(n["name"])
                    for c in n["children"]:
                        walk(c)
                walk(self.bones[0])
                values = np.frombuffer(self.data, "<f4",
                                       count=(nxt - body - 8) // 4,
                                       offset=body + 8)
                assert len(values) == 7 * len(order), len(values)
                frame = {}
                for i, name in enumerate(order):
                    t = tuple(float(v) for v in values[i * 7:i * 7 + 3])
                    q = tuple(float(v) for v in values[i * 7 + 3:i * 7 + 7])
                    frame[name] = (t, q)
                self.frames.append(frame)


def im_bind_poses(data):
    """Compose IM v100 SKEL parent-relative transforms into model space."""
    poses={}
    def bone(p,parent_r,parent_t):
        version,ln=struct.unpack_from('<II',data,p)
        if version!=100:raise ValueError(f'Unsupported IM bone version {version}')
        name=data[p+8:p+8+ln].rstrip(b'\0').decode()
        q=p+8+ln;values=struct.unpack_from('<7f',data,q);q+=28
        rotation=parent_r@quat_matrix(values[3:])
        translation=parent_t+parent_r@np.array(values[:3])
        poses[name]=(translation,rotation)
        count=struct.unpack_from('<I',data,q)[0];q+=4
        for _ in range(count):
            tag,size=struct.unpack_from('<4sI',data,q)
            if tag!=b'BONE':raise ValueError('Invalid IM bone child')
            bone(q+8,rotation,translation);q+=8+size
    p=12 if data[8:12]==b'IDXM' else 8
    while p+8<=len(data):
        tag,size=struct.unpack_from('<4sI',data,p)
        if tag==b'SKEL':
            bone(p+20,np.eye(3),np.zeros(3));return poses
        p+=8+size
    raise ValueError('Crossing animation has no IM bind skeleton')


def read_asset(ja, kuid):
    spec = ASSETS[kuid]
    im_path = spec["dir"] + "/" + spec["im"]
    kin_path = spec["dir"] + "/" + spec["kin"]

    def get(path):
        for r in ja.records:
            if r["name"].replace("\\", "/") == path:
                return ja.get_data(r)[0]
        raise RuntimeError("missing archive entry " + path)

    im_data = get(im_path)
    tmp = os.path.join(os.environ.get("TEMP", "."), "xing55.im")
    with open(tmp, "wb") as f:
        f.write(im_data)
    im = im_read.parse_im(tmp)
    kin = Kin(get(kin_path))
    bind=im_bind_poses(im_data)
    bind_error=0.0
    for name,(t,r) in bind.items():
        kt,kq=kin.frames[0][name]
        bind_error=max(bind_error,float(np.linalg.norm(t-np.array(kt))),
                       float(np.max(abs(r-quat_matrix(kq)))))
    if bind_error>0.001:
        raise ValueError(f'{kuid}: KIN closed pose differs from IM skeleton by {bind_error}')

    chunks = []
    for ch in im["meshes"]:
        m = ch.get("material", {})
        chunks.append({
            "id": ch["id"],
            "parent": ch["geom"].get("parent"),
            "material": m.get("name") or "",
            "verts": len(ch["geom"]["positions"]),
        })

    # KIN FRAM stores absolute model-space bone poses. The IM SKEL stores
    # parent-relative bind poses: composing its root and child yields FRAM's
    # closed pose. Do not multiply FRAM by the root a second time.
    root_name = kin.bones[0]['name']
    root = kin.frames[0][root_name]
    root_m = quat_matrix(root[1])
    root_t = np.array(root[0])
    gate_names = [c["parent"] for c in chunks
                  if c["parent"] and c["parent"] != root_name]
    gate_bones = []
    for name in sorted(set(gate_names)):
        frames = []
        for fi, frame in enumerate(kin.frames):
            t, q = frame[name]
            r_bone = quat_matrix(q)
            m_gl = C @ r_bone @ CINV
            t_gl = C @ np.array(t)
            frames.append([round(float(v), 6) for v in t_gl] +
                          [round(float(v), 6) for row in m_gl for v in row])
        gate_bones.append({"bone": name, "frames": frames})

    if not gate_bones:
        # Static crossing asset: its meshes are parented to the root bone, so
        # there is no source barrier animation to export. Keep the decoded
        # chunks and record the asset explicitly instead of failing the route.
        return {
            "kuid": kuid,
            "username": spec["username"],
            "source": spec['archive'] + " " + spec["dir"],
            "anim": kin.info,
            "bindPoseMaxError": bind_error,
            "chunks": chunks,
            "rootFrame": [round(float(v), 6) for v in C @ root_t] +
                         [round(float(v), 6) for row in C @ root_m @ CINV for v in row],
            "gates": [],
            "handedness": None,
            "tip_height_first_last": None,
            "staticNoGateBones": True,
            "reason": 'no mesh parented to a non-root KIN bone; static crossing placement',
        }

    # Opening direction sanity: the arm tip in the bone's local +X (front) or
    # -X (back) must rise (Trainz z) over the animation. Keep the standard
    # right-handed matrix if so, else mirror the quaternion y (the game used
    # the opposite handedness for this data).
    def tip_height(z_sign):
        heights = []
        for frame in (kin.frames[0], kin.frames[-1]):
            t, q = frame[gate_bones[0]["bone"]]
            q = (q[0], q[1] * z_sign, q[2], q[3])
            arm = 1.0 if gate_bones[0]["bone"].endswith("frontgate") else -1.0
            local = np.array(t) + quat_matrix(q) @ np.array(
                [5.25 * arm, 0.0, 0.0])
            heights.append(local[2])
        return heights

    h_std = tip_height(1.0)
    h_flip = tip_height(-1.0)
    flip = h_flip[1] > h_std[1]
    if flip:
        for gate in gate_bones:
            for fr in gate["frames"]:
                # frames were stored already multiplied; rebuild with flipped q
                pass
        # rebuild with flipped quaternions
        gate_bones = []
        for name in sorted(set(gate_names)):
            frames = []
            for frame in kin.frames:
                t, q = frame[name]
                q = (q[0], -q[1], q[2], q[3])
                r_bone = quat_matrix(q)
                m_gl = C @ r_bone @ CINV
                t_gl = C @ np.array(t)
                frames.append([round(float(v), 6) for v in t_gl] +
                              [round(float(v), 6) for row in m_gl
                               for v in row])
            gate_bones.append({"bone": name, "frames": frames})

    return {
        "kuid": kuid,
        "username": spec["username"],
        "source": spec['archive'] + " " + spec["dir"],
        "anim": kin.info,
        "bindPoseMaxError":bind_error,
        "chunks": chunks,
        "rootFrame": [round(float(v), 6) for v in C @ root_t] +
                     [round(float(v), 6) for row in C @ root_m @ CINV for v in row],
        "gates": gate_bones,
        "handedness": "flipped" if flip else "standard",
        "tip_height_first_last": [round(x, 3) for x in
                                  (h_flip if flip else h_std)],
    }


# ------------------------------------------------------------------- map data
def read_rCbo():
    d = open(OBS, "rb").read()
    pos, n = 16, len(d)
    out = []
    while pos + 20 <= n:
        tag = d[pos:pos + 4]
        if tag == b"\x10\x00\x00\x00":
            break
        L, = struct.unpack_from("<I", d, pos + 12)
        ln = 20 + L
        if ln < 20 or pos + ln > n:
            break
        if tag == b"rCbo":
            cid, user = struct.unpack_from("<Ii", d, pos + 4)
            body = d[pos:pos + 20 + L]
            h, v = struct.unpack_from("<hh", body, 42)
            x, y, z = struct.unpack_from("<fff", body, 46)
            rot, = struct.unpack_from("<f", body, 58)
            # list section from 80: three count-prefixed lists (single u32s,
            # attached-track handles, then (handle, port) pairs), ffffffff.
            p = 80
            lists = []
            widths = (1, 1, 2)
            for li in range(3):
                if p + 4 > L + 16:
                    break
                count, = struct.unpack_from("<I", body, p)
                if count == 0xFFFFFFFF:
                    break
                p += 4
                width = widths[li]
                vals = list(struct.unpack_from("<%dI" % (count * width),
                                               body, p))
                lists.append(vals)
                p += 4 * count * width
            out.append({
                "user": user, "content": cid,
                "world_trainz": [h * 720.0 + x, v * 720.0 + y, z],
                "rot_rad": rot,
                "lists": lists,
            })
        pos += ln
    return out


def read_trk_links():
    d = open(TRK, "rb").read()
    u32 = lambda p: struct.unpack_from("<I", d, p)[0]
    i32 = lambda p: struct.unpack_from("<i", d, p)[0]
    f32 = lambda p: struct.unpack_from("<f", d, p)[0]
    recs, o = [], 16
    while o + 16 <= len(d):
        tag = d[o:o + 4]
        if tag not in (b"tSkt", b"rBkt", b"xVkt"):
            o += 1
            continue
        size = u32(o + 12)
        recs.append((tag.decode(), o, u32(o - 4)))
        o += 16 + size + 4
    verts = {}
    for tag, off, ser in recs:
        if tag != "xVkt":
            continue
        h, v = struct.unpack_from("<hh", d, off + 20)
        verts[ser] = [h * 720.0 + f32(off + 24), f32(off + 32),
                      -(v * 720.0 + f32(off + 28))]
    links = {}
    for tag, off, ser in recs:
        if tag == "tSkt":
            links[ser] = {"kind": "tSkt", "kuid": "%d:%d" % (i32(off + 8),
                                                             u32(off + 4)),
                          "A": u32(off + 20), "B": u32(off + 24)}
        elif tag == "rBkt":
            links[ser] = {"kind": "rBkt", "kuid": "%d:%d" % (i32(off + 8),
                                                             u32(off + 4)),
                          "A": u32(off + 24), "B": u32(off + 28)}
    return verts, links


def read_track_graph():
    d = open(os.path.join(MAP, "track.bin"), "rb").read()
    assert d[:4] == b"TLTR"
    ver, n = struct.unpack_from("<II", d, 4)
    p = 12
    raws = [struct.unpack_from("<3f", d, p + 12 * i) for i in range(n)]
    p += n * 12
    e, = struct.unpack_from("<I", d, p)
    p += 4
    edges = [struct.unpack_from("<2I", d, p + 8 * i) for i in range(e)]
    # canonicalise duplicate positions exactly like the sidecar TrackHost
    by_pos, canon = {}, []
    for i, v in enumerate(raws):
        canon.append(by_pos.setdefault(v, i))
    return raws, [(canon[a], canon[b]) for a, b in edges]


def main():
    global TRK,OBS,MAP,OUT,ASSETS
    ap=argparse.ArgumentParser()
    ap.add_argument('--source',default=os.path.dirname(TRK))
    ap.add_argument('--map',default=MAP)
    ap.add_argument('--resources',default=DUMP)
    ap.add_argument('--inventory',default=os.path.join(ROOT,'ja-lab/out/asset_inventory.json'))
    args=ap.parse_args()
    TRK=os.path.join(args.source,'mapfile.trk');OBS=os.path.join(args.source,'mapfile.obs')
    MAP=args.map;OUT=os.path.join(MAP,'crossing_data.json')
    rcbos = read_rCbo()
    resolver=Resolver(resources=args.resources,verbose=False)
    assets={};ASSETS={}
    for kuid in sorted({f"{r['user']}:{r['content']}" for r in rcbos}):
        entity=resolver.resolve(kuid,referrer='crossing animation')
        if entity is None:raise ValueError(f'Missing crossing asset {kuid}')
        a={'dir':entity.dir,'archive':entity.archive}
        with JaArchive(os.path.join(args.resources,a['archive'])) as ja:
            prefix=a['dir']+'/'
            files=[r['name'] for r in ja.records if r['name'].startswith(prefix)]
            cfg_rec=next(r for r in ja.records if r['name']==prefix+'config.chump')
            cfg=resolver.config(entity)
            im_files=[f for f in files if f.endswith('.im')]
            kin_files=[f for f in files if f.endswith('.kin')]
            if len(im_files)!=1 or len(kin_files)!=1:
                raise ValueError(f'{kuid}: crossing mesh/animation selection needs mesh-table support')
            ASSETS[kuid]={'dir':a['dir'],'archive':a['archive'],'username':cfg.get('username') or a.get('username'),
                         'im':im_files[0][len(prefix):],'kin':kin_files[0][len(prefix):]}
            assets[kuid]=read_asset(ja,kuid)

    verts, links = read_trk_links()
    graph_verts, graph_edges = read_track_graph()

    instances = []
    handle_classes={r['handle']:r['class_'] for r in json.load(open(os.path.join(MAP,'link_handles.json')))['links']}
    graph_positions = np.array([v for v in graph_verts], dtype=np.float64)
    for rec in rcbos:
        kuid = "%d:%d" % (rec["user"], rec["content"])
        attached = []
        if len(rec["lists"]) > 1:
            for handle in rec["lists"][1]:
                link = links.get(handle)
                if link is None:
                    attached.append({"handle": handle, "missing": True})
                    continue
                a = verts.get(link["A"])
                b = verts.get(link["B"])
                entry = {"handle": handle, "kind": link["kind"],
                         "kuid": link["kuid"], "knotA": link["A"],
                         "knotB": link["B"],
                         "rail": handle_classes.get(handle)=='rail'}
                if a and b:
                    entry["a"] = [round(x, 3) for x in a]
                    entry["b"] = [round(x, 3) for x in b]
                    mid = np.array(a) + (np.array(b) - np.array(a)) * 0.5
                    entry["mid"] = [round(x, 3) for x in mid]
                    entry["graph_snap_m"] = round(float(np.min(
                        np.linalg.norm(graph_positions - mid, axis=1))), 3)
                attached.append(entry)
        instances.append({
            "kuid": kuid,
            "pos_gl": [round(rec["world_trainz"][0], 3),
                       round(rec["world_trainz"][2], 3),
                       round(-rec["world_trainz"][1], 3)],
            "rot_deg": round(math.degrees(rec["rot_rad"]) % 360.0, 3),
            "attached": attached,
            "trigger_pairs": [rec["lists"][2][i:i + 2]
                              for i in range(0, len(rec["lists"][2]), 2)]
            if len(rec["lists"]) > 2 else [],
        })

    doc = {
        "schema": "trainzlab-crossing-data/1",
        "generated_by": "ja-lab/scripts/build55_crossing_anim.py",
        "source": {"resources": args.resources, "obs": OBS,
                   "track": "track.bin (TLTR v4, report-53 export)"},
        "assets": assets,
        "instances": instances,
    }
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "w", encoding="utf-8") as f:
        json.dump(doc, f, indent=1)
    resolver.write_report(os.path.join(MAP,'crossing_asset_resolution.json'))
    print("wrote %s" % OUT)
    for k, a in assets.items():
        print("  asset %-10s chunks %d, gates %s, anim frames %d @ %s fps, "
              "handedness %s, tip z %s" % (
                  k, len(a["chunks"]), [g["bone"] for g in a["gates"]],
                  a["anim"]["frames"], a["anim"]["fps"], a["handedness"],
                  a["tip_height_first_last"]))
    for inst in instances:
        rails = [e for e in inst["attached"] if e.get("rail")]
        snaps = [e.get("graph_snap_m") for e in rails if e.get("graph_snap_m")]
        print("  instance %-10s pos %s rot %.1f deg attached %d (%d rail, "
              "graph snap max %s m) trigger_pairs %s" % (
                  inst["kuid"], inst["pos_gl"], inst["rot_deg"],
                  len(inst["attached"]), len(rails),
                  max(snaps) if snaps else "-", inst["trigger_pairs"]))
    return 0


if __name__ == "__main__":
    sys.exit(main())
