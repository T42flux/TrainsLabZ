#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>Editor-only render filter joined to real saved vehicle frames.
/// No vehicle/manager is removed, hidden by a private control setter, or stepped.
/// Published visibility changes only after the real editor publication completes.</summary>
public sealed class SurveyorTrainVisibility90 : IDisposable
{
    public sealed record VehicleSeed90(int Consist,int Vehicle,string Resource,AuthoredVehicleSeed Source);
    private readonly Scene _scene;
    private readonly SurveyorEditorSession _editor;
    private readonly IReadOnlyDictionary<(int Consist,int Vehicle),int> _frames;
    private Dictionary<int,bool> _visible=new();
    private readonly Func<int,int,bool> _filter;
    private bool _disposed;

    public static IReadOnlyDictionary<(int Consist,int Vehicle),int> BindSourceFrames90(SceneAssets assets,byte[] actualOriginalProfile,byte[] actualCurrentProfile)
    {
        var provenance=assets.NativeVehicleInitialInputs??throw new InvalidDataException("Actual source vehicle input evidence is missing.");
        provenance.ValidateScene(assets); // body geometry, exact source coordinates and roster evidence
        byte[] placementBytes=File.ReadAllBytes(assets.SourceSessionPath);
        if(NativeBytes.Hash(placementBytes)!=provenance.SessionSha256)throw new InvalidDataException("Actual placement source fingerprint changed.");
        using var placement=System.Text.Json.JsonDocument.Parse(placementBytes);
        if(placement.RootElement.GetProperty("sourceSha256").GetString()!=provenance.ProfileSha256)throw new InvalidDataException("Actual placement source belongs to another native profile.");
        var trains=placement.RootElement.GetProperty("trains").EnumerateArray().ToArray();
        if(trains.Length!=assets.Consists.Count)throw new InvalidDataException("Actual placement/source consist roster differs.");
        string Resource(int ci,int vi,ConsistVehicleData vehicle)
        {
            var cars=trains[ci].GetProperty("vehicles").EnumerateArray().ToArray();
            if(cars.Length!=assets.Consists[ci].Vehicles.Count)throw new InvalidDataException("Actual placement/source vehicle roster differs.");
            var row=cars[vi];var actual=AuthoredVehicleSeed.Read(row,provenance.SessionSha256,provenance.ProfileSha256);
            if(actual!=vehicle.AuthoredSeed||row.GetProperty("name").GetString()!=vehicle.Name)throw new InvalidDataException("Loaded vehicle is not the exact pinned placement source occurrence.");
            var key=row.GetProperty("kuid");string identity=key[0].GetInt32()+":"+key[1].GetUInt32();
            // The saved placed vehicle KUID is distinct from a shared/inherited
            // body's source KUID. Keep BOTH authorities: exact placement/native
            // identity here, validated actual body geometry in the sidecar above.
            if(!string.IsNullOrEmpty(vehicle.TraincarKuid)&&vehicle.TraincarKuid!=identity)throw new InvalidDataException("Explicit export resource conflicts with the actual placement source.");
            return identity;
        }
        return BindVehicleSeeds90(assets.Consists.SelectMany((c,ci)=>c.Vehicles.Select((v,vi)=>new VehicleSeed90(ci,vi,Resource(ci,vi,v),
            v.AuthoredSeed??throw new InvalidDataException("Editor train has no real profile source evidence.")))),actualOriginalProfile,actualCurrentProfile);
    }
    public static IReadOnlyDictionary<(int Consist,int Vehicle),int> BindVehicleSeeds90(IEnumerable<VehicleSeed90> actualSeeds,byte[] actualOriginalProfile,byte[] actualCurrentProfile)
    {
        var original=new SurveyorProfileTrains20(actualOriginalProfile);original.RequireRetirementAuthority();
        original.ValidateSave(actualOriginalProfile,actualCurrentProfile);
        var current=new SurveyorProfileTrains20(actualCurrentProfile);current.RequireRetirementAuthority();
        string hash=NativeBytes.Hash(actualOriginalProfile);
        var frames=original.Members;var references=SurveyorTrainReferences20.Read(original).ToDictionary(r=>(r.TrainId,r.Ordinal));
        var result=new Dictionary<(int,int),int>();var claimed=new HashSet<int>();
        foreach(var vehicle in actualSeeds)
        {
            var seed=vehicle.Source;
            seed.Validate();if(seed.ProfileSha256!=hash)throw new InvalidDataException("Editor train seed belongs to another actual profile.");
            var matches=frames.Where(m=>seed.RecordOffset>=m.BodyOffset&&seed.RecordOffset<checked(m.BodyOffset+m.BodyLength)).ToArray();
            if(matches.Length!=1)throw new InvalidDataException("Saved source offset is not in one actual vehicle frame.");
            var member=matches[0];var reference=references[(member.TrainId,member.Ordinal)];
            if(reference.TrackHandle!=seed.Handle||reference.DistanceBits!=seed.DistanceBits||(reference.Orientation!=0)!=seed.Forward||
                vehicle.Resource!=$"{member.Resource.User}:{member.Resource.Content}")throw new InvalidDataException("Vehicle frame/resource/serialized TrackCoordinate join changed.");
            if(!claimed.Add(member.BodyOffset))throw new InvalidDataException("Two rendered vehicles claim one saved native frame.");
            result.Add((vehicle.Consist,vehicle.Vehicle),member.BodyOffset);
        }
        if(result.Count!=frames.Count||current.Members.Count!=frames.Count)throw new InvalidDataException("Actual editor vehicle roster does not cover the complete saved profile population.");
        return result;
    }
    public SurveyorTrainVisibility90(Scene scene,SurveyorEditorSession editor,byte[] actualOriginalProfile)
    {
        _scene=scene;_editor=editor;
        _frames=editor.NativeTrainPreviewBound93?new Dictionary<(int,int),int>():BindSourceFrames90(scene.Assets,actualOriginalProfile,editor.SnapshotBundle().OriginalFile("session/profile.dat"));
        if(scene.SurveyorVehicleVisible90 is not null)throw new InvalidOperationException("Another owner already filters editor vehicles.");
        if(scene.Consists.Count!=(editor.NativeTrainPreviewBound93?editor.NativeTrainPreviewCount93:scene.Assets.Consists.Count))throw new InvalidDataException("Rendered consist roster differs from source assets.");
        for(int ci=0;ci<scene.Consists.Count;ci++)
        for(int part=0;part<scene.Consists[ci].Parts.Count;part++)
            if(!editor.NativeTrainPreviewBound93&&!_frames.ContainsKey((ci,scene.Consists[ci].VehicleIndexForPart(part))))throw new InvalidDataException("Rendered part has no admitted saved-vehicle frame.");
        _filter=Visible;Publish();scene.SurveyorVehicleVisible90=_filter;editor.PublicationCompleted90+=Publish;
    }
    private bool Visible(int consist,int vehicle)
    {
        if(!_disposed&&_editor.NativeTrainPreviewBound93)return _editor.NativeTrainVisibleUi93(consist,vehicle);
        if(_disposed||!_frames.TryGetValue((consist,vehicle),out int body)||!_visible.TryGetValue(body,out bool visible))
            throw new InvalidOperationException("Editor train visibility lost its actual source owner.");
        return visible;
    }
    private void Publish()
    {
        var next=_editor.CapturePublishedVehicleVisibility90();
        if(_frames.Values.Any(body=>!next.ContainsKey(body)))throw new InvalidDataException("Published layer table lost a bound vehicle frame.");
        _visible=next.ToDictionary(p=>p.Key,p=>p.Value);
    }
    public void Dispose()
    {
        if(_disposed)return;
        if(!ReferenceEquals(_scene.SurveyorVehicleVisible90,_filter))throw new InvalidOperationException("Editor train render-filter ownership changed before close.");
        _editor.PublicationCompleted90-=Publish;_scene.SurveyorVehicleVisible90=null;_disposed=true;
    }
}
#endif
