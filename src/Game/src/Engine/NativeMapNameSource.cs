using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

public enum NativeMapNameFamily { Generic, Junction, Trackside, Turntable }
public readonly record struct NativeMapNameRecord(string AuthoredName,uint Identity,
    NativeMapNameFamily Family,ulong NameFlags)
{
    public string Name=>AuthoredName.Length>0?AuthoredName:NativeMapSymbol.FallbackName(Family,NameFlags,Identity);
}

/// <summary>The original placed-name ledger, separate from asset captions.
/// Base records join by their source offset/record ID; script mesh records join
/// on exact KUID/native handle/binary32 distance. Complete original1b62bc and
/// its virtual fallbacks independently reproduce385 captured names. The pins
/// retain the three reviewed source corpora; no nearest-world-point join.</summary>
public sealed partial class NativeMapNameSource
{
    private readonly record struct TrackKey(string Kuid,uint Handle,int Distance);
    private readonly Dictionary<TrackKey,NativeMapNameRecord> _tracks=[];
    private readonly Dictionary<string,NativeMapNameRecord> _actors=new(StringComparer.Ordinal);
    private readonly Dictionary<uint,NativeMapNameRecord> _records=[];
    public IReadOnlyDictionary<uint,NativeMapNameRecord> Records=>_records;
    public IReadOnlyDictionary<string,NativeMapNameRecord> Actors=>_actors;
    public IReadOnlyDictionary<string,string> SourceHashes {get;private set;}=new Dictionary<string,string>();
#if TRAINZLAB_SURVEYOR_90S1
    internal IReadOnlyList<DriverLinesideCamera98> LinesideCameras98 {get;private set;}=Array.Empty<DriverLinesideCamera98>();
#endif
    public bool TryActor(string key,out NativeMapNameRecord record)=>_actors.TryGetValue(key,out record)||NativeMissingMapTriggers118.TryName(this,key,out record);
    public bool TryTrack(string kuid,uint handle,float distance,out NativeMapNameRecord record)
        =>_tracks.TryGetValue(new(kuid,handle,BitConverter.SingleToInt32Bits(distance)),out record);

    public static NativeMapNameSource Load(string mapDirectory)
        => PreparedGeometry97f11.ReadMapNames(mapDirectory, LoadCore97f11);

