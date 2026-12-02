"""Route export, corrected in report 52.

Records are [u32 object ID][tag/KUID/size header][body]. The word AFTER
the body is the NEXT record's ID (or the section terminator), not a trailer.
With prefix IDs every link X/Y pair equals its two vertex carrier IDs.
Style and geometry belong to that same record; no image rule or orphan repair.
Preserve each authored bridge link's full path and its own style.
Writes under ja-lab/out/struct22/, or the directory passed with --out.
"""
import json
import math
import os
import struct
import sys
from collections import Counter, defaultdict

import numpy as np
from spline_semantics import spline_class, validate_trk

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "ja-lab", "out", "struct22")
if "--out" in sys.argv:
    OUT = sys.argv[sys.argv.index("--out") + 1]
os.makedirs(OUT, exist_ok=True)
ROUTE = os.path.join(ROOT, "ja-lab", "data", "british-midlands")
if "--route" in sys.argv:
    ROUTE = sys.argv[sys.argv.index("--route") + 1]
TRK = os.path.join(ROUTE, "mapfile.trk")
S21 = os.path.join(ROOT, "ja-lab", "out", "struct21")
MAX_STEP = 5.0
WELD = 0.05

CLASSES = {
    "rail": [(50003, 9), (15, -1)],
    "road": [(19, -1), (1017, -1), (20, -1)],
    "fence": [(17, -1), (18, -1), (1018, -1), (401, -12), (1019, -1)],
    "wire": [(25, -1), (1025, -1)],
    "trees": [(1026, -1), (1027, -1)],
}
STYLE_CLASS = {}
for _c, _ks in CLASSES.items():
    for _k in _ks:
        STYLE_CLASS[_k] = _c
FNAME = {"rail": "track", "road": "roads", "fence": "fences", "wire": "wires",
         "trees": "trees", "other": "other"}
STEEL = {(22011, 44482)}
ROAD_BRIDGE = (1058, -1)
BRIDGE_RAIL = {(101166, -1), (1024, -1), (1028, -1), (110000, -1),
               (22011, 44482)}
ROAD_BRIDGES = {ROAD_BRIDGE}
BRIDGE_TRACK_KUIDS = {(15,-1)}
BRIDGE_SOURCE_CONFIGS = {}
RESOLVER = None
CORRUPT = 0xFFFFFFFF
MIN_DROP = 2.0
GAP_MERGE = 2
MIN_STONE_LEN = 20.0
MIN_STEEL_LEN = 30.0
STEEL_CAP_M = 48.0


def configure_source_styles(T, B):
    """Route geometry classes come from KUID configs, including new rails.

    Catalog-specific nonrail grouping remains a compatibility fallback when
    old track configs omit a type. Unknown rail KUIDs still use istrack.
    Bridges are classified from their own metadata and their carried track's
    config (``bridgetrack``): a bridge whose carried track is a road is a road
    bridge, one whose carried track is rail is a rail bridge. Names never
    decide classification. The KUID+revision resolver records provenance and
    reports missing/conflicting candidates.
    """
    from pathlib import Path
    from kuid_resolver import Resolver
    from build57_attachments import scalar
    from chump_read import parse_chump
    global RESOLVER
    resources = Path(r'C:\Users\tracy\Downloads\Trainz mobile\files\TrainzResources')
    inventory = Path(ROOT)/'ja-lab/out/asset_inventory.json'
    for option, target in (('--resources','resources'),('--inventory','inventory')):
        if option in sys.argv:
            value = Path(sys.argv[sys.argv.index(option)+1])
            if target=='resources':resources=value
            else:inventory=value
    RESOLVER=Resolver(resources=resources, inventory=inventory, verbose=False)
    configs={}
    carried={}   # style key -> (kc,ku) of the track it carries (bridges)
    missing_carried={}  # bridge style key -> absent carried-track KUID string
    def config(key):
        if key in configs:return configs[key]
        e=RESOLVER.resolve((int(key[1]),int(key[0]),0),
                           referrer='route style %d:%d'%(key[1],key[0]))
        if e is None:raise ValueError(f'Missing spline KUID %d:%d'%(key[1],key[0]))
        cfgs=RESOLVER.config(e);configs[key]=cfgs
        return cfgs
    for r in T+B:
        key=(r['kc'],r['ku']);k=f'{key[1]}:{key[0]}'
        cfg=config(key)
        clazz,evidence=spline_class(cfg,STYLE_CLASS.get(key))
        if cfg.get('kind')=='bridge':
            raw=cfg.get('bridgetrack',[15])  # native legacy default
            if isinstance(raw,dict):
                user,content=map(int,raw['kuid'].split(':'));track=(content,user)
            else:
                nums=[int(x) for x in (raw if isinstance(raw,list) else [raw])]
                if len(nums)>=2:
                    # try both field orders through the resolver; record which
                    # one resolves rather than guessing from the name.
                    candidates=[(nums[0],nums[1]),(nums[1],nums[0])]
                    track=None
                    for c,u in candidates:
                        if RESOLVER.resolve((u,c,0),referrer='bridgetrack',
                                            required=False) is not None:
                            track=(c,u);break
                    if track is None:track=(nums[0],nums[1])
                else:
                    track=(nums[0],-1)
            # classify the bridge from its carried track's own config when the
            # carried track is known; this is format metadata, not the name.
            # If the carried track asset is absent from every archive, keep the
            # bridge and its own authored meshes, classify from the bridge's
            # own declared evidence and record the missing dependency instead of
            # aborting the whole route import.
            if track!=(15,-1):
                if RESOLVER.resolve((track[1],track[0],0),referrer='bridgetrack',
                                    required=False) is None:
                    missing_carried[key]='%d:%d'%(track[1],track[0])
                    clazz,evidence=spline_class(cfg,STYLE_CLASS.get(key))
                    if evidence is None:evidence='missing-carried-track'
                else:
                    tcfg=config(track)
                    clazz,evidence=spline_class(tcfg,STYLE_CLASS.get(track))
                    STYLE_CLASS[track]=clazz
            else:
                clazz,evidence='rail','legacy-carried-track-15'
            carried[key]=track
            BRIDGE_TRACK_KUIDS.add(track)
            BRIDGE_SOURCE_CONFIGS[key]={'track':track,
                'surfaceGuide':str(cfg.get('type','')).lower()=='rails',
                'maxOffset':max([abs(float(x)) for x in cfg.get('trackoffsets',[0])])+0.01}
            if clazz=='rail':BRIDGE_RAIL.add(key)
            elif clazz=='road':ROAD_BRIDGES.add(key)
        STYLE_CLASS[key]=clazz
    json.dump({f'{k[1]}:{k[0]}':{'kind':v.get('kind'),'class':STYLE_CLASS[k],
               'istrack':v.get('istrack'),'isroad':v.get('isroad'),
               'type':v.get('type'),'roleEvidence':('missing-carried-track; own-bridge-config' if k in missing_carried else 'carried-track' if k in carried else spline_class(v,next((c for c,ks in CLASSES.items() if k in ks),None))[1]),'bridgetrack':carried.get(k),
               'bridgetrackKuid':('%d:%d'%carried[k][1::-1]) if k in carried else None,
               'missingCarriedTrack':missing_carried.get(k)}
               for k,v in configs.items()},open(os.path.join(OUT,'source_style_classes.json'),'w'),indent=2)
    RESOLVER.write_report(os.path.join(OUT,'source_dependencies.json'),
                          extra={'referrer':'struct22 source styles'})
    return configs


