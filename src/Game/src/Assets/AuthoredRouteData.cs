using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public sealed record AuthoredRouteChild(uint Start, uint End, uint Link);
public sealed record AuthoredRouteLink(uint Id, uint Start, uint End, uint Flags,
    string Kind, string Kuid, int RecordOffset, IReadOnlyList<AuthoredRouteChild> Children,
    IReadOnlyList<byte>? BridgeLabel = null)
{
    public bool IsDetached98 => Kind == "tSkt" && Start == uint.MaxValue && End == uint.MaxValue;
}

/// <summary>Original prefix-identified mapfile.trk inputs. No fitted lengths,
/// native pointers, computed coefficients or captured generations are imported.</summary>
public sealed partial class AuthoredRouteData
{
    // build97-fix1: the empty original track file (no knots, no links) of a route before its first track.
    private static readonly byte[] EmptyTrk97f1=Convert.FromHexString("020000000500000002000000ffffffff10000000ebceedfe0500000002000000ffffffff0500000002000000ffffffff10000000ebceedfe0500000002000000ffffffff");
    internal static bool IsCanonicalEmptyTrack98(ReadOnlySpan<byte> bytes) => bytes.SequenceEqual(EmptyTrk97f1);
    private static AuthoredRouteData? _empty97f1;
    internal static AuthoredRouteData Empty97f1=>_empty97f1??=Read(EmptyTrk97f1,Convert.ToHexString(SHA256.HashData(EmptyTrk97f1)).ToLowerInvariant());
    public string Sha256 { get; }
    public IReadOnlyDictionary<uint, NativePortKnot> Knots { get; }
    public IReadOnlyDictionary<uint, AuthoredRouteLink> Links { get; }
    /// <summary>Complete TRK link membership, including detached carried rows.</summary>
    public IReadOnlyDictionary<uint, AuthoredRouteLink> SerializedLinks98 { get; }
    public IReadOnlyDictionary<uint, uint> CompositeParents { get; }

    private AuthoredRouteData(string hash, Dictionary<uint, NativePortKnot> knots,
        Dictionary<uint, AuthoredRouteLink> links, Dictionary<uint, uint> parents)
    {
        Sha256 = hash;
        Knots = knots.ToFrozenDictionary();
        SerializedLinks98 = links.ToFrozenDictionary();
        Links = links.Values.Any(link => link.IsDetached98)
            ? links.Values.Where(link => !link.IsDetached98).ToFrozenDictionary(link => link.Id)
            : SerializedLinks98;
        CompositeParents = parents.ToFrozenDictionary();
    }

    private AuthoredRouteData(string hash, IReadOnlyDictionary<uint, NativePortKnot> knots,
        AuthoredRouteData unchangedTopology)
    {
        Sha256 = hash;
        Knots = knots;
        Links = unchangedTopology.Links;
        SerializedLinks98 = unchangedTopology.SerializedLinks98;
        CompositeParents = unchangedTopology.CompositeParents;
    }

    internal AuthoredRouteData WithSurveyorKnotCoordinate98(string hash, uint knot, NativeSectorPoint point)
    {
        if (HighlandCurves98 is not null)
            throw new NotSupportedException("Highland v13/v7 edits require the original partition writer.");
        // The TRK owner proves that the old frame changed only in the one
        // coordinate. Links and parents are frozen; knot port/group lists and
        // composite children were wrapped read-only by the authored decoder.
        var knots = new Dictionary<uint,NativePortKnot>(Knots);
        knots[knot] = knots[knot] with { Point = point };
        return new(hash,knots.ToFrozenDictionary(),this);
    }

