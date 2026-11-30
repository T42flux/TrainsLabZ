using System.Security.Cryptography;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

public sealed record UserTrackKnotMove93(uint Id,SurveyorNativeCoordinate Before,SurveyorNativeCoordinate After);

/// <summary>First exact TRK domain: existing source knots moved with the real
/// native codec. Every link/port/group/KUID/flag/ID/opaque byte stays intact.</summary>
public sealed class UserTrackKnotProof93
{
    private readonly byte[] original,current,ground;
    private readonly UserTrackKnotMove93[] moves;
    public string OriginalSha256 {get;}
    public string CurrentSha256 {get;}
    public string GroundSha256 {get;}
    public AuthoredRouteData OriginalRoute {get;}
    public AuthoredRouteData CurrentRoute {get;}
    public IReadOnlyList<UserTrackKnotMove93> Moves=>Array.AsReadOnly(moves);
    public UserTrackKnotProof93(byte[] before,byte[] after,byte[] unchangedGround)
    {
        if(before.Length>128*1024*1024||after.Length>128*1024*1024)throw new InvalidDataException("Bounded user TRK exceeded.");
        var old=new SurveyorNativeTrack(before);var next=new SurveyorNativeTrack(after);var replay=new SurveyorNativeTrack(before);
        if(!old.RawLinks.Select(r=>(r.Id,r.Tag,r.Asset)).SequenceEqual(next.RawLinks.Select(r=>(r.Id,r.Tag,r.Asset)))||
            !old.RawKnots.Select(r=>(r.Id,r.Tag,r.Asset)).SequenceEqual(next.RawKnots.Select(r=>(r.Id,r.Tag,r.Asset))))
            throw new NotSupportedException("Existing-knot track conversion cannot create/delete/reorder/change resource identities.");
        var boards=new SurveyorNativeGround(unchangedGround).Sections.Select(s=>(s.X,s.Y)).ToHashSet();var changes=new List<UserTrackKnotMove93>();
        foreach(var row in old.RawKnots)
        {
            var a=old.ReadKnot(row.Id);var b=next.ReadKnot(row.Id);
            if(a.Position==b.Position)continue;
            var normalized=NativeTerrainProjection.Normalize(unchecked((uint)(ushort)b.Position.SectorX|((uint)(ushort)b.Position.SectorY<<16)),new(b.Position.X,b.Position.Y,b.Position.Z));
            if(!boards.Contains(((int)(short)normalized.Sector,(int)(short)(normalized.Sector>>16))))throw new NotSupportedException("Moved source knot is outside actual original loaded ground boards.");
            replay.SetKnotPosition(row.Id,b.Position);changes.Add(new(row.Id,a.Position,b.Position));
        }
        if(changes.Count==0||!replay.Encode().AsSpan().SequenceEqual(after))throw new NotSupportedException("TRK is not an exact nonempty existing-knot move replay; link shape flags/connectivity/opaque edits were not discarded.");
        original=(byte[])before.Clone();current=(byte[])after.Clone();ground=(byte[])unchangedGround.Clone();moves=changes.ToArray();
        OriginalSha256=Hash(original);CurrentSha256=Hash(current);GroundSha256=Hash(ground);
        OriginalRoute=AuthoredRouteData.Read(original,OriginalSha256);CurrentRoute=AuthoredRouteData.Read(current,CurrentSha256);
        if(OriginalRoute.SerializedLinks98.Count!=old.RawLinks.Count||CurrentRoute.SerializedLinks98.Count!=next.RawLinks.Count||OriginalRoute.Knots.Count!=old.RawKnots.Count||CurrentRoute.Knots.Count!=next.RawKnots.Count)
            throw new NotSupportedException("An opaque native route class cannot be omitted by the actual route decoder.");
    }
    public byte[] OriginalBytes()=>(byte[])original.Clone();
    public byte[] CurrentBytes()=>(byte[])current.Clone();
    public SurveyorNativeGround Ground()=>new(ground);
    public void RequireNative(IReadOnlyDictionary<string,byte[]> files)
    {if(!files.TryGetValue("route/mapfile.trk",out var trk)||!trk.AsSpan().SequenceEqual(current)||!files.TryGetValue("route/mapfile.gnd",out var gnd)||!gnd.AsSpan().SequenceEqual(ground))throw new InvalidDataException("Track source proof differs from actual saved TRK/GND bytes.");}
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