def parse_trk():
    d = open(TRK, "rb").read()
    u32 = lambda o: struct.unpack_from("<I", d, o)[0]
    i32 = lambda o: struct.unpack_from("<i", d, o)[0]
    f32 = lambda o: struct.unpack_from("<f", d, o)[0]
    _, recs = validate_trk(d)
    V = {}
    pos = {}
    for tag, off, ser in recs:
        if tag != "xVkt":
            continue
        h = struct.unpack_from("<h", d, off + 20)[0]
        v = struct.unpack_from("<h", d, off + 22)[0]
        V[ser] = dict(A=u32(off + 36), l0=u32(off + 41), l1=u32(off + 46),
                      l2=u32(off + 51), h=h, v=v, x=f32(off + 24),
                      y=f32(off + 28), z=f32(off + 32), off=off,
                      ports=[(u32(off+j),bool(d[off+j+4])) for j in (36,41,46,51)])
        pos[ser] = (h * 720.0 + f32(off + 24), v * 720.0 + f32(off + 28),
                    f32(off + 32))
    T = []
    for tag, off, ser in recs:
        if tag != "tSkt":
            continue
        T.append(dict(ser=ser, X=u32(off + 20), Y=u32(off + 24),
                      kc=u32(off + 4), ku=i32(off + 8), flags=u32(off + 36),
                      u20=u32(off + 40), u24=u32(off + 44), off=off))
    B = []
    for tag, off, ser in recs:
        if tag != "rBkt":
            continue
        B.append(dict(ser=ser, kc=u32(off + 4), ku=i32(off + 8),
                      X=u32(off + 24), Y=u32(off + 28),
                      f20=u32(off + 20), flags=u32(off + 40), off=off))
    return d, V, pos, T, B


def cr_tangents(P):
    n = len(P)
    T = np.zeros_like(P)
    for i in range(n):
        if i == 0:
            T[i] = P[1] - P[0]
        elif i == n - 1:
            T[i] = P[n - 1] - P[n - 2]
        else:
            T[i] = (P[i + 1] - P[i - 1]) * 0.5
    return T


def chord_derivatives(P):
    """Native unit angle bisector (ARM TrackStretch 0x5ffad8).

    Normalize each incident chord, add, then normalize again. The native
    coefficient builder scales this unit direction by this link's length.
    Unequal knot spacing must not bias the direction toward a shorter link.
    """
    D = np.diff(P, axis=0)
    L = np.linalg.norm(D, axis=1)
    U = D / np.maximum(L[:, None], 1e-9)
    T = np.zeros_like(P)
    T[0], T[-1] = U[0], U[-1]
    for i in range(1, len(P)-1):
        bisector = U[i-1] + U[i]
        T[i] = bisector / max(float(np.linalg.norm(bisector)), 1e-9)
    if len(P)>3 and np.linalg.norm(P[0]-P[-1])<1e-6:
        bisector=U[-1]+U[0]
        T[0]=T[-1]=bisector/max(float(np.linalg.norm(bisector)),1e-9)
    return T


