using System.Security.Cryptography;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TerrainIntegration;

namespace TrainzLab.Engine;

public sealed record UserTerrainHeightChange93(int SectorX,int SectorY,int PaddedX,int PaddedY,uint OriginalBits,uint CurrentBits);

/// <summary>Replay genuine padded native height fields with the original codec.
/// No changed material/water/board/unknown bytes or inconsistent peer is admitted.</summary>
public sealed class UserTerrainHeightProof93
{
    private readonly byte[] original,current,track;
    private readonly UserTerrainHeightChange93[] changes;
    public string OriginalGroundSha256 {get;}
    public string CurrentGroundSha256 {get;}
    public string OriginalTrackSha256 {get;}
    public IReadOnlyList<UserTerrainHeightChange93> Changes=>Array.AsReadOnly(changes);
    public UserTerrainHeightProof93(byte[] originalGround,byte[] currentGround,byte[] actualUnchangedTrack)
    {
        if(originalGround.Length>128*1024*1024||currentGround.Length>128*1024*1024)throw new InvalidDataException("Bounded native height payload exceeded.");
        var old=new SurveyorNativeGround(originalGround);var next=new SurveyorNativeGround(currentGround);var replay=new SurveyorNativeGround(originalGround);
        if(!old.Sections.Select(s=>(s.X,s.Y)).SequenceEqual(next.Sections.Select(s=>(s.X,s.Y))))throw new NotSupportedException("Height conversion cannot add/drop/reorder native boards.");
        var edited=new List<UserTerrainHeightChange93>();var coordinates=new Dictionary<(long X,long Y),uint>();
        foreach(var section in old.Sections)for(int y=0;y<76;y++)for(int x=0;x<76;x++)
        {
            uint before=old.VertexAt(section.X,section.Y,x,y).HeightBits,after=next.VertexAt(section.X,section.Y,x,y).HeightBits;
            if(before==after)continue;
            var point=((long)section.X*72+x-2,(long)section.Y*72+y-2);
            if(coordinates.TryGetValue(point,out uint peer)&&peer!=after)throw new InvalidDataException("Changed native padded peers disagree.");
            coordinates[point]=after;replay.SetHeight(section.X,section.Y,x,y,BitConverter.UInt32BitsToSingle(after));edited.Add(new(section.X,section.Y,x,y,before,after));
        }
        if(edited.Count==0||!replay.Encode().AsSpan().SequenceEqual(currentGround))throw new NotSupportedException("Native GND is not an exact nonempty height-only replay; water/material/opaque changes remain unconverted.");
        foreach(var pair in coordinates)foreach(var section in next.Sections)
        {
            long x=pair.Key.X-(long)section.X*72+2,y=pair.Key.Y-(long)section.Y*72+2;
            if(x>=0&&x<76&&y>=0&&y<76&&next.VertexAt(section.X,section.Y,(int)x,(int)y).HeightBits!=pair.Value)
                throw new InvalidDataException("A native padded peer was left at an inconsistent old height.");
        }
        original=(byte[])originalGround.Clone();current=(byte[])currentGround.Clone();track=(byte[])actualUnchangedTrack.Clone();changes=edited.ToArray();
        OriginalGroundSha256=Hash(original);CurrentGroundSha256=Hash(current);OriginalTrackSha256=Hash(track);
    }
    public SurveyorTerrainSnapshot BuildActualSurface(TerrainData actualPinnedOriginalTerrain)
    {
        var source=new SurveyorTerrainSurface(new SurveyorNativeGround(original),actualPinnedOriginalTerrain,OriginalGroundSha256,SurveyorTerrainSurface.TerrainHash(actualPinnedOriginalTerrain));
        var snapshot=source.Build(new SurveyorNativeGround(current));
        if(snapshot.OriginalGndSha256!=OriginalGroundSha256||snapshot.CurrentGndSha256!=CurrentGroundSha256)throw new InvalidDataException("Existing terrain surface consumer returned another native source cohort.");
        return snapshot;
    }
    public SurveyorNativeGround CurrentNative()=>new(current);
    public void RequireNative(IReadOnlyDictionary<string,byte[]> files)
    {if(!files.TryGetValue("route/mapfile.gnd",out var gnd)||!gnd.AsSpan().SequenceEqual(current)||!files.TryGetValue("route/mapfile.trk",out var trk)||!trk.AsSpan().SequenceEqual(track))throw new InvalidDataException("Terrain height proof differs from actual native GND/TRK.");}
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
