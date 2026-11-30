"""Use original 3D cap chords for Highland's enclosing LOD frame."""

from hashlib import sha256
import json
import struct

payload = patch_path.with_name("highland-trs22-cap-frames-r533.json").read_bytes()
if sha256(payload).hexdigest() != "e5687cc916b95f8e545941780b6e61012e919feaa513ed7767d8da349d9b6392":
    raise ValueError("Expected the exact Highland native cap-frame replay")
proof = json.loads(payload)
if proof["schema"] != "highland-trs22-cap-frames/1" or proof["sourceLink"] != 1142:
    raise ValueError("Cap frame evidence belongs to another native source")
previous, following = proof["placements"]
if previous["owner"] != "endcap-prev" or following["owner"] != "endcap-next":
    raise ValueError("Original Highland cap transform order differs")


def scalar(value):
    word, = struct.unpack("<I", struct.pack("<f", value))
    return f"BitConverter.UInt32BitsToSingle(0x{word:08x}u)"


def vector(values):
    return "new Vector3(" + ", ".join(map(scalar, values)) + ")"


constants = "\n".join(
    f"    private static readonly Vector3 {name} = {vector(row[field])};"
    for name, row, field in (("PreviousCapOrigin", previous, "endpoint"), ("PreviousCapTangent", previous, "tangent"),
                             ("NextCapOrigin", following, "endpoint"), ("NextCapTangent", following, "tangent")))
edit("HighlandProceduralTrackPlan98.cs",
    """    internal const string MeshReceipt = "1473913e327bdb88f0aaac56475ca5975e3b20e6b48cfcb6bae66e9e6d5394ec";""",
    """    internal const string MeshReceipt = "1473913e327bdb88f0aaac56475ca5975e3b20e6b48cfcb6bae66e9e6d5394ec";

    // Link 1142's sector-local saved endpoints and unit tangents from TRS22 0x1659470.
""" + constants + f"\n    private static readonly float NextCapSpan = {scalar(following['arcSpan'])};")
edit("HighlandProceduralTrackPlan98.cs",
    "            Vector3 a = Point(slice.First), b = Point(slice.Last);",
    "            Vector3 a = Point(slice.First, owner.Name), b = Point(slice.Last, owner.Name);")
edit("HighlandProceduralTrackPlan98.cs",
    """    private Vector3 Point(float arc)
    {
        var curve = _curve.Curve;
        float at = Math.Clamp(arc, 0f, curve.Length);
        Vector3 p = curve.PositionAt(at);
        if (arc != at) p += curve.PlanarTangentAt(at) * (arc - at);
        return new(p.X + (short)_curve.Sector * 720f, p.Z, -(p.Y + (short)(_curve.Sector >> 16) * 720f));
    }""",
    """    private Vector3 Point(float arc, string? capOwner = null)
    {
        var curve = _curve.Curve;
        float at = Math.Clamp(arc, 0f, curve.Length);
        Vector3 p;
        if (capOwner == "endcap-prev" && at == 0f)
            p = PreviousCapOrigin + PreviousCapTangent * arc;
        else if (capOwner == "endcap-next" && at == curve.Length)
            p = NextCapOrigin + NextCapTangent * (arc == at + NextCapSpan ? NextCapSpan : arc - at);
        else
        {
            p = curve.PositionAt(at);
            if (arc != at) p += curve.PlanarTangentAt(at) * (arc - at);
        }
        return new(p.X + (short)_curve.Sector * 720f, p.Z, -(p.Y + (short)(_curve.Sector >> 16) * 720f));
    }""")
