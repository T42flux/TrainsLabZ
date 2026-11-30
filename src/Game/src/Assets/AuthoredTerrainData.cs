using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public sealed record AuthoredTerrainGrid(uint Sector,IReadOnlyList<float> Heights,NativeTerrainBoard Board);

/// <summary>Exact padded source heights, separate from the rendered 73x73
/// terrain export. Data availability is not native loaded-board admission.</summary>
public sealed class AuthoredTerrainData
{
    public string Sha256 { get; }
    public string SourceSha256 { get; }
    public string RouteSha256 { get; }
    public IReadOnlyDictionary<uint,AuthoredTerrainGrid> Grids { get; }
    private AuthoredTerrainData(string hash,string source,string route,IReadOnlyDictionary<uint,AuthoredTerrainGrid> grids)
    {Sha256=hash;SourceSha256=source;RouteSha256=route;Grids=grids;}

    internal AuthoredTerrainData WithEditorRoute98(string wireSha256, string routeSha256)
        => new(wireSha256, SourceSha256, routeSha256, Grids);

    public static AuthoredTerrainData? LoadOptional(string directory,AuthoredRouteData? route)
    {
        string path=Path.Combine(directory,"authored_terrain.json");if(!File.Exists(path))return null;
        using var doc=JsonDocument.Parse(File.ReadAllBytes(path));var row=doc.RootElement;
        if(route is null||row.GetProperty("version").GetInt32()!=1||row.GetProperty("file").GetString()!="authored_terrain.bin")
            throw new InvalidDataException("Unsupported or unbound authored terrain descriptor.");
        using var coverage=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"import_coverage.json")));
        string source=coverage.RootElement.GetProperty("sourceHashes").GetProperty("mapfile.gnd").GetString()!;
        if(!string.Equals(source,row.GetProperty("sourceSha256").GetString(),StringComparison.OrdinalIgnoreCase)||
            !string.Equals(route.Sha256,row.GetProperty("routeSha256").GetString(),StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Authored terrain source/export fingerprint mismatch.");
        var data=Read(File.ReadAllBytes(Path.Combine(directory,"authored_terrain.bin")),row.GetProperty("sha256").GetString()!,source,route.Sha256);
        if(data.Grids.Count!=row.GetProperty("boards").GetInt32())throw new InvalidDataException("Authored terrain board count mismatch.");
        return data;
    }

    public static AuthoredTerrainData Read(byte[] bytes,string expectedHash,string sourceHash,string routeHash)
    {
        string hash=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if(!string.Equals(hash,expectedHash,StringComparison.OrdinalIgnoreCase)||bytes.Length<76||!bytes.AsSpan(0,4).SequenceEqual("NTH1"u8))
            throw new InvalidDataException("Invalid authored terrain fingerprint/header.");
        uint U(int offset)=>BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset,4));
        string source=Convert.ToHexString(bytes.AsSpan(8,32)).ToLowerInvariant(),route=Convert.ToHexString(bytes.AsSpan(40,32)).ToLowerInvariant();
        uint count=U(72);const int stride=4+5776*4;
        if(U(4)!=1||count==0||count>4096||(long)76+count*stride!=bytes.Length||
            !string.Equals(source,sourceHash,StringComparison.OrdinalIgnoreCase)||!string.Equals(route,routeHash,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Unsupported terrain version/count/source binding.");
        var grids=new Dictionary<uint,AuthoredTerrainGrid>();
        for(int i=0;i<count;i++)
        {
            int offset=76+i*stride;uint sector=U(offset);var heights=new float[5776];
            for(int j=0;j<heights.Length;j++)
            {heights[j]=BitConverter.UInt32BitsToSingle(U(offset+4+j*4));if(!float.IsFinite(heights[j]))throw new InvalidDataException("Nonfinite source terrain height.");}
            if(!grids.TryAdd(sector,new(sector,Array.AsReadOnly(heights),new(heights))))throw new InvalidDataException("Duplicate source terrain sector.");
        }
        return new(hash,source,route,grids.ToFrozenDictionary());
    }
}
