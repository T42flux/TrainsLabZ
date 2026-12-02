"""mesh_read.py - Trainz .im/.pm (JIRF) mesh reader with ATCH attachments.

Container: "JIRF" + u32 bodyLen + optional "IDXM" + chunk stream
    chunk = 4CC tag + u32 size + body
Chunks handled: INFO (mesh-wide info), CHNK (per-material geometry: MATL+GEOM),
ATCH (attachments: version, count, per: jet_str name, 9f orientation matrix,
3f position), SKEL/INFL/others skipped.

GEOM/MATL parsing shared with im_read.py (validated against the mobile corpus).
"""
import struct

from im_read import Reader, parse_matl, parse_geom, parse_info_at


class MeshParseError(Exception):
    pass


def parse_jirf(data):
    """Return dict(info=..., meshes=[chnk...], attachments=[...], chunks=[...])."""
    if data[:4] != b"JIRF":
        raise MeshParseError("not a JIRF file")
    body_len = struct.unpack_from("<I", data, 4)[0]
    body = data[8:8 + body_len]
    if body[:4] == b"IDXM":
        body = body[4:]
    out = {"info": None, "meshes": [], "attachments": [], "chunks": []}
    r = Reader(body)
    while r.p + 8 <= len(body):
        tag = r.raw(4)
        size = r.u32()
        end = r.p + size
        if end > len(body):
            break
        if tag == b"INFO":
            out["info"] = parse_info_at(body, r.p)
        elif tag == b"CHNK":
            chnk = {"version": r.u32(), "id": r.u32()}
            while r.p + 8 <= end:
                tag2 = r.raw(4)
                size2 = r.u32()
                end2 = r.p + size2
                if end2 > end:
                    break
                if tag2 == b"MATL":
                    chnk["material"] = parse_matl(r)
                elif tag2 == b"GEOM":
                    chnk["geom"] = parse_geom(r)
                r.p = end2
            if "geom" in chnk:
                out["meshes"].append(chnk)
        elif tag == b"ATCH":
            out["attachments"] = parse_atch(body, r.p, end)
        r.p = end
    return out


def _f9(r):
    return tuple(r.f32() for _ in range(9))


def parse_atch(body, pos, end):
    r = Reader(body)
    r.p = pos
    version = r.u32()
    count = r.u32()
    atts = []
    for _ in range(count):
        name = r.jet_str()
        ori = _f9(r)
        pos3 = r.f3()
        atts.append({"name": name, "orientation": ori, "position": pos3})
    if r.p > end:
        raise MeshParseError("ATCH overran chunk")
    return atts


def mesh_material_color(mat):
    d = mat.get("diffuse") or (0.7, 0.7, 0.7)
    a = mat.get("opacity")
    if a is None:
        a = 1.0
    return [d[0], d[1], d[2], a]


def flatten_mesh(parsed, asset_name):
    """Yield engine-ready mesh dicts (one per CHNK) with material info."""
    for ch in parsed["meshes"]:
        g = ch["geom"]
        m = ch.get("material", {})
        verts = []
        normals = g.get("normals") or []
        uvs = g.get("uvs") or [(0.0, 0.0)] * g["n_verts"]
        for i, p in enumerate(g["positions"]):
            n = normals[i] if i < len(normals) else (0.0, 0.0, 1.0)
            uv = uvs[i] if i < len(uvs) else (0.0, 0.0)
            verts.append((p[0], p[1], p[2], n[0], n[1], n[2], uv[0], uv[1]))
        yield {
            "parent": g.get("parent"),
            "name": "%s/%s" % (asset_name, m.get("name") or "mesh%d" % ch["id"]),
            "verts": verts,
            "indices": list(g["indices"]),
            "material": {
                "name": m.get("name") or "%s_mat" % asset_name,
                "color": mesh_material_color(m),
                "doubleSided": bool(m.get("two_sided")),
                "textures": [t["path"] for t in m.get("textures", [])],
            },
        }
