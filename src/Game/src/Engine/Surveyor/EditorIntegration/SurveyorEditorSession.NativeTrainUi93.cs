#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorSession
{
    private byte[] _originalTrainRoute93=Array.Empty<byte>(),_originalTrainProfile93=Array.Empty<byte>();
    private NativeTrainAuthoringSave93? _savedTrainAuthority93;
    private SceneAssets? _trainSourceUi93;
    private NativeTopologyGraph93? _trainRailUi93;
    private TrackNetwork? _trainNetworkUi93;
    private NativeVehicleSceneProjection93? _trainVehiclesUi93;
    private Dictionary<(int Consist,int Vehicle),byte> _trainLayersUi93=new();
    private string _trainGroundUi93="",_trainPublishedUi93="";
    private sealed record NativeTrainPreviewInputs98(SurveyorSourcePacket20 Track,
        SurveyorTrainLayers20 Route, long RouteRevision, SurveyorProfileTrains20 Profile, long ProfileRevision,
        NativeTrainAuthoring93 Authority, long AuthorityRevision);
    internal int EmptyNativeTrainPreviewReuses98 { get; private set; }
    private NativeTrainPreviewInputs98? _trainPreviewInputs98;
    private NativeEditorTrainHydration93? _trainPreviewProof98;
    internal int NativeTrainPreviewProofReuses98 { get; private set; }
    internal int NativeTrainPreviewBuilds98 { get; private set; }
    internal NativeVehicleSceneProjection93? SurveyorTrainProjection98 => _trainVehiclesUi93;
    internal bool NativeTrainPreviewBound93 => (_nativeTrains93 is not null || _highlandRoster98 is not null) &&
        _trainVehiclesUi93 is not null;
    internal int NativeTrainPreviewCount93=>_trainVehiclesUi93?.Consists.Count??0;
    internal void InitializeNativeTrainUi93()
    {
        Ready();_trainModels93=QuickDriveVehicleTemplates.Load(_actualScene18.Assets,Path.Combine(_actualScene18.Assets.AssetsDir,"catalog","quickdrive_vehicle_templates.json"));
        if(_installedTrainStockUi93.Count==0)_installedTrainStockUi93=LocalClass47Stock98.Installed(_actualScene18.Assets);
        RefreshNativeTrainRouteUi93();
        if (_baseline.Track.IsPartitioned)
            BindHighlandTrainAuthoring98();
        else
        {
            BindNativeTrainAuthoring93(_trainRoute93!,_trainModels93,_savedTrainAuthority93,_installedTrainStockUi93);
            PublishNativeTrainPreview93=PublishNativeTrainUi93;
            PublishNativeTrainUi93(_nativeTrains93!.CaptureAuthority(),_trainLayers19.Encode(),_profileTrains20.Encode());
            _trainVehiclesUi93?.ReportUnavailableOriginalConsists98("surveyor-train-catalogue");
        }
        PublicationCompleted90+=RefreshNativeTrainPreviewSafe96;
    }
    private void RefreshNativeTrainRouteUi93()
    {
        var packet=CurrentSource20;
        if(_trainSourceUi93 is not null&&_trainRoute93?.Source.Sha256==packet.TrkSha256&&_trainGroundUi93==packet.GndSha256)return;
        byte[] track=_trackBanks20.SnapshotCombined();
        var rail=new NativeTopologyGraph93(_actualScene18.Assets,track,packet);
        var view=_actualScene18.Assets.WithSurveyorTrainSource93(packet,track,
            _sourceGeometry20.TrainPreviewTerrain98(packet),_terrainScene.Current.Terrain,rail);
        var resources=new NativeRouteResourceOwner(view.AuthoredRoute!);
        if(!NativeRouteResourceAcquisition.Initialize(resources,view).Complete)throw new InvalidDataException("Editor train route has an uninitialized original resource.");
        var sectors=new NativeRouteSectorOwner(view.AuthoredRoute!,view.AuthoredTerrain!);
        if(!NativeRouteSectorAdmission.AdmitAll(sectors,view.AuthoredTerrain!).Complete)throw new InvalidDataException("Editor train route has an unadmitted terrain board.");
        var binding=NativeAuthoredRouteBinding.FromLiveScene(view,track,resources,sectors,_preferredTracks18.ToHashSet(),(_,_)=>throw new InvalidOperationException("Train preview cannot change a native junction branch."));
        _trainSourceUi93=view;_trainRailUi93=rail;_trainRoute93=binding;_trainNetworkUi93=null;_trainGroundUi93=packet.GndSha256;
    }
    private void PublishNativeTrainUi93(NativeTrainAuthoringSave93 authority,byte[] route,byte[] profile)
        => PublishNativeTrainWithProof98(authority,route,profile,null);

    private void PublishNativeTrainWithProof98(NativeTrainAuthoringSave93? authority,byte[] route,byte[] profile,
        NativeEditorTrainHydration93? reusedProof)
    {
        Thread();RefreshNativeTrainRouteUi93();
        var packet = CurrentSource20;
        string fingerprint = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(route)) + ":" +
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(profile)) + ":" +
            packet.TrkSha256 + ":" + packet.GndSha256;
        if (fingerprint == _trainPublishedUi93) return;
        var proof=reusedProof ?? new NativeEditorTrainHydration93(_originalTrainRoute93,_originalTrainProfile93,
            authority ?? throw new InvalidOperationException("Missing native train construction authority."),
            route,profile,_installedTrainStockUi93,null,_baseline.RouteOnly98,LocalSessionTrains98);
        var original=_baseline.EncodeFiles();
        if (_baseline.RouteOnly98)
            original = new Dictionary<string, byte[]>(original, StringComparer.Ordinal) { ["route/mapfile.trc"] = _originalTrainRoute93 };
        var current=CurrentFiles();current["route/mapfile.trc"]=route;
        if (!_baseline.RouteOnly98) current["session/profile.dat"]=profile;
        var source=new NativeDomainBundle93(original,current,_canCreateBookmarkBank98,_baseline.RouteOnly98,LocalSessionTrains98 ? profile : null)
            .WithLiveTrack97f10(_trackBanks20.SnapshotCombined());
        var vehicles=new NativeVehicleSceneProjection93(source,_trainModels93!,_trainRoute93!);proof.RequireNormalFactory93(vehicles);
        var view=_trainSourceUi93!.WithSurveyorTrainVehicles93(vehicles);
        var network=_trainNetworkUi93??TrackNetwork.CreateSurveyorTrainPreview93(view,_trainRailUi93!);
        _actualScene18.PublishSurveyorTrainPreview93(view,network);
        _trainNetworkUi93=network;_trainVehiclesUi93=vehicles;_trainLayersUi93=vehicles.Members.ToDictionary(m=>(m.Consist,m.Vehicle),m=>m.Source.Layer);_trainPublishedUi93=fingerprint;
        _trainPreviewInputs98 = new(packet,_trainLayers19,_trainLayers19.Revision,_profileTrains20,
            _profileTrains20.Revision,_nativeTrains93!,_nativeTrains93!.Revision);
        _trainPreviewProof98=proof;
        if (reusedProof is not null) NativeTrainPreviewProofReuses98++;
        NativeTrainPreviewBuilds98++;
    }
    private void RefreshNativeTrainPreviewUi93()
    {
        if (InStroke) return; // Train previews are republished after a stroke.
        if (_highlandRoster98 is not null)
        {
            PublishHighlandTrainPreview98();
            return;
        }
        if (_nativeTrains93 is null) return;
        var current = CurrentSource20;
        // The last admitted empty fleet still has no poses to refresh.
        // Keep its route identity unchanged. The first actual placement or
        // trackside query acquires the current route via RequireTrainRoute93.
        if (_trainSourceUi93 is not null && _trainPublishedUi93 is { Length: > 0 } &&
            _trainPreviewInputs98 is { } empty && ReferenceEquals(empty.Authority,_nativeTrains93) &&
            empty.AuthorityRevision == _nativeTrains93.Revision &&
            ReferenceEquals(empty.Route,_trainLayers19) && empty.RouteRevision == _trainLayers19.Revision &&
            ReferenceEquals(empty.Profile,_profileTrains20) && empty.ProfileRevision == _profileTrains20.Revision &&
            _trainVehiclesUi93 is { Consists.Count: 0, Members.Count: 0 } &&
            _actualScene18.Consists.Count == 0 && _actualScene18.ViewerSim is { Trains.Count: 0 })
        {
            EmptyNativeTrainPreviewReuses98++;
            return;
        }
        // Same-heights GND rebind retains these exact owners. A material or
        // water write only advances the source hash, not the visible poses.
        // Actual train operations still acquire the current strict binding.
        if (_trainSourceUi93 is not null && _trainPublishedUi93 is { Length: > 0 } &&
            _trainPreviewInputs98 is { } prior && prior.Track.TrkSha256 == current.TrkSha256 &&
            prior.Track.TerrainSha256 == current.TerrainSha256 &&
            ReferenceEquals(prior.Track.Source, current.Source) &&
            ReferenceEquals(prior.Track.Projection, current.Projection) &&
            ReferenceEquals(prior.Track.NativeCurves, current.NativeCurves) &&
            ReferenceEquals(prior.Route, _trainLayers19) && prior.RouteRevision == _trainLayers19.Revision &&
            ReferenceEquals(prior.Profile, _profileTrains20) && prior.ProfileRevision == _profileTrains20.Revision)
            return;
        byte[] route=_trainLayers19.Encode(),profile=_profileTrains20.Encode();
        // Only automatic geometry refresh can reuse replayed TrainControls
        // frames. The current route and rebuilt projection remain authoritative.
        var proof = _trainPublishedUi93 is { Length: > 0 } &&
            _trainPreviewInputs98 is { } published &&
            ReferenceEquals(published.Authority,_nativeTrains93) && published.AuthorityRevision==_nativeTrains93.Revision &&
            ReferenceEquals(published.Route,_trainLayers19) && published.RouteRevision==_trainLayers19.Revision &&
            ReferenceEquals(published.Profile,_profileTrains20) && published.ProfileRevision==_profileTrains20.Revision &&
            _trainPreviewProof98 is { } admitted && admitted.MatchesNative98(route,profile)
            ? admitted : null;
        PublishNativeTrainWithProof98(proof is null ? _nativeTrains93.CaptureAuthority() : null,route,profile,proof);
    }
    internal bool NativeTrainVisibleUi93(int consist,int vehicle)
    {
        if(!_trainLayersUi93.TryGetValue((consist,vehicle),out byte layer))throw new InvalidDataException("Rendered vehicle has no current native preview owner.");
        return (LayerFlagsCached97f10(layer)&4)==0; // build97-fix10
    }
    private bool IsRetainedOriginalConsist98(NativeEditorTrainKey93 key) => !key.Session &&
        _trainVehiclesUi93?.UnavailableOriginalConsists98.Any(row => row.Source.Key.Id == key.Id) == true;

    private void NativeTrainEditableUi93(NativeEditorTrainKey93 key)
    {
        Bank(key.Session);
        if (IsRetainedOriginalConsist98(key))
            throw new InvalidOperationException("Install the original traincars before editing this consist.");
        foreach(var car in NativeTrains93.Single(t=>t.Key==key).Vehicles)
            if((_layers.EffectiveFlags(car.Layer)&6)!=0)throw new InvalidOperationException("The selected native train is on a hidden or locked layer.");
    }
    private NativeEditorTrainHydration93? CaptureNativeTrainSaveProofUi93(byte[] route,byte[] profile)
    {
        var authority=_nativeTrains93?.CaptureAuthority()??_savedTrainAuthority93;
        return authority is null ? null : new NativeEditorTrainHydration93(_originalTrainRoute93, _originalTrainProfile93,
            authority, route, profile, _installedTrainStockUi93, null, _baseline.RouteOnly98, LocalSessionTrains98);
    }
}
#endif