    private static NativeMapNameSource LoadCore97f11(string mapDirectory)
    {
        if (LoadExternalMapNames98(mapDirectory) is { } external) return external;
        string[] pins=Path.GetFileName(Path.TrimEndingDirectorySeparator(mapDirectory)) switch
        {
            "new-route"=>["44d210b91158e35aadd547bac6c2de0c724c19966f5caa129f8ca68c4354b248","0f227341d3a406105f71493366960acce98f0f7f5012a9b52aab9d6e7b8dd745","df2180cc48641453ee885fd5e47b6e6897d40dcd3f866e999a8e7d1cc3bce4f8","37517e5f3dc66819f61f5a7bb8ace1921282415f10551d2defa5c3eb0985b570"], // build97-fix1 blank New Route template (generated, empty)
            "rosworth-vale-sp2"=>["9e9bb032aab15a5aa897affbed5e1e856f6b5ea9c5829f7c8ea0c3217a68675e","69e7be9d7a4142aeaa49d75be98fcd935f080f8a1769eaf78459f713e9f032d0","d4aa25b2e1c6f269eb9ae501ccec151abfc1e2c816e2e47068b921f69ff51633","b8214b6939b6c726834c0e05ea6f9286f0ba002add048b228446a7f2dcbdba36"],
            "british-midlands"=>["22a6306c08931fa142d89f55ce244e18385a1993502a1a1ab1daacca6ec55a6b","dcb1e90f9ad82586f6f070bb1c2d33dc1ad4989dbc00c382be28213667fee552","b935f6a4ffe2fcd38a882d39aacc29892afe9349b065cb6221022fb7be506e49","af06dee283de0fd5f6b73a5cf917dd0f627a1090908f8ddcef9e5ca3df4f81b6"],
            "outback-australia"=>["a3f2e80988fbdbb92bd62f0827c64796afc13e4dfc89c52f32d540605910e800","9ec0761b9d0a35d924824d5d12ad5f9c3d4a5be49c4a57552e940036be44217d","13b7b94160871bbf898d4af7914290d425c49936152648f6de80548e39c39961","8500f989023a2febfbd11e79b0025c8573802c9944c1bcdf7353b71982c43ab4"],
            "usa-city-and-country"=>["9799369939c086cd7eb9ff2b62aac3a3be9818feeb079c0f1a903c50b4857c0c","8d1e3a8fc18ded2de2bd789bb6480712e2a95f0221e8d784b5fb17c7ec8f89db","a4a3a59bf84469ef47ebeb5a64bc6d9aa7e4e124fae33b1225bfab2cd82f64e2","c709d1ca7dbe2f8637e1b22bbe2e227f8b23509f44815a83176478dd0e83c7df"],
            "black-forest"=>["229358bc2429d101b00f9e2068e656dc97a8ca40d827cde3e2b6c5792d6a307e","3c92c7f6762c547f7a3d5edcd2638d6cc83ca3b50ddd0f0d5130e847d85c4a29","1b14292302ce4a5a70a0fcce0b529171c459fb15d7e62cb9275f34aea95f7010","269a8eaaf8fe0f596c004ec82c37652918e8db9a8be904e94d55e8f1edf189ba"],
            _=>throw new NotSupportedException("Map instance-name source has not been reviewed: "+mapDirectory)
        };
        // The normal British local-clone and original builtin editor context
        // share a folder label, not a source identity. Admit ONLY this separately
        // reviewed builtin cohort; never replace or relax the legacy tuple.
        if(Path.GetFileName(Path.TrimEndingDirectorySeparator(mapDirectory))=="british-midlands"&&
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(mapDirectory,"source_scenery.json")))).Equals(
                "868f246feac2b27d35e8c93e875fa180cb5ff06696edb3ec3891d8d683bea4a2",StringComparison.OrdinalIgnoreCase))
        {
            (string File,string Sha)[] builtinSourcePins=[
                ("authored_route.json","1d4a9483377714f1c17d50c48a8a9f10632140c89ba78126e7cb1e7ccf30d05d"),
                ("authored_route.trk","b3931ad16f2eb81be266d70e87a4e78ac34dad52436ea3777b6f954db2247d0c"),
                ("surveyor-content.json","93b79febde01fd701e943bc3c18824a3fc2c93798d1842c6062bb08c892c72b0"),
                ("surveyor/scene/mapfile.obs","929b1dff67ed8f627b13f24c5b3d06f861be4f45d4731270c04d593db756ae3f"),
                ("surveyor/scene/mapfile.gnd","ae1ced1b3f48be1cd7a70cadba0bac9894290046881e37636f8f042e3f7dee59"),
                ("surveyor/scene/mapfile.trk","b3931ad16f2eb81be266d70e87a4e78ac34dad52436ea3777b6f954db2247d0c")];
            foreach(var sourcePin in builtinSourcePins)
                if(!Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(mapDirectory,sourcePin.File)))).Equals(sourcePin.Sha,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Builtin British Map name source context mismatch: "+sourcePin.File);
            pins=["d5f5449463a25494490d050fb059b1f72bf030d4f6a8020c11ca83adc5a52be8",
                "1c46dd268eae005e0cc55b35cb52b8c0baa0b22f859fb7f599e5486dbcca16a6",
                "868f246feac2b27d35e8c93e875fa180cb5ff06696edb3ec3891d8d683bea4a2",
                "af06dee283de0fd5f6b73a5cf917dd0f627a1090908f8ddcef9e5ca3df4f81b6"];
        }
        string[] files=["source_attachments.json","trackside_scripts.json","source_scenery.json","special_records.json"];
        var documents=new List<JsonDocument>();var hashes=new Dictionary<string,string>();
        try
        {
            for(int i=0;i<files.Length;i++)
            {
                byte[] bytes=File.ReadAllBytes(Path.Combine(mapDirectory,files[i]));
                string sha=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                if(sha!=pins[i])throw new InvalidDataException("Map instance-name source fingerprint mismatch: "+files[i]);
                hashes[files[i]]=sha;documents.Add(JsonDocument.Parse(bytes));
            }
            var result=new NativeMapNameSource{SourceHashes=hashes};
            var scenery=documents[2].RootElement;
            if(scenery.GetProperty("schema").GetString()!="source-scenery/1"||
                documents[0].RootElement.GetProperty("schema").GetString()!="native-source-attachments/1")
                throw new InvalidDataException("Unsupported original Map name source schema.");
            var offsets=scenery.GetProperty("records").EnumerateArray().ToDictionary(r=>r.GetProperty("recordOffset").GetInt32());
            foreach(var row in offsets.Values)
            {
                uint id=row.GetProperty("recordId").GetUInt32();
                result._records.Add(id,new("",id,NativeMapNameFamily.Generic,0));
            }
            var attachments=documents[0].RootElement.GetProperty("instances").EnumerateArray().ToArray();
            foreach(var row in attachments)
            {
                var source=offsets[row.GetProperty("recordOffset").GetInt32()];
                string kuid=row.GetProperty("kuid").GetString()!,tag=row.GetProperty("tag").GetString()!;
                if(source.GetProperty("kuid").GetString()!=kuid||source.GetProperty("tag").GetString()!=tag)
                    throw new InvalidDataException("Original Map name source offset belongs to another object.");
                uint id=source.GetProperty("recordId").GetUInt32();
                var family=tag=="bOnj"?NativeMapNameFamily.Junction:
                    tag is "bOgs" or "2Ost"?NativeMapNameFamily.Trackside:NativeMapNameFamily.Generic;
                // The reviewed three-route source tables use these two original
                // marker/trigger assets for the default-name bits. This is not
                // a universal classification of arbitrary content.
                ulong flags=kuid=="-1:6131"?0x10000UL:kuid=="-1:6132"?0x4000UL:0;
                var record=new NativeMapNameRecord(row.TryGetProperty("name",out var name)?name.GetString()??"":"",id,family,flags);
                result._records[id]=record;
                if(row.TryGetProperty("resolvedHandle",out var handle))
                {
                    var key=new TrackKey(kuid,handle.GetUInt32(),BitConverter.SingleToInt32Bits(row.GetProperty("resolvedDistance").GetSingle()));
                    if(result._tracks.TryGetValue(key,out var previous)&&previous!=record)
                        throw new InvalidDataException("Ambiguous exact original Map name coordinate.");
                    result._tracks[key]=record;
                }
            }
            bool emptyCrossings=attachments.Any(r=>r.GetProperty("tag").GetString()=="rCbo")&&
                attachments.Where(r=>r.GetProperty("tag").GetString()=="rCbo").All(r=>!r.TryGetProperty("name",out var n)||n.GetString()=="");
            foreach(var row in documents[1].RootElement.GetProperty("objects").EnumerateArray())
            {
                string id=row.GetProperty("id").GetString()!,kind=row.GetProperty("kind").GetString()!;
                if(row.TryGetProperty("host",out var host)&&host.TryGetProperty("source_handle",out var handle)&&
                    result.TryTrack(row.GetProperty("asset").GetProperty("kuid").GetString()!,handle.GetUInt32(),host.GetProperty("source_distance").GetSingle(),out var record))
                    result._actors["route:"+id]=record;
                else if(kind=="crossing"&&emptyCrossings)
                    result._actors["route:"+id]=new("",0,NativeMapNameFamily.Generic,0);
            }
            // The legacy lever producer visits TLSP scenery in placement order
            // (build_trackside_scripts.py568). Unlike other attachment rows,
            // those records omit their saved coordinate. Rejoin that exact
            // serialized order and verify every retained transform field.
            var sourceLevers=attachments.Where(r=>r.GetProperty("tag").GetString()=="bOnj")
                .SelectMany(r=>r.GetProperty("placementIndices").EnumerateArray().Select(i=>(Index:i.GetInt32(),Row:r)))
                .OrderBy(p=>p.Index).ToArray();
            var legacyLevers=documents[1].RootElement.GetProperty("objects").EnumerateArray()
                .Where(r=>r.GetProperty("kind").GetString()=="junction_lever").ToArray();
            if(sourceLevers.Length!=legacyLevers.Length)
                throw new InvalidDataException("Original Map lever placement count differs from the legacy producer.");
            for(int i=0;i<sourceLevers.Length;i++)
            {
                var original=sourceLevers[i].Row;var legacy=legacyLevers[i];
                var position=original.TryGetProperty("resolvedPosition",out var resolved)?resolved:original.GetProperty("position");
                var wirePosition=legacy.GetProperty("world_pos");
                bool same=original.GetProperty("kuid").GetString()==legacy.GetProperty("asset").GetProperty("kuid").GetString()&&
                    Math.Round((double)original.GetProperty("yaw").GetSingle(),5,MidpointRounding.ToEven)==legacy.GetProperty("yaw").GetDouble();
                for(int axis=0;axis<3;axis++)
                    same&=Math.Round((double)position[axis].GetSingle(),3,MidpointRounding.ToEven)==wirePosition[axis].GetDouble();
                if(!same)throw new InvalidDataException("Original Map lever placement order/transform differs from the legacy producer.");
                uint identity=offsets[original.GetProperty("recordOffset").GetInt32()].GetProperty("recordId").GetUInt32();
                result._actors["route:"+legacy.GetProperty("id").GetString()]=result._records[identity];
            }
#if TRAINZLAB_SURVEYOR_90S1
            var lineside = new List<DriverLinesideCamera98>();
#endif
            foreach(var row in documents[3].RootElement.EnumerateArray())
                if(row.GetProperty("classification").GetString()=="turntable")
                {
                    uint id=row.GetProperty("recordId").GetUInt32();
                    var record=new NativeMapNameRecord(row.TryGetProperty("name",out var n)?n.GetString()??"":"",id,NativeMapNameFamily.Turntable,0);
                    result._records[id]=record;result._actors["route:turntable:"+row.GetProperty("offset").GetInt32()]=record;
                }
#if TRAINZLAB_SURVEYOR_90S1
                else if(row.GetProperty("tag").GetString()=="bOmc" && row.GetProperty("kuid").GetString()=="-1:6130" &&
                    row.TryGetProperty("trailer",out var trailer) && trailer.TryGetInt32(out int type) && type is 0 or 1)
                {
                    static Surveyor.Native.SurveyorNativeCoordinate Point(JsonElement words) =>
                        Surveyor.EditorIntegration.SurveyorCameraRecord98.Coordinate(new OpenTK.Mathematics.Vector3(
                            words[0].GetSingle(),words[1].GetSingle(),words[2].GetSingle()));
                    lineside.Add(new(row.GetProperty("recordId").GetUInt32(),false,Point(row.GetProperty("point1")),
                        Point(row.GetProperty("point2")),type==1));
                }
            result.LinesideCameras98=lineside.AsReadOnly();
#endif
            return result;
        }
        finally{foreach(var document in documents)document.Dispose();}
    }
    public static NativeMapNameSource Load(TrainzLab.Assets.SceneAssets assets)
    {
        var original=Load(NativeEffectiveMetadata93.DirectoryFor(assets));
        if(assets.NativeRemainingPlan93 is null)return original;
        var current=NativeEffectiveMetadata93.Require(assets);return original.WithEditedDomains93(current.Source,current.Scenery);
    }
}