def rendered_terrain():
    """This route's rendered triangles, built directly from its source GND.

    The former British live-map path/90,593-vertex constant sampled foreign
    terrain on new routes and made bootstrap exports depend on live assets.
    """
    from gnd_read import parse_gnd
    from export_scene import build_terrain
    version,sections,_=parse_gnd(os.path.join(ROUTE,'mapfile.gnd'))
    raw,indices,_table,_hmin,_hmax=build_terrain(sections,version)
    verts=np.asarray(raw,dtype=np.float32).reshape(-1,9)[:, :3]; nv=len(verts)
    indices=np.asarray(indices,dtype=np.uint32)
    tiles = {}
    for s in range(nv//5329):
        p = verts[s*5329]
        tiles[(round(float(p[0])/720),round(-float(p[2])/720))] = s
    def height(x,z):
        key = (math.floor(x/720),math.floor(-z/720))
        s = tiles.get(key)
        if s is None: return None
        p = verts[s*5329]
        u,v=(x-p[0])/10,(p[2]-z)/10
        iu,iv=min(71,int(u)),min(71,int(v))
        cell = s*72*72*6+(iv*72+iu)*6
        for tri in range(2):
            a,b,c=verts[indices[cell+tri*3:cell+tri*3+3]]
            bx,bz=b[0]-a[0],b[2]-a[2];cx,cz=c[0]-a[0],c[2]-a[2]
            px,pz=x-a[0],z-a[2];den=bx*cz-bz*cx
            wb=(px*cz-pz*cx)/den;wc=(bx*pz-bz*px)/den
            if wb>=-1e-5 and wc>=-1e-5 and wb+wc<=1.00001:
                return float(a[1]*(1-wb-wc)+b[1]*wb+c[1]*wc)
        return None
    return height


def hermite(P0, P1, T0, T1, t):
    t2, t3 = t * t, t * t * t
    return (P0 * (2 * t3 - 3 * t2 + 1) + T0 * (t3 - 2 * t2 + t) +
            P1 * (-2 * t3 + 3 * t2) + T1 * (t3 - t2))


# TRACKTRUTH (struct23): tangent clamp. The uniform Catmull-Rom tangent at a
# near-reversal knot is (P[i+1]-P[i-1])/2 - huge when the two neighbours are
# close (a short link between long ones), so the cubic Hermite between those
# knots bows off the link and can double back in the chord parameter (the
# skink links v904->v906 / v395->v397, the v2104->v2107 reversal). The clamp
# keeps the monotone-cubic limit: the tangent component along the chord stays
# in [0, 3L] (Fritsch-Carlson), and a strongly backward component is removed
# outright. Segments that do not violate either bound keep their exact
# tangents, so their samples are bit-identical.
CLAMP_MAX_RATIO = 3.0
CLAMP_BACKWARD_M = 0.5
CLAMP_ON = "--no-tangent-clamp" not in sys.argv
CLAMP_AUDIT = []


def clamp_tangent(P0, P1, T):
    D = P1 - P0
    L = float(np.linalg.norm(D))
    if L < 1e-9:
        return T, False
    u = D / L
    changed = False
    f = float(np.dot(T, u))
    if f < -CLAMP_BACKWARD_M:
        T = T - u * f
        changed = True
    m = float(np.linalg.norm(T))
    if m > CLAMP_MAX_RATIO * L:
        T = T * (CLAMP_MAX_RATIO * L / m)
        changed = True
    return T, changed


def chains(edge_keys, points=None):
    # Decorative CR curves depend on the assembled chain. Establish that
    # chain by geometry rather than dictionary order or imported vertex IDs.
    # Rail uses its separately proved source-port Hermite construction.
    if points is not None:
        def vertex_key(v):
            return tuple(points[v])
        edge_keys = [tuple(sorted((a,b), key=vertex_key)) for a,b in edge_keys]
        edge_keys.sort(key=lambda e: (vertex_key(e[0]),vertex_key(e[1])))
    else:
        vertex_key = lambda v: v
    adj = defaultdict(list)
    deg = defaultdict(int)
    for eid, (a, b) in enumerate(edge_keys):
        adj[a].append((b, eid))
        adj[b].append((a, eid))
        deg[a] += 1
        deg[b] += 1
    used = set()
    result = []
    for s in sorted(adj, key=vertex_key):
        if deg[s] <= 2:
            continue
        for _, e0 in adj[s]:
            if e0 in used:
                continue
            path = [s]
            cur, pe = s, e0
            used.add(e0)
            while True:
                v = next((vv for vv, ee in adj[cur] if ee == pe), None)
                path.append(v)
                if deg[v] > 2:
                    break
                nxt = [(vv, ee) for vv, ee in adj[v] if ee != pe and ee not in used]
                if not nxt:
                    break
                vv, ee = nxt[0]
                used.add(ee)
                cur, pe = v, ee
            result.append(path)
    for e0, (a, b) in enumerate(edge_keys):
        if e0 in used:
            continue
        path = [a, b]
        used.add(e0)
        cur, pe = b, e0
        while True:
            nxt = [(vv, ee) for vv, ee in adj[cur] if ee != pe and ee not in used]
            if not nxt:
                break
            vv, ee = nxt[0]
            used.add(ee)
            path.append(vv)
            cur, pe = vv, ee
        result.append(path)
    return result


def tess_seg(P0, P1, T0, T1):
    L = float(np.linalg.norm(P1 - P0))
    n = max(2, int(math.ceil(L / MAX_STEP)))
    return [tuple(hermite(P0, P1, T0, T1, k / n)) for k in range(1, n + 1)]


def tess_seg_clamped(P0, P1, T0, T1, va=None, vb=None, chain=None):
    """tess_seg with the TRACKTRUTH tangent clamp + audit record."""
    if not CLAMP_ON:
        return tess_seg(P0, P1, T0, T1)
    ct0, c0 = clamp_tangent(P0, P1, T0)
    ct1, c1 = clamp_tangent(P0, P1, T1)
    if c0 or c1:
        CLAMP_AUDIT.append({
            "chain": chain, "a": va, "b": vb,
            "len_m": round(float(np.linalg.norm(P1 - P0)), 3),
            "t0_clamped": bool(c0), "t1_clamped": bool(c1),
            "max_ratio_before": round(max(
                float(np.linalg.norm(T0)), float(np.linalg.norm(T1))) /
                max(float(np.linalg.norm(P1 - P0)), 1e-9), 2)})
    return tess_seg(P0, P1, ct0, ct1)


def write_tltr(path, vertices, edges, junctions):
    with open(path, "wb") as f:
        f.write(b"TLTR")
        f.write(struct.pack("<I", 4))
        f.write(struct.pack("<I", len(vertices)))
        for p, _k in vertices:
            f.write(struct.pack("<3f", *p))
        f.write(struct.pack("<I", len(edges)))
        for a, b in sorted(edges):
            f.write(struct.pack("<2I", a, b))
        f.write(struct.pack("<I", len(junctions)))
        for j in sorted(junctions):
            f.write(struct.pack("<I", j))


def write_hlst(path, runs):
    with open(path, "wb") as f:
        f.write(b"HLST")
        f.write(struct.pack("<I", len(runs)))
        for start, n, (cid, user) in runs:
            f.write(struct.pack("<II", start, n))
            f.write(struct.pack("<Ii", cid, user))


def load_terrain():
    d = open(os.path.join(ROUTE, "mapfile.gnd"), "rb").read()
    if d[:3] != b"GND":
        raise ValueError("mapfile.gnd missing")
    version = d[3]
    u32 = lambda p: struct.unpack_from("<I", d, p)[0]
    i32 = lambda p: struct.unpack_from("<i", d, p)[0]
    f32 = lambda p: struct.unpack_from("<f", d, p)[0]
    p = 4
    count = u32(p)
    p += 4
    secs = []
    for _ in range(count):
        oh, ov = i32(p), i32(p + 4)
        p += 8
        if version > 11:
            p += 4
        vo = u32(p)
        p += 4
        if version < 16:
            p += 4
        secs.append((oh, ov, vo))

    def read_heights(off):
        q = off
        n = u32(q)
        q += 4
        for _ in range(n):
            q += 12 if f32(q) != 0.0 else 4
        wc = u32(q)
        q += 4 + wc * 8
        heights = []
        for _ in range(76 * 76):
            ident = d[q]
            if ident in (0xFD, 0xFE):
                q += 3
                if ident == 0xFD:
                    heights.append(f32(q))
                    q += 4
                else:
                    heights.append(0.0)
            else:
                while d[q] != 0xFF:
                    q += 3
                q += 1
                heights.append(f32(q))
                q += 4
        return heights
    secs = [(oh, ov, read_heights(vo)) for oh, ov, vo in secs]

    def terrain_h(x, z_gl):
        wx, wy = x, -z_gl
        for oh, ov, hs in secs:
            lx, ly = wx - oh * 720.0, wy - ov * 720.0
            if 0 <= lx <= 720 and 0 <= ly <= 720:
                gx = min(74.0, max(2.0, lx / 10.0))
                gy = min(74.0, max(2.0, ly / 10.0))
                x0, y0 = int(gx), int(gy)
                fx, fy = gx - x0, gy - y0
                x1, y1 = min(75, x0 + 1), min(75, y0 + 1)
                c = lambda ix, iy: hs[ix + iy * 76]
                return ((c(x0, y0) * (1 - fx) + c(x1, y0) * fx) * (1 - fy) +
                        (c(x0, y1) * (1 - fx) + c(x1, y1) * fx) * fy)
        return None
    return terrain_h


def main():
    d, V, pos, T, B = parse_trk()
    configure_source_styles(T, B)
    print("xVkt %d tSkt %d rBkt %d" % (len(V), len(T), len(B)))

    carriers = defaultdict(list)
    for v, vv in V.items():
        for f in ("A", "l0", "l1", "l2"):
            h = vv[f]
            if h != 0xFFFFFFFF:
                carriers[h].append((v, f))
    odd = {h: l for h, l in carriers.items() if len(l) != 2}
    values = {h: l for h, l in carriers.items() if len(l) == 2}
    print("handle values: %d (non-pairs: %d)" % (len(values), len(odd)))
    assert not odd, "Every link must have exactly two vertex carriers"
    assert len({r['ser'] for r in T + B}) == len(T) + len(B)
    assert set(values) == {r['ser'] for r in T + B}
    for r in T + B:
        assert {v for v, _ in values[r['ser']]} == {r['X'], r['Y']}, r
    print("prefix record identities: %d/%d exact endpoint pairs" %
          (len(T) + len(B), len(T) + len(B)))

    by_t = {t["ser"]: t for t in T}
    by_b = {b["ser"]: b for b in B}
    by_all = {**by_t, **by_b}
    edges = {}
    ledger = []
    for h, lst in values.items():
        a, b = lst[0][0], lst[1][0]
        e = {"h": h, "a": a, "b": b, "w": math.dist(pos[a], pos[b]),
             "cls": None, "style": None, "src": None}
        if h in by_t:
            t = by_t[h]
            e["cls"] = STYLE_CLASS.get((t["kc"], t["ku"]), "other")
            e["style"] = (t["kc"], t["ku"])
            e["src"] = "tSkt"
        elif h in by_b:
            br = by_b[h]
            e["cls"] = STYLE_CLASS[(br["kc"], br["ku"])]
            e["style"] = (br["kc"], br["ku"])
            e["src"] = "rBkt"
        else:
            raise ValueError("Unbound native handle %d" % h)
        edges[h] = e
    t_unbound = [t["ser"] for t in T
                 if t["ser"] not in edges and t["ser"] != CORRUPT]
    b_unbound = [b["ser"] for b in B if b["ser"] not in edges]
    vals_norec = [h for h, e in edges.items() if e["src"] == "none"]
    print("tSkt bound %d/%d; rBkt bound %d/%d; "
          "values without record %d" %
          (len(T) - len(t_unbound), len(T), len(B) - len(b_unbound), len(B),
           len(vals_norec)))

    # Report 53: rail tangents use chord distance. A rail carried by a bridge
    # uses that bridge's cubic, plus the two authored lateral offsets. This
    # prevents the rail's outside neighbours from bending it off the deck.
    world = lambda v: np.array((pos[v][0],pos[v][2],-pos[v][1]),float)
    bridge_curves = {}
    bridge_keys = [(r['X'],r['Y']) for r in B if (r['kc'],r['ku']) in BRIDGE_RAIL]
    bridge_pair = {(min(r['X'],r['Y']),max(r['X'],r['Y'])):r for r in B
                   if (r['kc'],r['ku']) in BRIDGE_RAIL}
    for ch in chains(bridge_keys):
        P = np.array([world(v) for v in ch]); D = chord_derivatives(P)
        for i,(a,b) in enumerate(zip(ch,ch[1:])):
            r = bridge_pair[(min(a,b),max(a,b))]
            L = float(np.linalg.norm(P[i+1]-P[i]))
            curve = (P[i],P[i+1],D[i]*L,D[i+1]*L)
            if a != r['X']: curve = (curve[1],curve[0],-curve[3],-curve[2])
            bridge_curves[r['ser']] = curve
    wood_curves = {}
    bridge_constraints = defaultdict(list)
    bridge_matches = []
    for r in T:
        if (r['kc'],r['ku']) not in BRIDGE_TRACK_KUIDS: continue
        choices=[]
        for br in B:
            if br['ser'] not in bridge_curves: continue
            config=BRIDGE_SOURCE_CONFIGS[(br['kc'],br['ku'])]
            if config['track'] != (r['kc'],r['ku']):continue
            for reverse in (False,True):
                a,b=(br['Y'],br['X']) if reverse else (br['X'],br['Y'])
                distances=[float(np.linalg.norm(world(r['X'])-world(a))),
                           float(np.linalg.norm(world(r['Y'])-world(b)))]
                if max(distances) <= config['maxOffset']:
                    choices.append((max(distances),br,reverse))
        if not choices:continue  # this rail is not carried by a bridge
        assert len(choices)==1, (r['ser'],choices)
        _,br,reverse=choices[0]
        A,Z,M,N=bridge_curves[br['ser']]
        if reverse: A,Z,M,N=Z,A,-N,-M
        o0,o1=world(r['X'])-A,world(r['Y'])-Z
        # Smooth endpoint offset preserves lane seats without introducing a
        # tangent step between consecutive physical deck modules.
        curve=(A+o0,Z+o1,M,N)
        wood_curves[r['ser']]=curve
        bridge_constraints[r['X']].append((r['ser'],curve[2]/max(np.linalg.norm(curve[1]-curve[0]),1e-9)))
        bridge_constraints[r['Y']].append((r['ser'],-curve[3]/max(np.linalg.norm(curve[1]-curve[0]),1e-9)))
        bridge_matches.append({'rail':r['ser'],'bridge':br['ser'],
                               'offsetA':o0.tolist(),'offsetB':o1.tolist()})
    surface = rendered_terrain()
    ground_adjustments = []
    rail_neighbours=defaultdict(list)
    for e in edges.values():
        if e['cls']!='rail': continue
        rail_neighbours[e['a']].append(e['b'])
        rail_neighbours[e['b']].append(e['a'])
    # Native vertex ports partition incident links into two sides. The
    # opposite side's endpoint coordinates are averaged before normalization;
    # guessing the two most opposite legs loses authored turnout information.
    # TrackStretch compatibility 0x602914 gives flag 0x20 precedence over
    # ordinary neighbors. 0x602dd0 then aligns the adjoining curve to that
    # straight link (independently at each end).
    native_rail_curves = {}
    straightened = []
    def unit(d):
        return d / max(float(np.linalg.norm(d)), 1e-9)
    def port_derivative(r,v):
        far = r['Y'] if v == r['X'] else r['X']
        own = world(far)-world(v)
        # A physical deck's endpoint control also constrains its approach.
        # Preserve the deck and bend the adjoining ordinary track to meet it.
        port = next(b for h,b in V[v]['ports'] if h == r['ser'])
        if v in bridge_constraints and r['ser'] not in wood_curves and not r['flags'] & 0x20 and np.linalg.norm(own)>12:
            opposite_handles={h for h,b in V[v]['ports'] if b != port}
            constrained=[d for h,d in bridge_constraints[v] if h in opposite_handles]
            if constrained:return -unit(np.mean(constrained,axis=0))
        opposite=[]
        for h,b in V[v]['ports']:
            if b == port or h not in by_all:continue
            other=by_all[h]
            if r['flags'] & 0x20 and not other['flags'] & 0x20:continue
            ov=other['Y'] if other['X']==v else other['X']
            opposite.append((other,world(ov)))
        priority=[other for other,p in opposite if other['flags'] & 0x20]
        if priority and not r['flags'] & 0x20:
            # Native 0x5fa2d0 reads the neighbor's endpoint control vector,
            # which may reflect another straightened leg, rather than its
            # raw chord. Averaging endpoint controls preserves that constraint.
            return -np.mean([port_derivative(other,v) for other in priority],axis=0)
        if not opposite:return unit(own)
        neighbor=np.mean([p for _,p in opposite],axis=0)
        return unit(unit(own)+unit(world(v)-neighbor))
    for r in T:
        if r['ser'] in wood_curves:continue
        a,b=world(r['X']),world(r['Y']);L=float(np.linalg.norm(b-a))
        m,n=port_derivative(r,r['X']),-port_derivative(r,r['Y'])
        native_rail_curves[r['ser']]=(a,b,m*L,n*L)
        if r['flags'] & 0x20:straightened.append(r['ser'])

    # Owner curves can arrive at a shared lane knot with different tangents
    # even when the Surveyor ports explicitly mark a through connection.
    # Ease only the endpoint neighbourhood; keep the owner curve's interior
    # and every authored knot. This also preserves saved session coordinates
    # far along long straight multi-track layouts.
    endpoint_transitions = {}
    full_owner_controls = {}
    physical_rails = {m["rail"] for m in bridge_matches
        if not BRIDGE_SOURCE_CONFIGS[(by_b[m["bridge"]]["kc"],by_b[m["bridge"]]["ku"])]["surfaceGuide"]}
    by_rail = {r['ser']:r for r in T if STYLE_CLASS[(r['kc'],r['ku'])]=='rail'}
    def derivative(curve,t):
        a,b,m,n=curve
        return (6*t*t-6*t)*a+(3*t*t-4*t+1)*m+(-6*t*t+6*t)*b+(3*t*t-2*t)*n
    for v,row in V.items():
        sides=[(h,b) for h,b in row['ports'] if h in by_rail]
        if len(sides)!=2 or sides[0][1]==sides[1][1]:continue
        h0,h1=sides[0][0],sides[1][0]
        if h0 not in wood_curves and h1 not in wood_curves:continue
        def outward(h):
            r=by_rail[h];q=wood_curves.get(h,native_rail_curves.get(h))
            return unit(q[2] if r['X']==v else -q[3])
        u0,u1=outward(h0),outward(h1)
        if np.dot(u0,-u1)>.999999:continue
        # Preserve a short/straight approach; absorb the heading change over
        # the longer owner span instead of squeezing it into a 4 m stub.
        q0=wood_curves.get(h0,native_rail_curves.get(h0));q1=wood_curves.get(h1,native_rail_curves.get(h1))
        l0=np.linalg.norm(q0[1]-q0[0]);l1=np.linalg.norm(q1[1]-q1[0])
        if by_rail[h0]['flags'] & 0x20 and not by_rail[h1]['flags'] & 0x20:shared=u0
        elif by_rail[h1]['flags'] & 0x20 and not by_rail[h0]['flags'] & 0x20:shared=-u1
        else:shared=unit(u0-u1) if h0 in physical_rails or h1 in physical_rails else (u0 if l0<l1 else -u1)
        for h,desired in ((h0,shared),(h1,-shared)):
            r=by_rail[h];q=wood_curves.get(h,native_rail_curves.get(h));L=np.linalg.norm(q[1]-q[0])
            width=min(.4,40/max(L,1e-9));at_start=r['X']==v
            speed=np.linalg.norm(q[2] if at_start else q[3])
            tangent=desired*speed*(1 if at_start else -1)
            if h0 in physical_rails or h1 in physical_rails:
                # A physical bridge is a complete cubic. Local easing patches
                # introduce artificial curvature reversals inside one deck.
                # Refit endpoint controls across its full authored interval.
                # Source layout guides retain bounded fits for session bases.
                full_owner_controls[(h,at_start)] = tangent
            else:
                endpoint_transitions[(h,at_start)]=(width,tangent)
    for (h,at_start),tangent in full_owner_controls.items():
        curves = wood_curves if h in wood_curves else native_rail_curves
        q=list(curves[h]); q[2 if at_start else 3]=tangent; curves[h]=tuple(q)
    # The physical deck and its carried lanes must bend together. Transfer
    # lane endpoint controls to the explicitly bound owner, averaging its
    # lanes instead of moving rails off a straight rendered bridge.
    owner_transitions=defaultdict(list)
    for match in bridge_matches:
        h,owner=match['rail'],match['bridge']
        if h not in wood_curves:continue
        q,bq=wood_curves[h],bridge_curves[owner]
        reverse=np.linalg.norm(q[0]-bq[1])<np.linalg.norm(q[0]-bq[0])
        for at_start in (True,False):
            if (h,at_start) in full_owner_controls:
                tangent=full_owner_controls[(h,at_start)]
                key=(owner,not at_start if reverse else at_start)
                owner_transitions[key].append(unit(tangent)*(-1 if reverse else 1))
            elif (h,at_start) in endpoint_transitions:
                _,tangent=endpoint_transitions[(h,at_start)]
                owner_transitions[(owner,not at_start if reverse else at_start)].append(unit(tangent)*(-1 if reverse else 1))
    for (owner,at_start),directions in owner_transitions.items():
        q=bridge_curves[owner];L=np.linalg.norm(q[1]-q[0]);speed=np.linalg.norm(q[2] if at_start else q[3])
        tangent=unit(np.mean(directions,axis=0))*speed
        if not BRIDGE_SOURCE_CONFIGS[(by_b[owner]['kc'],by_b[owner]['ku'])]['surfaceGuide']:
            q=list(q);q[2 if at_start else 3]=tangent;bridge_curves[owner]=tuple(q)
        else:
            endpoint_transitions[(owner,at_start)]=(min(.4,40/max(L,1e-9)),tangent)
    def rail_point(h,curve,t):
        # Convert transition data into the curve's A-to-B parameter direction.
        original=wood_curves.get(h,bridge_curves.get(h,native_rail_curves.get(h)))
        reverse=np.linalg.norm(curve[0]-original[0])>.01
        source_t=1-t if reverse else t
        for at_start in (True,False):
            patch=endpoint_transitions.get((h,at_start))
            if patch is None:continue
            width,tangent=patch
            if at_start and source_t<width:
                return hermite(original[0],hermite(*original,width),tangent*width,derivative(original,width)*width,source_t/width)
            if not at_start and source_t>1-width:
                return hermite(hermite(*original,1-width),original[1],derivative(original,1-width)*width,tangent*width,(source_t-(1-width))/width)
        return hermite(*curve,t)

    # ---- per-class bins with PER-LINK style -----------------------------
    outputs = {}
    export_paths = {}
    export_lengths = {}
    cls_style_len = {c: defaultdict(float) for c in list(CLASSES) + ["other"]}
    cls_style_links = {c: Counter() for c in list(CLASSES) + ["other"]}
    for cls in list(CLASSES) + ["other"]:
        elist = [(e["h"], e["a"], e["b"]) for e in edges.values()
                 if e["cls"] == cls]
        edge_style = defaultdict(list)
        for h, a, b in elist:
            edge_style[(min(a, b), max(a, b))].append(
                (h, edges[h]["style"]))
        keys = [(a, b) for _, a, b in elist]
        vertices = []
        vkey = {}
        edge_set = set()
        chain_list = []
        chain_id = 0
        for ch in chains(keys, pos if cls != 'rail' else None):
            chain_id += 1
            w = defaultdict(float)
            for a, b in zip(ch, ch[1:]):
                for h, k in edge_style.get((min(a, b), max(a, b)), []):
                    w[k] += math.dist(pos[a], pos[b])
            maj = max(w, key=lambda k: w[k]) if w else (0, 0)
            P3 = np.array([(pos[s][0], pos[s][2], -pos[s][1])
                           for s in ch], float)
            T3 = cr_tangents(P3)
            # A 5 cm proximity bucket snapped distinct native fence/road
            # anchors together. Only numerical duplicates may share a vertex,
            # for every source class; asset identity remains per record.
            weld_step = 1e-5
            if cls == 'rail':
                T3 = chord_derivatives(P3)
            pts = []
            link_ranges = []
            prev_kuid = None
            for i in range(len(ch) - 1):
                key = (min(ch[i], ch[i + 1]), max(ch[i], ch[i + 1]))
                cands = edge_style.get(key, [])
                kuid = cands[0][1] if cands else maj
                bridge_link = kuid in BRIDGE_RAIL
                if i == 0:
                    kk0 = (round(P3[0][0] / weld_step), round(P3[0][1] / weld_step),
                           round(P3[0][2] / weld_step))
                    # a chain start may weld onto a vertex another chain
                    # already claimed with a different style (h238 ends at
                    # knot 374, h230's chain starts there) - the starting
                    # link still needs its own endpoint vertex
                    if kk0 in vkey and vertices[vkey[kk0]][1] != kuid:
                        pts.append((tuple(P3[0]), kuid, True))
                    else:
                        pts.append((tuple(P3[0]), kuid, bridge_link))
                elif kuid != prev_kuid or bridge_link:
                    # REPORT 45: the welded point at a link boundary carries
                    # the PREVIOUS segment's kuid, so the next link loses its
                    # own start vertex (h230: nearest -1:17 vertex 4.86 m from
                    # the authored knot). Emit a duplicate boundary vertex for
                    # the link that starts there so both links' runs touch
                    # their authored knots; the zero-length seam edge is not
                    # written (the union weld joins the pair by position).
                    pts.append((tuple(P3[i]), kuid, True))
                prev_kuid = kuid
                link_start = len(pts) - 1
                if cls == 'rail':
                    handle=cands[0][0]
                    curve=bridge_curves.get(handle,wood_curves.get(handle))
                    if curve is not None:
                        if np.linalg.norm(curve[0]-P3[i])>0.01:
                            curve=(curve[1],curve[0],-curve[3],-curve[2])
                    else:
                        curve=native_rail_curves[handle]
                        if np.linalg.norm(curve[0]-P3[i])>0.01:
                            curve=(curve[1],curve[0],-curve[3],-curve[2])
                    L=float(np.linalg.norm(curve[1]-curve[0]))
                    n=max(2,int(math.ceil(L)))  # 1 m rail/deck samples
                    seg=[]
                    ha,hb=surface(P3[i][0],P3[i][2]),surface(P3[i+1][0],P3[i+1][2])
                    ga=0 if ha is None else max(0,min(0.25,P3[i][1]-ha))
                    gb=0 if hb is None else max(0,min(0.25,P3[i+1][1]-hb))
                    surface_rail=(ha is not None and hb is not None and
                                  P3[i][1]-ha >= -0.05 and P3[i+1][1]-hb >= -0.05)
                    max_lift=0.0
                    for j in range(1,n+1):
                        t=j/n; p=rail_point(handle,curve,t)
                        # Record shallow intersections for terrain fitting.
                        # Elevated wood rails and bridge structures retain
                        # their authored deck heights. Native ends are exact.
                        if handle not in wood_curves and not bridge_link and surface_rail and j<n:
                            h=surface(float(p[0]),float(p[2]))
                            if h is not None:
                                floor=h+ga*(1-t)+gb*t
                                lift=max(0,floor-p[1]);max_lift=max(max_lift,lift)
                                # Rail stays on its authored cubic. The runtime
                                # fits shallow terrain to its bed, rather than
                                # pushing every metre of track up independently.
                        seg.append(tuple(p))
                    if max_lift>0.001:
                        ground_adjustments.append({'handle':handle,'maxLiftM':max_lift})
                else:
                    handle=cands[0][0]
                    if handle in native_rail_curves:
                        curve=native_rail_curves[handle]
                        if np.linalg.norm(curve[0]-P3[i])>0.01:
                            curve=(curve[1],curve[0],-curve[3],-curve[2])
                        n=max(2,int(math.ceil(float(np.linalg.norm(curve[1]-curve[0])))))
                        seg=[tuple(hermite(*curve,j/n)) for j in range(1,n+1)]
                    else:
                        # Native rBkt controls remain unproved, including road
                        # bridges. Preserve the existing fallback and label it.
                        seg=tess_seg_clamped(P3[i],P3[i+1],T3[i],T3[i+1],
                                             ch[i],ch[i+1],f'{cls}/{chain_id}')
                for p in seg:
                    pts.append((p, kuid, bridge_link))
                for handle, _ in cands:
                    link_ranges.append((handle, link_start, len(pts) - 1))
                # ledger: links whose own kuid differs from chain majority
                if cands:
                    for h, k in cands:
                        if k != maj:
                            aa, bb = edges[h]["a"], edges[h]["b"]
                            ledger.append({
                                "kind": "mixed-chain",
                                "chain": chain_id, "cls": cls, "ser": h,
                                "style": "%d:%d" % (k[1], k[0]),
                                "chainMajority": "%d:%d" % (maj[1], maj[0]),
                                "knots": [aa, bb],
                                "worldMid": [
                                    round((pos[aa][0] + pos[bb][0]) / 2, 1),
                                    round((pos[aa][1] + pos[bb][1]) / 2, 1)],
                                "lengthM": round(edges[h]["w"], 2),
                                "note": "rendered with chain-majority asset "
                                        "in struct21"})
            idxs = []
            for p, kuid, dup in pts:
                kk = (round(p[0] / weld_step), round(p[1] / weld_step),
                      round(p[2] / weld_step))
                if dup:
                    vertices.append((p, kuid))
                    idxs.append(len(vertices) - 1)
                    continue
                if kk not in vkey:
                    vkey[kk] = len(vertices)
                    vertices.append((p, kuid))
                if vertices[vkey[kk]][1] != kuid:
                    vertices.append((p, kuid))
                    idxs.append(len(vertices)-1)
                else:
                    idxs.append(vkey[kk])
            chain_list.append((maj, idxs))
            for handle, lo, hi in link_ranges:
                export_paths[handle] = idxs[lo:hi + 1]
            for x, y in zip(idxs, idxs[1:]):
                if x == y:
                    continue
                if float(np.linalg.norm(np.array(vertices[x][0]) -
                                        np.array(vertices[y][0]))) < 1e-4:
                    continue
                edge_set.add((min(x, y), max(x, y)))
        # Bridge meshes have an authored lateral origin (single-track decks
        # occupy local X=0..5). Keep their own X->Y direction in contiguous
        # ranges, independently of the arbitrary graph-chain traversal.
        remap = list(range(len(vertices)))
        for h, _, _ in elist:
            if edges[h]["style"] not in BRIDGE_RAIL:
                continue
            ids = export_paths[h]
            assert all(ids[i+1] == ids[i]+1 for i in range(len(ids)-1)), ids
            r = by_b[h]
            raw = pos[r["X"]]
            native_start = (raw[0], raw[2], -raw[1])
            if math.dist(vertices[ids[0]][0], native_start) > 0.01:
                assert math.dist(vertices[ids[-1]][0], native_start) < 0.01
                for old, new in zip(ids, reversed(ids)):
                    remap[old] = new
        oriented = list(vertices)
        for old, new in enumerate(remap):
            oriented[new] = vertices[old]
        vertices = oriented
        edge_set = {(min(remap[a],remap[b]),max(remap[a],remap[b]))
                    for a,b in edge_set}
        for h, _, _ in elist:
            export_paths[h] = [remap[v] for v in export_paths[h]]
            if edges[h]["style"] in BRIDGE_RAIL:
                export_paths[h].sort()
            ids = export_paths[h]
            export_lengths[h] = sum(math.dist(vertices[a][0],vertices[b][0])
                                    for a,b in zip(ids,ids[1:]))
        total = sum(float(np.linalg.norm(np.array(vertices[a][0]) -
                                         np.array(vertices[b][0])))
                    for a, b in edge_set)
        junctions = set()
        if vertices:
            vpos2 = np.array([(v[0][0], -v[0][2]) for v in vertices])
            deg_cls = Counter()
            for a, b in keys:
                deg_cls[a] += 1
                deg_cls[b] += 1
            for s, degn in deg_cls.items():
                if degn < 3:
                    continue
                gp = np.array(pos[s][:2])
                dd = np.sqrt(((vpos2 - gp) ** 2).sum(1))
                i = int(dd.argmin())
                if dd[i] <= 40.0:
                    junctions.add(i)
        vkuid = [vertices[i][1] for i in range(len(vertices))]
        for i in range(len(vertices)):
            cls_style_len[cls][vkuid[i]] += 1
        runs = []
        st = 0
        for i in range(1, len(vkuid) + 1):
            if i == len(vkuid) or vkuid[i] != vkuid[st]:
                runs.append((st, i - st, vkuid[st]))
                st = i
        fname = FNAME[cls]
        write_tltr(os.path.join(OUT, "%s.bin" % fname), vertices, edge_set,
                   junctions)
        write_hlst(os.path.join(OUT, "%s_styles.bin" % fname), runs)
        outputs[cls] = {
            "chains": len(chain_list), "vertices": len(vertices),
            "edges": len(edge_set), "junctions": len(junctions),
            "lengthM": round(total, 1), "styleRuns": len(runs),
            "linkEdges": len(elist)}
        print("%-6s chains %3d verts %5d edges %5d junc %2d len %8.1f m runs %d"
              % (cls, len(chain_list), len(vertices), len(edge_set),
                 len(junctions), total, len(runs)))

    # Authored bridge links, not a nearest-rail guess or terrain-trimmed span.
    terrain_h = load_terrain()
    dd = open(os.path.join(OUT, "track.bin"), "rb").read()
    nv = struct.unpack_from("<I", dd, 8)[0]
    Vr = np.frombuffer(dd, dtype="<f4", count=nv * 3, offset=12).reshape(-1, 3)
    bridge_cards, spans = [], []
    for br in B:
        kuid = (br["kc"], br["ku"])
        e = edges[br["ser"]]
        ids = export_paths[br["ser"]]
        card = {"ser": br["ser"], "style": "%d:%d" % (br["ku"], br["kc"]),
                "cls": e["cls"], "liveKnots": [e["a"], e["b"]],
                "lengthM": round(e["w"], 2), "status": "authored-path"}
        bridge_cards.append(card)
        if kuid in ROAD_BRIDGES:
            card["note"] = "road bridge rendered from its own road style path"
            continue
        if kuid not in BRIDGE_RAIL:
            # Class unproved: the carried-track asset is absent, so the bridge
            # keeps its authored record and its own style path but is not
            # given a rail span, deck ownership or a rail/road class claim.
            card["note"] = "bridge class unproved; rendered from its own style path"
            card["unproved"] = True
            continue
        assert kuid in BRIDGE_RAIL, br
        assert all(ids[i + 1] == ids[i] + 1 for i in range(len(ids) - 1)), ids
        length = sum(float(np.linalg.norm(Vr[a] - Vr[b])) for a,b in zip(ids,ids[1:]))
        ground = [terrain_h(float(Vr[i][0]), float(Vr[i][2])) or 0.0 for i in ids]
        spans.append({"startVertex": ids[0], "vertexCount": len(ids),
            "kind": int(kuid in STEEL), "kuid": kuid, "lengthM": length,
            "railZstart": float(Vr[ids[0]][1]), "railZend": float(Vr[ids[-1]][1]),
            "terrainZstart": ground[0], "terrainZend": ground[-1],
            "contiguous": True, "steelCapped": False,
            "maxDrop": max(float(Vr[i][1])-h for i,h in zip(ids,ground)),
            "bridgeSer": br["ser"]})
    with open(os.path.join(OUT, "bridges2.bin"), "wb") as f:
        f.write(b"TLB2" + struct.pack("<II", 1, len(spans)))
        for s in spans:
            f.write(struct.pack("<II", s["startVertex"], s["vertexCount"]))
            f.write(struct.pack("<IIi5f", s["kind"], s["kuid"][0], s["kuid"][1],
                s["railZstart"], s["railZend"], s["terrainZstart"],
                s["terrainZend"], s["lengthM"]))
    print("bridges2.bin: %d full authored rail bridge spans" % len(spans))

    import hashlib
    links = []
    for r in T + B:
        e = edges[r["ser"]]
        def world(v):
            x,z,y = pos[v]
            return [x,y,-z]
        links.append({"handle": r["ser"], "kind": e["src"], "class_": e["cls"],
            "kuid": "%d:%d" % (r["ku"],r["kc"]), "zflags": r["flags"],
            "knotA": r["X"], "knotB": r["Y"],
            "a": world(r["X"]), "b": world(r["Y"]),
            "lengthM": export_lengths[r["ser"]], "chordLengthM": e["w"],
            "record_off": r["off"]})
    json.dump({"format": "TLK1", "source": "mapfile.trk",
        "source_sha256_16": hashlib.sha256(d).hexdigest()[:16].upper(),
        "generated": "report52-prefix-identities", "count": len(links),
        "unbound": [], "links": sorted(links,key=lambda r:r["handle"])},
        open(os.path.join(OUT,"link_handles.json"),"w"), indent=1)
    json.dump({'model':'ordinary source-port Hermite; physical bridge full-span C1 fits; source layout guide bounded transitions; terrain fitted to authored rail',
               'terrainFit':'shallow-rail-bed/1',
               'fullOwnerRefits':[{'handle':h,'atStart':start,'tangent':d.tolist(),'nativeParity':'unproved'} for (h,start),d in full_owner_controls.items()],
               'endpointTransitions':[{'handle':h,'atStart':start,'parameterWidth':w,'tangent':d.tolist()} for (h,start),(w,d) in endpoint_transitions.items()],
               'controls':{str(r['ser']):{'controlRule':('deck' if r['ser'] in wood_curves else 'unresolved' if r in B else 'port'),
                          'nativeControlMaxAngleDeg':None,
                          'nativeComparison':'round61 fixtures bound tSkt unit controls to 0.030 degrees; no per-handle probe in exporter',
                          'points':[p.tolist() for p in (wood_curves.get(r['ser']) or bridge_curves.get(r['ser']) or native_rail_curves.get(r['ser']))] if (r['ser'] in wood_curves or r['ser'] in bridge_curves or r['ser'] in native_rail_curves) else None}
                           for r in T+B},
               'straightenedHandles':straightened,
               'bridgeMatches':bridge_matches,'groundAdjustments':ground_adjustments,
               'paths':{str(h):ids for h,ids in export_paths.items()}},
              open(os.path.join(OUT,'curve_geometry.json'),'w'),indent=1)

    # ---- ledger + audit --------------------------------------------------
    for e in ledger:
        if e["kind"] == "mixed-chain":
            e["oldClass"] = STYLE_CLASS.get(
                (int(e["chainMajority"].split(":")[1]),
                 int(e["chainMajority"].split(":")[0])), "?")
            e["newClass"] = STYLE_CLASS.get(
                (int(e["style"].split(":")[1]),
                 int(e["style"].split(":")[0])), "?")
    mixed = [e for e in ledger if e["kind"] == "mixed-chain"]
    print("mismatch ledger: %d mixed-chain links (%.1f m), %d corrupt binds"
          % (len(mixed), sum(e["lengthM"] for e in mixed),
             len(ledger) - len(mixed)))
    json.dump(ledger, open(os.path.join(OUT, "mismatch_ledger.json"), "w"),
              indent=1)
    json.dump(CLAMP_AUDIT,
              open(os.path.join(OUT, "tangent_clamp.json"), "w"), indent=1)
    print("tangent clamp: %d segment ends clamped (of %d list entries)"
          % (sum(int(a["t0_clamped"]) + int(a["t1_clamped"])
                 for a in CLAMP_AUDIT), len(CLAMP_AUDIT)))
    audit = {
        "model": "prefix object IDs; %d exact endpoint/carrier pairs; per-link styles; full authored bridges" % (len(T) + len(B)),
        "knots": len(V), "tSkt": len(T), "rBkt": len(B),
        "handleValues": len(values), "nonPairHandles": len(odd),
        "tSktUnbound": t_unbound, "rBktUnbound": b_unbound,
        "valuesWithoutRecord": vals_norec,
        "outputs": outputs,
        "styleLenVerts": {c: {"%d:%d" % (k[1], k[0]): v
                              for k, v in cls_style_len[c].items()}
                          for c in cls_style_len},
        "bridges": bridge_cards,
        "spans": spans,
    }
    json.dump(audit, open(os.path.join(OUT, "build22_audit.json"), "w",
                          encoding="utf-8"), indent=1)
    json.dump(bridge_cards, open(os.path.join(OUT, "bridges22_context.json"),
                                 "w", encoding="utf-8"), indent=1)
    print("wrote bins + mismatch_ledger.json + build22_audit.json")
    return 0


if __name__ == "__main__":
    sys.exit(main())