    public static AuthoredRouteData? LoadOptional(string directory)
    {
        string descriptor=Path.Combine(directory,"authored_route.json");
        if(!File.Exists(descriptor))return null; // Older immutable packages/prototypes.
        using var doc=JsonDocument.Parse(File.ReadAllBytes(descriptor));var row=doc.RootElement;
        if(row.GetProperty("version").GetInt32()!=1 || row.GetProperty("file").GetString()!="authored_route.trk")
            throw new InvalidDataException("Unsupported authored route descriptor.");
        var data=Read(File.ReadAllBytes(Path.Combine(directory,"authored_route.trk")),row.GetProperty("sha256").GetString()!);
        if(data.Knots.Count!=row.GetProperty("knots").GetInt32() || data.SerializedLinks98.Count!=row.GetProperty("links").GetInt32())
            throw new InvalidDataException("Authored route record count mismatch.");
        using var handles=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"link_handles.json")));
        if(!data.Sha256.StartsWith(handles.RootElement.GetProperty("source_sha256_16").GetString()!,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Authored route and application export have different source identities.");
        return data;
    }

    public static AuthoredRouteData Read(byte[] bytes,string expectedSha256)
    {
        string hash=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if(expectedSha256 is null || expectedSha256.Length!=64 || !string.Equals(hash,expectedSha256,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Authored route fingerprint mismatch.");
        if(bytes.AsSpan().StartsWith("HPT1"u8))return ReadHighlandPartitions98(bytes,hash);
        if(bytes.Length<20)throw new InvalidDataException("Truncated authored route.");
        uint U(int offset)=>BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset,4));
        float F(int offset)=>BitConverter.UInt32BitsToSingle(U(offset));
        var knots=new Dictionary<uint,NativePortKnot>();var links=new Dictionary<uint,AuthoredRouteLink>();
        int offset=16;
        while(offset+20<=bytes.Length)
        {
            string? kind=bytes.AsSpan(offset,4).SequenceEqual("xVkt"u8)?"xVkt":
                bytes.AsSpan(offset,4).SequenceEqual("tSkt"u8)?"tSkt":
                bytes.AsSpan(offset,4).SequenceEqual("rBkt"u8)?"rBkt":null;
            if(kind is null){offset++;continue;}
            long endLong=(long)offset+16+U(offset+12);
            // A v3 bridge can have a zero-byte label and zero lanes while
            // the constructor fits its existing neighbours. The count byte is
            // still present, and the exact extent is checked below.
            int minimum=kind=="xVkt"?56:kind=="tSkt"?40:50;
            if(endLong>bytes.Length-4 || endLong<offset+minimum)
                throw new InvalidDataException($"Invalid authored record extent at {offset}.");
            int end=(int)endLong;uint id=U(offset-4);
            if(id>int.MaxValue)throw new InvalidDataException("Unsupported authored identity.");
            if(kind=="xVkt")
            {
                var position=new Vector3(F(offset+24),F(offset+28),F(offset+32));
                if(!float.IsFinite(position.X)||!float.IsFinite(position.Y)||!float.IsFinite(position.Z))
                    throw new InvalidDataException("Nonfinite authored knot.");
                var ports=Enumerable.Range(0,4).Select(i=>U(offset+36+i*5)).ToArray();
                var groups=Enumerable.Range(0,4).Select(i=>bytes[offset+40+i*5]).ToArray();
                if(!knots.TryAdd(id,new(id,new(U(offset+20),position),Array.AsReadOnly(ports),Array.AsReadOnly(groups))))
                    throw new InvalidDataException("Duplicate authored knot identity.");
            }
            else
            {
                int start=offset+(kind=="tSkt"?20:24),flags=offset+(kind=="tSkt"?36:40);
                var children=new List<AuthoredRouteChild>();
                IReadOnlyList<byte>? label=null;
                if(kind=="rBkt")
                {
                    // 0x60e0c0 v3 -> 0x603498 v6 -> 0x8689f0 consumes a
                    // length-prefixed label before the byte-sized child count.
                    // Length zero consumes no label byte; length one in the
                    // other source routes is why a fixed +50 appeared to work.
                    if(U(offset+16)!=3||U(offset+20)!=6||end<offset+50)
                        throw new InvalidDataException("Unsupported bridge/base serialization version.");
                    uint labelLength=U(offset+45);long countPosition=(long)offset+49+labelLength;
                    if(labelLength>=0x10000||countPosition>=end)
                        throw new InvalidDataException("Invalid bridge label extent.");
                    int countOffset=(int)countPosition,count=bytes[countOffset];
                    if(countOffset+1+12*count!=end)throw new InvalidDataException("Invalid bridge child extent.");
                    label=Array.AsReadOnly(bytes.AsSpan(offset+49,(int)labelLength).ToArray());
                    for(int i=0;i<count;i++){int child=countOffset+1+12*i;children.Add(new(U(child),U(child+4),U(child+8)));}
                }
                string kuid=$"{unchecked((int)U(offset+8))}:{U(offset+4)}";
                if(!links.TryAdd(id,new(id,U(start),U(start+4),U(flags),kind,kuid,offset,children.AsReadOnly(),label)))
                    throw new InvalidDataException("Duplicate authored link identity.");
            }
            offset=end+4;
        }
        if(knots.Count==0!=(links.Count==0))throw new InvalidDataException("Empty authored route."); // build97-fix1: a new route starts with no track at all
        var parents=new Dictionary<uint,uint>();
        foreach(var link in links.Values)
        {
            if (link.IsDetached98)
            {
                if (U(link.RecordOffset + 16) != 6)
                    throw new InvalidDataException("Detached authored stretch has an unsupported version.");
            }
            else if (!knots.ContainsKey(link.Start) || !knots.ContainsKey(link.End))
                throw new InvalidDataException("Dangling authored endpoint.");

            foreach (var child in link.Children)
            {
                if (!links.TryGetValue(child.Link, out var own) || !parents.TryAdd(child.Link, link.Id))
                    throw new InvalidDataException("Invalid or duplicate composite child ownership.");
                // The populated Outback join retains the parent's ordered
                // anchor pair even when this carried stretch has no live ends.
                bool valid = own.IsDetached98
                    ? child.Start != child.End && knots.ContainsKey(child.Start) && knots.ContainsKey(child.End)
                    : (own.Start == child.Start && own.End == child.End) ||
                      (own.Start == child.End && own.End == child.Start);
                if (!valid)
                    throw new InvalidDataException("Invalid composite child endpoints.");
            }
        }
        foreach (var link in links.Values)
            if (link.IsDetached98 && !parents.ContainsKey(link.Id))
                throw new InvalidDataException("Detached authored stretch has no composite owner.");
        foreach(var knot in knots.Values)
        {
            var occupied=new HashSet<uint>();
            foreach(uint handle in knot.Handles.Where(h=>h!=uint.MaxValue))
                if(!links.TryGetValue(handle,out var link)||(link.Start!=knot.Id&&link.End!=knot.Id)||!occupied.Add(handle))
                    throw new InvalidDataException("Dangling, unrelated or duplicate authored port.");
        }
        return new(hash,knots,links,parents);
    }

    public void ValidateSeed(AuthoredVehicleSeed seed)
    {
        seed.Validate();
        if(!Links.ContainsKey(seed.Handle)||!Links.ContainsKey(seed.ResolvedHandle))
            throw new InvalidDataException("Authored vehicle references another route's handle domain.");
    }
}
