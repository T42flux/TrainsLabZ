"""im_read.py - Trainz .im indexed mesh reader, exports JSON for the viewer.

Format reversed from rileyzzz/BlenderIMExporter (writer) and validated against
real assets from the mobile dump (GEOM v200/201, INFO v102/104, MATL v102).

Container:
    "JIRF" + u32 bodyLen + "IDXM" + chunks
    chunk = 4CC tag + u32 size + body
    INFO: version + placement; CHNK: version + id + MATL + GEOM (+ optional NINF)

Usage:
    python im_read.py <file.im> <out.json> [--name LABEL]
"""
import json
import struct
import sys


class Reader:
    def __init__(self, data):
        self.d = data
        self.p = 0

    def u32(self):
        v = struct.unpack_from("<I", self.d, self.p)[0]
        self.p += 4
        return v

    def i32(self):
        v = struct.unpack_from("<i", self.d, self.p)[0]
        self.p += 4
        return v

    def f32(self):
        v = struct.unpack_from("<f", self.d, self.p)[0]
        self.p += 4
        return v

    def f3(self):
        return (self.f32(), self.f32(), self.f32())

    def f4(self):
        return (self.f32(), self.f32(), self.f32(), self.f32())

    def u16(self):
        v = struct.unpack_from("<H", self.d, self.p)[0]
        self.p += 2
        return v

    def skip(self, n):
        self.p += n

    def raw(self, n):
        b = self.d[self.p:self.p + n]
        self.p += n
        return b

    def jet_str(self):
        n = self.u32()
        wide = bool(n & 0x40000000)
        n = n & 0x3FFFFFFF
        raw = self.raw(n)
        if wide:
            # A zero high byte in an ASCII UTF-16 code unit is not the
            # terminator. Decode complete code units before trimming NULs.
            return raw.decode("utf-16le", "strict").split('\0')[0]
        return raw.split(b"\0")[0].decode("utf-8", "replace")


def load(path):
    d = open(path, "rb").read()
    if d[:4] != b"JIRF":
        if d[:4] == b"IM  " or d[:2] == b"IM":
            return d, 0
        raise ValueError("not an IM file (no JIRF header)")
    body_len = struct.unpack_from("<I", d, 4)[0]
    body = d[8:8 + body_len]
    if body[:4] == b"IDXM":
        body = body[4:]
    return body, body_len


def parse_matl(r):
    mat = {"version": r.u32(), "name": "", "props": {}, "textures": []}
    if mat["version"] >= 102:
        mat["name"] = r.jet_str()
        n = r.u32()
        for _ in range(n):
            k = r.jet_str()
            mat["props"][k] = r.jet_str()
    mat["two_sided"] = r.u32()
    if mat["version"] >= 102:
        mat["opacity"] = r.f32()
    mat["ambient"] = r.f3()
    mat["diffuse"] = r.f3()
    mat["specular"] = r.f3()
    mat["emissive"] = r.f3()
    mat["shininess"] = r.f32()
    n = r.u32()
    for _ in range(n):
        ttype = r.u32()
        tpath = r.jet_str()
        amount = r.f32()
        mat["textures"].append({"type": ttype, "path": tpath, "amount": amount})
    return mat


def parse_geom(r):
    ver = r.u32()
    geom = {"version": ver}
    flags = r.u32()
    use_tangents = 0
    if ver >= 201:
        use_tangents = r.u32()
    area = r.f32()
    n_verts = r.u32()
    if ver >= 101:
        n_prims = r.u32()
        n_indices = r.u32()
        n_fnormals = r.u32()
    else:
        n_prims = r.u32()
        n_indices = n_prims * 3
        n_fnormals = n_verts
    if ver in (103, 104):
        r.u32()  # texcoord sets
    if ver >= 102:
        r.u32()  # max influence
    if ver >= 200:
        parent = r.u32()
        if parent:
            # first u32 was the jet_str length; decode carefully
            wide = bool(parent & 0x40000000)
            n = parent & 0x3FFFFFFF
            rawb = r.raw(n)
            geom["parent"] = rawb.decode("utf-16le" if wide else "utf-8", "replace").split('\0')[0]
        else:
            geom["parent"] = None

    positions, uvs = [], []
    for _ in range(n_verts):
        positions.append(r.f3())
        uvs.append((r.f32(), r.f32()))
    indices = [r.u16() for _ in range(n_indices)]
    vnormals = [r.f3() for _ in range(n_verts)]
    fnormals = [r.f3() for _ in range(n_fnormals)]
    colors = None
    if ver == 104:
        colors = [tuple(r.raw(4)) for _ in range(n_verts)]
    tangents = None
    if ver >= 201 and use_tangents:
        tangents = [r.f3() for _ in range(n_verts)]
    geom.update(dict(area=area, flags=flags, n_verts=n_verts, n_indices=n_indices,
                     positions=positions, uvs=uvs, indices=indices,
                     normals=vnormals, face_normals=fnormals, colors=colors,
                     tangents=tangents))
    if max(geom["indices"] or [0]) >= n_verts:
        raise ValueError("index out of range in GEOM v%d" % ver)
    return geom


