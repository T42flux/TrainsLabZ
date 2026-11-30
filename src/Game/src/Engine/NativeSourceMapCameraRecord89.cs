using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Resolve a scripted object's genuine OBS record through the source
/// builder's exact serialized placement projection, never its filtered VM ordinal.</summary>
public static class NativeSourceMapCameraRecord89
{
    public static uint? Scenery(string directory,string sourceKey,string kuid)
    {
        using var source=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"source_scenery.json")));
        using var scripts=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"trackside_scripts.json")));
        return Scenery(source.RootElement,scripts.RootElement,
            File.ReadAllBytes(Path.Combine(directory,"scenery.bin")),sourceKey,kuid);
    }

    public static uint? Scenery(JsonElement source,JsonElement scripts,ReadOnlySpan<byte> placements,string sourceKey,string kuid)
    {
        if(!sourceKey.StartsWith("route:",StringComparison.Ordinal))return null;
        string key=sourceKey[6..];JsonElement? selected=null;
        foreach(var row in scripts.GetProperty("objects").EnumerateArray())
        {
            if(row.GetProperty("id").GetString()!=key)continue;
            if(selected is not null)throw new InvalidDataException("Ambiguous source camera object key.");
            selected=row;
        }
        if(selected is not{} obj||!key.Contains(":scenery:",StringComparison.Ordinal))return null;
        if(obj.GetProperty("asset").GetProperty("kuid").GetString()!=kuid)
            throw new InvalidDataException("Camera source owner asset differs from its script record.");
        if(placements.Length<12||!placements[..4].SequenceEqual("TLSP"u8)||BitConverter.ToUInt32(placements[4..8])!=2)
            throw new InvalidDataException("Camera source placement table is not TLSP v2.");
        uint count=BitConverter.ToUInt32(placements[8..12]);
        if(count>(placements.Length-12)/28)throw new InvalidDataException("Truncated source camera placement table.");
        var position=obj.GetProperty("world_pos");double yaw=obj.GetProperty("yaw").GetDouble();uint? found=null;
        foreach(var record in source.GetProperty("records").EnumerateArray())
        {
            if(record.GetProperty("kuid").GetString()!=kuid)continue;
            foreach(var index in record.GetProperty("placementIndices").EnumerateArray())
            {
                int placement=index.GetInt32();
                if(placement<0||(uint)placement>=count)throw new InvalidDataException("Camera source placement index is outside TLSP.");
                int offset=12+placement*28;bool matches=true;
                // build_trackside_scripts.py serializes binary32 positions with
                // round(v,3), yaw with round(v,5). This is exact source projection
                // equality, NOT nearest-object/proximity/fitted-track selection.
                for(int axis=0;axis<3;axis++)
                    matches&=Math.Round((double)BitConverter.ToSingle(placements.Slice(offset+4+axis*4,4)),3,MidpointRounding.ToEven)==position[axis].GetDouble();
                matches&=Math.Round((double)BitConverter.ToSingle(placements.Slice(offset+16,4)),5,MidpointRounding.ToEven)==yaw;
                if(!matches)continue;
                uint id=record.GetProperty("recordId").GetUInt32();
                if(found is not null&&found.Value!=id)throw new InvalidDataException("Ambiguous original camera object records.");
                found=id;
            }
        }
        return found;
    }

    public static uint? Turntable(JsonElement source,string sourceKey,string kuid)
    {
        const string prefix="route:turntable:";
        if(!sourceKey.StartsWith(prefix,StringComparison.Ordinal)||!int.TryParse(sourceKey[prefix.Length..],out int offset))return null;
        uint? found=null;
        foreach(var record in source.EnumerateArray())
        {
            if(record.GetProperty("offset").GetInt32()!=offset)continue;
            if(record.GetProperty("classification").GetString()!="turntable"||record.GetProperty("kuid").GetString()!=kuid)
                throw new InvalidDataException("Camera turntable differs from its original source record.");
            uint id=record.GetProperty("recordId").GetUInt32();
            if(found is not null&&found.Value!=id)throw new InvalidDataException("Ambiguous camera turntable record.");
            found=id;
        }
        return found;
    }

    public static bool UserSelectionAllowed(int flags,bool sameTarget)
        =>sameTarget||(flags&NativeCameraService.CAMERA_TRAINS)!=0;
}
