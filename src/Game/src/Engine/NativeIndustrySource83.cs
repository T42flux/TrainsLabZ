using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Immutable placed Industry inputs from the original DNIm record,
/// config.chump and mesh ATCH records. No runtime capture or nearest-object
/// search participates in ownership, attachment or trigger selection.</summary>
internal sealed partial class NativeIndustrySource83
{
    internal sealed record Attachment(string Name,float[] Position,float[] Orientation);
    internal sealed record Trigger(string Name,string Attachment,float Radius);
    internal sealed record Track922(int Index,string Name,uint[] Handles,uint[] Knots);
    internal sealed record Industry(int RecordId,int RecordOffset,string Kuid,string ClassName,string Name,
        NativeSpatialPosition Position,double Rotation,string TrackSpec,uint[] Handles,uint[] Knots,
        IReadOnlyDictionary<string,Attachment> Attachments,Trigger[] Triggers,JsonElement Properties,JsonElement Config)
    {
        internal IReadOnlyList<Track922> Tracks922 {get;init;}=[];
        internal string? NorthbayScriptUnavailable98 {get;init;}
        internal bool NorthbayWaterProcess98 {get;init;}
        internal bool NorthbayWaterFilling98 {get;init;}
        internal bool NorthbayLogDeck98 {get;init;}
        internal (string Label,string Track)[]? NorthbayFixedDestinations98 { get; init; }
        internal string? HighlandRuntimeUnavailable98 {get;init;}
        internal string? HighlandPresentationKuid98 {get;init;}
        internal string? RuntimeUnavailable98=>HighlandRuntimeUnavailable98??NorthbayScriptUnavailable98;
        internal IEnumerable<Track922> AllTracks922=>Tracks922.Count>0?Tracks922:[new(0,TrackSpec,Handles,Knots)];
        internal Track922 Track(string name)=>AllTracks922.Single(t=>name.Length==0?t.Index==0:t.Name.Equals(name,StringComparison.OrdinalIgnoreCase));
        internal bool HasTrack(string name)=>AllTracks922.Any(t=>t.Name.Equals(name,StringComparison.OrdinalIgnoreCase));
    }
    internal string SourceSha256 {get;}
    internal IReadOnlyList<Industry> Industries {get;}
    private NativeIndustrySource83(string sha,List<Industry> rows){SourceSha256=sha;Industries=rows.AsReadOnly();}
    private static string Sha(byte[] raw)=>Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant();
    private static float Number(JsonElement value)=>value.ValueKind==JsonValueKind.Array?value[0].GetSingle():value.GetSingle();
    internal static NativeIndustrySource83 Load(string mapDirectory)=>Load(mapDirectory,false);
    internal static NativeIndustrySource83 LoadPortals(string mapDirectory)=>Load(mapDirectory,true);
    internal static NativeIndustrySource83 InspectInputs922(string mapDirectory,bool portals)=>Load(mapDirectory,portals,false);
    private static NativeIndustrySource83 Load(string mapDirectory,bool portals,bool requireRuntime=true)
    {
        string catalogDirectory=Path.GetFullPath(Path.Combine(mapDirectory,"..","..","catalog"));
        string mapId=Path.GetFileName(Path.TrimEndingDirectorySeparator(mapDirectory));
        if (mapId == NorthbayFreeDrive98.MapId)
            return LoadNorthbay98(mapDirectory, portals);
        byte[] catalogRaw=File.ReadAllBytes(Path.Combine(catalogDirectory,NativeRouteContent111.CommodityFile(Path.GetFileName(Path.TrimEndingDirectorySeparator(mapDirectory)))));
        byte[] attachmentsRaw=File.ReadAllBytes(Path.Combine(catalogDirectory,NativeRouteContent111.IndustryAttachmentFile922(mapId,portals)));
        if (mapId == HighlandCompoundDriver98.Map)
            HighlandCompoundDriver98.ValidateIndustryBank(mapDirectory,catalogRaw);
        using var catalog=JsonDocument.Parse(catalogRaw);using var attachments=JsonDocument.Parse(attachmentsRaw);
        if(catalog.RootElement.GetProperty("schema").GetString()!="original-commodity-route-products/1"||
           attachments.RootElement.GetProperty("schema").GetString()!=(portals?"original-portal-attachments83/1":"original-industry-attachments83/1")||
            Sha(attachmentsRaw)!=NativeRouteContent111.IndustryAttachmentHash922(mapId,portals))
            throw new InvalidDataException("Original industry source catalogue identity changed.");
        string map=Path.GetFileName(Path.GetFullPath(mapDirectory).TrimEnd(Path.DirectorySeparatorChar));
        var route=catalog.RootElement.GetProperty("routes").GetProperty(map);
        byte[] specialRaw=File.ReadAllBytes(Path.Combine(mapDirectory,"special_records.json"));
        if(Sha(specialRaw)!=route.GetProperty("specialRecordsSha256").GetString()||
            Sha(File.ReadAllBytes(Path.Combine(mapDirectory,"source_scenery.json")))!=route.GetProperty("sourceScenerySha256").GetString())
            throw new InvalidDataException("Industry placed source belongs to another route revision.");
        using var special=JsonDocument.Parse(specialRaw);var authored=AuthoredRouteData.LoadOptional(mapDirectory)
            ??throw new InvalidDataException("Industry fixed-track ownership requires the authored source route.");
        var rows=new List<Industry>();var usedHandles=new HashSet<uint>();
        foreach(var row in route.GetProperty("industries").EnumerateArray())
        {
            string cls=row.GetProperty("className").GetString()!;
            if(portals?cls!="PortalTunnel":cls=="PortalTunnel")continue;
            if(requireRuntime&&(portals?cls!="PortalTunnel":!IndustryPolicies922.HasSourcePolicy(cls)))throw new InvalidDataException("Untranslated original industry source class: "+cls);
            int id=row.GetProperty("recordId").GetInt32(),offset=row.GetProperty("recordOffset").GetInt32();string kuid=row.GetProperty("kuid").GetString()!;
            var placed=special.RootElement.EnumerateArray().Single(p=>p.GetProperty("offset").GetInt32()==offset);
            if(placed.GetProperty("tag").GetString()!="DNIm"||placed.GetProperty("recordId").GetInt32()!=id||placed.GetProperty("kuid").GetString()!=kuid)
                throw new InvalidDataException("Industry source placement identity mismatch.");
            var config=catalog.RootElement.GetProperty("assets").EnumerateObject().Select(p=>p.Value).Single(p=>p.GetProperty("kuid").GetString()==kuid).GetProperty("config");
            if(config.GetProperty("class").GetString()!=cls)throw new InvalidDataException("Industry config class changed.");
            var trackDefinitions=config.GetProperty("attached-track").EnumerateObject().ToArray();
            if(trackDefinitions.Length==0)throw new InvalidDataException("Industry has no original fixed-track spec.");
            var mesh=portals?attachments.RootElement:attachments.RootElement.GetProperty("assets").EnumerateArray().Single(p=>p.GetProperty("kuid").GetString()==kuid);
            var meshAttachments=mesh.GetProperty("attachments").EnumerateArray().ToDictionary(a=>a.GetProperty("name").GetString()!,a=>new Attachment(a.GetProperty("name").GetString()!,a.GetProperty("position").EnumerateArray().Select(v=>v.GetSingle()).ToArray(),a.GetProperty("orientation").EnumerateArray().Select(v=>v.GetSingle()).ToArray()),StringComparer.Ordinal);
            if(meshAttachments.Values.Any(a=>a.Position.Length!=3||a.Orientation.Length!=9||a.Position.Concat(a.Orientation).Any(x=>!float.IsFinite(x))))
                throw new InvalidDataException("Invalid source industry attachment.");
            uint[] allHandles=placed.GetProperty("handles").EnumerateArray().Select(v=>v.GetUInt32()).ToArray();
            uint[] allKnots=placed.GetProperty("knotStates").EnumerateArray().Select(v=>v[0].GetUInt32()).ToArray();
            var tracks=new List<Track922>();var claimed=new List<uint>();
            for(int ti=0;ti<trackDefinitions.Length;ti++)
            {
                var definition=trackDefinitions[ti];var vertices=definition.Value.GetProperty("vertices").EnumerateObject().Select(v=>v.Value.GetString()!).ToArray();
                uint[] handles,knots;
                if(placed.TryGetProperty("trackChains922",out var chains))
                {
                    if(chains.GetArrayLength()!=trackDefinitions.Length)throw new InvalidDataException("Industry source track spec count differs.");
                    var chain=chains[ti];
                    if(chain.GetProperty("trackSpec").GetString()!=definition.Name||!chain.GetProperty("attachments").EnumerateArray().Select(v=>v.GetString()).SequenceEqual(vertices))
                        throw new InvalidDataException("Industry track chain belongs to another original spec.");
                    handles=chain.GetProperty("handles").EnumerateArray().Select(v=>v.GetUInt32()).ToArray();knots=chain.GetProperty("knots").EnumerateArray().Select(v=>v.GetUInt32()).ToArray();
                    var indices=chain.GetProperty("sourceIndices").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
                    if(indices.Length!=knots.Length||indices.Any(v=>v<0||v>=allKnots.Length)||!indices.Select(v=>allKnots[v]).SequenceEqual(knots))throw new InvalidDataException("Industry chain knots do not join the original serialized indices.");
                }
                else
                {
                    if(trackDefinitions.Length!=1)throw new InvalidDataException("Multi-track industry requires original serialized chain indices.");
                    handles=allHandles;knots=allKnots;
                }
                if(vertices.Length!=knots.Length||handles.Length+1!=knots.Length||vertices.Any(v=>!meshAttachments.ContainsKey(v)))throw new InvalidDataException("Industry source fixed-track attachment count differs.");
                for(int index=0;index<handles.Length;index++)
                    if(!usedHandles.Add(handles[index])||!authored.Links.TryGetValue(handles[index],out var link)||!((link.Start==knots[index]&&link.End==knots[index+1])||(link.End==knots[index]&&link.Start==knots[index+1])))throw new InvalidDataException("Industry fixed track has foreign/doubly-owned authored handle.");
                tracks.Add(new(ti,definition.Name,handles,knots));claimed.AddRange(handles);
            }
            if(!claimed.SequenceEqual(allHandles))throw new InvalidDataException("Industry source handles were omitted or regrouped.");
            var triggers=config.GetProperty("attached-trigger").EnumerateObject().Select(t=>new Trigger(t.Name,t.Value.GetProperty("att").GetString()!,Number(t.Value.GetProperty("radius")))).ToArray();
            if(triggers.Any(t=>!meshAttachments.ContainsKey(t.Attachment)||!float.IsFinite(t.Radius)||t.Radius<0))throw new InvalidDataException("Industry trigger has no source attachment/radius.");
            var xyz=placed.GetProperty("position");var pose=new NativeSpatialPosition(0,0,xyz[0].GetSingle(),-xyz[2].GetSingle(),xyz[1].GetSingle());
            var primary=tracks[0];rows.Add(new(id,offset,kuid,cls,row.GetProperty("name").GetString()!,pose,placed.GetProperty("rotationRad").GetDouble(),primary.Name,primary.Handles,primary.Knots,meshAttachments,triggers,row.GetProperty("properties").Clone(),config.Clone())
            {
                Tracks922=tracks.AsReadOnly(),
                HighlandRuntimeUnavailable98=mapId==HighlandCompoundDriver98.Map?row.GetProperty("runtimeUnavailable98").GetString():null,
                HighlandPresentationKuid98=mapId==HighlandCompoundDriver98.Map?row.GetProperty("presentationKuid98").GetString():null
            });
        }
        return new(Sha(catalogRaw.Concat(attachmentsRaw).Concat(specialRaw).ToArray()),rows);
    }
}