def parse_im(path):
    body, body_len = load(path)
    r = Reader(body)
    out = {"meshes": [], "info": None, "truncated": False}
    while r.p + 8 <= len(body):
        tag = r.raw(4)
        size = r.u32()
        end = r.p + size
        if end > len(body):
            out["truncated"] = True
            break
        if tag == b"INFO":
            info = {"version": r.u32()}
            info["location"] = r.f3()
            info["rotation"] = r.f4()
            info["n_attrs"] = r.u32()
            if info["version"] >= 102:
                info["max_influence_v"] = r.u32()
                info["max_influence_c"] = r.u32()
            if info["version"] >= 104:
                info["bounds_min"] = r.f3()
                info["bounds_max"] = r.f3()
            out["info"] = info
        elif tag == b"CHNK":
            chnk = {"version": r.u32(), "id": r.u32()}
            while r.p + 8 <= end:
                tag2 = r.raw(4)
                size2 = r.u32()
                end2 = r.p + size2
                if tag2 == b"MATL":
                    chnk["material"] = parse_matl(r)
                elif tag2 == b"GEOM":
                    chnk["geom"] = parse_geom(r)
                r.p = end2
            if "geom" in chnk:
                out["meshes"].append(chnk)
        r.p = end
    return out


def parse_im_truncated(path):
    """Tolerant parse: keep completed chunks when the tail is cut off."""
    try:
        return parse_im(path)
    except struct.error:
        body, _ = load(path)
        out = {"meshes": [], "info": None, "truncated": True}
        r = Reader(body)
        while r.p + 8 <= len(body):
            tag = r.raw(4)
            size = r.u32()
            end = r.p + size
            if tag == b"INFO" and end <= len(body):
                try:
                    out["info"] = parse_info_at(body, r.p)
                except struct.error:
                    pass
            elif tag == b"CHNK":
                try:
                    chnk = parse_chnk_at(body, r.p, end)
                    if chnk and "geom" in chnk:
                        out["meshes"].append(chnk)
                except struct.error:
                    out["truncated"] = True
                    break
            r.p = end if end <= len(body) else len(body)
        return out


def parse_info_at(body, p):
    r = Reader(body)
    r.p = p
    info = {"version": r.u32()}
    info["location"] = r.f3()
    info["rotation"] = r.f4()
    info["n_attrs"] = r.u32()
    if info["version"] >= 102:
        info["max_influence_v"] = r.u32()
        info["max_influence_c"] = r.u32()
    if info["version"] >= 104:
        info["bounds_min"] = r.f3()
        info["bounds_max"] = r.f3()
    return info


def parse_chnk_at(body, p, end):
    r = Reader(body)
    r.p = p
    chnk = {"version": r.u32(), "id": r.u32()}
    while r.p + 8 <= end:
        tag2 = r.raw(4)
        size2 = r.u32()
        end2 = r.p + size2
        if end2 > end:
            return chnk if "geom" in chnk else None
        if tag2 == b"MATL":
            chnk["material"] = parse_matl(r)
        elif tag2 == b"GEOM":
            chnk["geom"] = parse_geom(r)
        r.p = end2
    return chnk if "geom" in chnk else None


def export_viewer(im, label, out_path):
    """Flatten to a single viewer JSON with per-material colored meshes."""
    meshes = []
    for ch in im["meshes"]:
        g = ch["geom"]
        m = ch.get("material", {})
        color = m.get("diffuse") or [0.7, 0.7, 0.7]
        meshes.append({
            "name": m.get("name", label),
            "textures": [t["path"] for t in m.get("textures", [])],
            "color": [round(c, 4) for c in color],
            "positions": [[round(v, 4) for v in p] for p in g["positions"]],
            "uvs": [[round(v, 5) for v in uv] for uv in g["uvs"]],
            "normals": [[round(v, 4) for v in n] for n in g["normals"]],
            "indices": g["indices"],
        })
    with open(out_path, "w") as f:
        json.dump({"label": label, "meshes": meshes,
                   "coords": "trainz z-up"}, f)
    tot_v = sum(len(m["positions"]) for m in meshes)
    tot_t = sum(len(m["indices"]) // 3 for m in meshes)
    print("%s: %d meshes, %d verts, %d tris -> %s" %
          (label, len(meshes), tot_v, tot_t, out_path))


def main():
    if len(sys.argv) < 3:
        print(__doc__)
        return 2
    label = "mesh"
    if "--name" in sys.argv:
        label = sys.argv[sys.argv.index("--name") + 1]
    im = parse_im_truncated(sys.argv[1])
    if im["info"]:
        print("INFO v%d loc=%s" % (im["info"]["version"], im["info"]["location"]))
    if im.get("truncated"):
        print("  note: file tail truncated (partial CFIL decode)")
    for ch in im["meshes"]:
        m = ch.get("material", {})
        g = ch["geom"]
        print("  chunk %d: GEOM v%d verts=%d tris=%d mat=%r tex=%s" %
              (ch["id"], g["version"], g["n_verts"], g["n_indices"] // 3,
               m.get("name", "?"), [t["path"].split("\\")[-1] for t in m.get("textures", [])]))
    export_viewer(im, label, sys.argv[2])
    return 0


if __name__ == "__main__":
    sys.exit(main())
