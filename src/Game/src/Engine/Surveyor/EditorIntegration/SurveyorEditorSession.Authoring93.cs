#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorSession
{
    public SurveyorAuthoring93 Authoring93 {get;private set;}=null!;
    public SurveyorPreferences93? Preferences93 {get;private set;}
    public bool RecoveryNeedsManualSave93 {get;private set;}
    private readonly string? _classicLocalSessionId98;
    private bool _checkpointPublicationPending98;
    internal void SetCheckpointPublicationPending98(bool pending)
    { Ready(); _checkpointPublicationPending98 = pending; }
    public long ManualSaveGeneration93 {get;private set;}
    public void MarkRecoveredUnsaved93(){Ready();RecoveryNeedsManualSave93=true;}
    public SurveyorRecoveryState93 CaptureRecoveryState93()
    {Ready();return new(RecoveryNeedsManualSave93||_checkpointPublicationPending98||_expected.Fingerprint!=_savedStateFingerprint,SurveyorAutosave93.Fingerprint(_expected.Fingerprint));}
    private string? _splineClassificationSha93;
    private System.Collections.Generic.HashSet<uint> _railPoints93=new();
    private System.Collections.Generic.Dictionary<uint,int> _incidentLinks93=new();
    private System.Collections.Generic.Dictionary<uint,uint> _incidentSplineFlags98=new();
    private long _splineControlTerrainRevision98 = -1;
    private long _splineControlLayerRevision98=-1;
    private string? _splineVisibilitySha98;
    private long _splineVisibilityLayerRevision98=-1;
    private readonly System.Collections.Generic.HashSet<uint> _splineVisibleHandles98=new();
    private int _splineControlDetail93=-1;
    private System.Collections.Generic.IReadOnlyList<SurveyorSplineControlPoint93> _splineControls93=Array.Empty<SurveyorSplineControlPoint93>();
    private Backend20.SurveyorSourcePacket20? _splineControlPacket98;
    private void PrepareSplineControlClassification93(Backend20.SurveyorSourcePacket20 packet)
    {
        if (_splineClassificationSha93==packet.TrkSha256) return;
        if (packet.SameLinkRowsBeforeMove98 is { } before && before==_splineClassificationSha93)
        {
            // Exact unchanged link rows preserve endpoints, flags and resource classification.
            _splineClassificationSha93=packet.TrkSha256;
            return;
        }
        var rails=new System.Collections.Generic.HashSet<uint>();var incident=new System.Collections.Generic.Dictionary<uint,int>();
        var flags = new System.Collections.Generic.Dictionary<uint,uint>();
        foreach(var link in packet.Links.Values)
        {
            flags[link.Start] = flags.GetValueOrDefault(link.Start) | link.Flags;
            flags[link.End] = flags.GetValueOrDefault(link.End) | link.Flags;
            incident[link.Start]=incident.GetValueOrDefault(link.Start)+1;incident[link.End]=incident.GetValueOrDefault(link.End)+1;
            if(_actualScene18.Assets.SplineAssets.TryGetValue(link.Kuid,out var asset)&&(asset.Class=="rail"||asset.ChunkyTrack is not null||asset.SourceType.Equals("Rails",StringComparison.OrdinalIgnoreCase)))
            {rails.Add(link.Start);rails.Add(link.End);}
        }
        _railPoints93=rails;_incidentLinks93=incident;_incidentSplineFlags98=flags;_splineClassificationSha93=packet.TrkSha256;
    }
    private void PrepareSplineControlVisibility98(Backend20.SurveyorSourcePacket20 packet)
    {
        if (_splineVisibilityLayerRevision98==_layerRevision &&
            (_splineVisibilitySha98==packet.TrkSha256 ||
             packet.SameLinkRowsBeforeMove98 is { } before && before==_splineVisibilitySha98))
        {
            _splineVisibilitySha98=packet.TrkSha256;
            return;
        }
        _splineVisibleHandles98.Clear();
        var layers=_trackBanks20.LayerReferences().ToDictionary(row=>row.Id,row=>row.Layer);
        if (packet.Source is { } source)
            foreach (uint handle in source.Links.Keys)
            {
                uint current=handle;
                while (layers.TryGetValue(current,out byte layer) && (LayerFlagsCached97f10(layer)&4)==0)
                {
                    if (source.CompositeParents.TryGetValue(current,out uint parent))
                    {
                        current=parent;
                        continue;
                    }
                    _splineVisibleHandles98.Add(handle);
                    break;
                }
            }
        _splineVisibilitySha98=packet.TrkSha256;
        _splineVisibilityLayerRevision98=_layerRevision;
    }

    public System.Collections.Generic.IReadOnlyList<SurveyorSplineControlPoint93> CaptureSplineControls93()
    {
        Thread();
        return HasFault || _currentTrack18 is null ? Array.Empty<SurveyorSplineControlPoint93>()
            : CaptureSplineControls98(_currentTrack18);
    }

    private System.Collections.Generic.IReadOnlyList<SurveyorSplineControlPoint93> CaptureSplineControls98(
        Backend20.SurveyorSourcePacket20 packet)
    {
        int detail = Preferences93?.Values.SplineEditingDetail ?? 2;
        if (ReferenceEquals(packet, _splineControlPacket98) &&
            _splineControlLayerRevision98 == _layerRevision && _splineControlDetail93 == detail &&
            _splineControlTerrainRevision98 == _terrainScene.Revision) return _splineControls93;
        PrepareSplineControlClassification93(packet);
        PrepareSplineControlVisibility98(packet);
        var controls = new System.Collections.Generic.List<SurveyorSplineControlPoint93>();
        foreach (var point in packet.Points)
        {
            bool rail=_railPoints93.Contains(point.Key);if(!SurveyorEditorSettings93.ShowSplineControl(detail,rail))continue;
            if(packet.Source is{}source)
            {
                var handles=source.Knots[point.Key].Handles.Where(h=>h!=uint.MaxValue);
                if(handles.Any()&&!handles.Any(_splineVisibleHandles98.Contains))continue;
            }
            var p = point.Value;
            uint sector = (ushort)p.SectorX | ((uint)(ushort)p.SectorY << 16);
            float? ground = _terrainScene.Current.NativeBoards.TryGetValue(sector, out var board)
                ? board.Height(p.X, p.Y) : null;
            controls.Add(new(point.Key,p.SectorX*720d+p.X,p.Z,-(p.SectorY*720d+p.Y),rail,_incidentLinks93.GetValueOrDefault(point.Key))
            {
                GroundHeight98 = ground,
                StretchFlags98 = _incidentSplineFlags98.GetValueOrDefault(point.Key),
                KnotFlags98 = packet.Projection?.KnotFlags.GetValueOrDefault(point.Key) ?? 0
            });
        }
        _splineControlPacket98 = packet;
        _splineControlTerrainRevision98 = _terrainScene.Revision;
        _splineControls93=controls.AsReadOnly();_splineControlLayerRevision98=_layerRevision;_splineControlDetail93=detail;return _splineControls93;
    }
    public string RuleMetadataStatus93 {get;private set;}="Original rule metadata not bound.";
    internal System.Collections.Generic.IReadOnlyList<(string Title, string Detail)>? HighlandRetainedRuleRows98 { get; private set; }
    private byte[]? _ruleCatalogueBytes93,_ruleSourceBytes93;
    private string _ruleRuntimeSession93="";
    public void BindAuthoringRuleMetadata93()
    {
        Ready();
        if (_classicLocalSessionId98 is not null)
            Authoring93.BindClassicLocalRules98(_actualScene18.Assets);
        else
            Authoring93.BindCompiledRuleMetadata93(_ruleCatalogueBytes93??throw new InvalidOperationException(RuleMetadataStatus93),_ruleSourceBytes93!,_ruleRuntimeSession93);
    }
    public void RebindLegacyNavigationMarkers93(System.Collections.Generic.IReadOnlyDictionary<string,string> actualTargetKeysByMarkerId)
    {Ready();Authoring93.RebindLegacyNavigationMarkers93(_ruleCatalogueBytes93??throw new InvalidOperationException(RuleMetadataStatus93),_ruleSourceBytes93!,_ruleRuntimeSession93,actualTargetKeysByMarkerId);}
    public void BindPreferences93(SurveyorPreferences93 preferences)
    {Ready();Preferences93=preferences??throw new ArgumentNullException(nameof(preferences));}
    private string _sourceAuthoringFingerprint93="";
    private void RequireNoAuthoringLoss93()
    {
        if(SurveyorAuthoring93.Hash(Authoring93.Encode())!=_sourceAuthoringFingerprint93)
            throw new NotSupportedException("Native-only local registration cannot discard authored session properties, rules, markers or environment. Save an editor bundle instead.");
    }
    private void InitializeAuthoring93(Scene scene,SurveyorAuthoringDocument93? saved)
    {
        if (_baseline.RouteOnly98)
        {
            var origin = new SurveyorAuthoringDocument93(SurveyorAuthoring93.Schema,
                _baseline.RouteId.ToString(), _baseline.SessionId.ToString(), _routeOnlySourceSha98!,
                new(_baseline.RouteConfig.ReadText("username"), ""),
                new(_classicLocalSessionId98 is null ? _baseline.SessionConfig.ReadText("username") : "New Session", ""),
                null, null, [], [], ClassicLocalSessionId98: _classicLocalSessionId98);
            if (saved is not null)
            {
                if (!ClassicRouteEditorSource98.Matches(saved, origin.RouteId, origin.SessionId, origin.SourceSha256) ||
                    saved.ClassicLocalSessionId98 != _classicLocalSessionId98)
                    throw new InvalidDataException("The saved local ownership differs from the open Classic source.");
                SurveyorAuthoring93.ValidateSourceRules(saved, origin);
            }
            _sourceAuthoringFingerprint93 = SurveyorAuthoring93.Hash(JsonSerializer.SerializeToUtf8Bytes(origin, SurveyorAuthoring93.Json));
            Authoring93 = new(saved ?? origin, allowRoute: _allowRoute, allowSession: _allowSession) { GlobalHistoryAttached = true };
            if (_classicLocalSessionId98 is not null && saved?.RuleGraph is not null)
                Authoring93.BindClassicLocalRules98(scene.Assets);
            BindAuthoringWorld93(scene, origin.SourceSha256);
            return;
        }
        if (scene.Assets.NorthbayFirstSave98 is { } firstSave)
        {
            var origin = NorthbayFirstSaveEditor98.Authoring(firstSave, _baseline, saved);
            _sourceAuthoringFingerprint93 = SurveyorAuthoring93.Hash(JsonSerializer.SerializeToUtf8Bytes(origin, SurveyorAuthoring93.Json));
            Authoring93 = new(origin, allowRoute: false, allowSession: true) { GlobalHistoryAttached = true };
            BindAuthoringWorld93(scene, NorthbayFirstSaveState98.ProfileSha);
            RuleMetadataStatus93 = NorthbayFirstSaveEditor98.LaunchRefusal;
            return;
        }
        bool highlandProfile = scene.Assets.AuthoredSession is { } profile &&
            HighlandProfile4Session98.Matches(scene.Assets.MapId, profile.Id);
        byte[] sourceBytes = highlandProfile
            ? TrainzLab.Assets.PreparedLocalVehicleStore98.Read(
                Path.Combine(scene.Assets.AssetsDir, "maps", scene.Assets.MapId, HighlandProfile4Session98.Bank, HighlandAuthoredRules98.EditorSourceFile),
                256 * 1024, HighlandAuthoredRules98.EditorSourceSha)
            : File.ReadAllBytes(scene.Assets.SourceSessionPath);
        string sourceHash=scene.Assets.AuthoredSession?.SourceSha256??throw new InvalidDataException("Exact authored profile source identity is required.");
        byte[]? catalogueBytes=null;string runtimeSession=scene.Assets.AuthoredSession?.Id??"";
        SurveyorRuleGraph93? admittedGraph=null;
        string assets = scene.Assets.AssetsDir;
        string preferredCatalogue = NativeRouteContent111.AuthoredProgramPath98(assets, scene.Assets.MapId, runtimeSession);
        var declared = RouteCatalogues98.AuthoredProfiles98(assets, scene.Assets.MapId);
        string[] catalogues = declared is null ? [preferredCatalogue, Path.Combine(assets, "catalog", "m5", "compiled-sessions.json")] : [preferredCatalogue];
        foreach (string path in catalogues.Distinct(StringComparer.Ordinal))
        {
            if(!File.Exists(path))continue;
            try
            {
                if(new FileInfo(path).Length>32*1024*1024)throw new InvalidDataException("Compiled authoring metadata exceeds its bounded extent.");
                byte[] candidate=File.ReadAllBytes(path);using var catalogue=JsonDocument.Parse(candidate);
                var entries=catalogue.RootElement.GetProperty("sessions").EnumerateArray().Where(e=>e.GetProperty("sessionId").GetString()==runtimeSession).ToArray();
                if(entries.Length!=1)continue;
                if(entries[0].GetProperty("sourceSha256").GetString()!=sourceHash)throw new InvalidDataException("Compiled metadata is for a different selected native source.");
                string root=Path.GetFullPath(scene.Assets.AssetsDir)+Path.DirectorySeparatorChar;
                string data=Path.GetFullPath(Path.Combine(root,entries[0].GetProperty("dataPath").GetString()!));
                if(!data.StartsWith(root,StringComparison.OrdinalIgnoreCase)||data.Contains(".tzarc",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Compiled authoring data escapes its admitted content root or uses an excluded filename.");
                if(new FileInfo(data).Length>8*1024*1024)throw new InvalidDataException("Original rule source exceeds its bounded extent.");
                byte[] exact=File.ReadAllBytes(data);if(SurveyorAuthoring93.Hash(exact)!=entries[0].GetProperty("dataSha256").GetString())throw new InvalidDataException("Original authoring source hash differs from compiled admission.");
                using var candidateSource=JsonDocument.Parse(exact);
                var candidateOriginal=SurveyorAuthoring93.FromSource(_baseline.RouteId.ToString(),_baseline.SessionId.ToString(),sourceHash,_baseline.RouteConfig.ReadText("username"),_baseline.SessionConfig.ReadText("username"),candidateSource.RootElement);
                var candidateGraph=SurveyorRuleStructure93.Admit(candidate,exact,runtimeSession,candidateOriginal);
                if(candidateGraph.RuntimeRouteId!=scene.Assets.MapId)throw new InvalidDataException("Compiled authoring metadata belongs to a different selected route.");
                admittedGraph=candidateGraph;sourceBytes=exact;catalogueBytes=candidate;break;
            }
            catch(Exception error)when(error is IOException or InvalidDataException or JsonException or NotSupportedException or ArgumentException or KeyNotFoundException or InvalidOperationException)
            {RuleMetadataStatus93="Structural/navigation metadata unavailable: "+error.Message;}
        }
        using var source=JsonDocument.Parse(sourceBytes);
        if(source.RootElement.GetProperty("sourceSha256").GetString()!=sourceHash)throw new InvalidDataException("Editor rule source differs from the selected profile.");
        if (highlandProfile && admittedGraph is null)
        {
            // These labels describe the immutable, hash-pinned profile4 records.
            // Presentation alone does not supply a structural or executable rule graph.
            HighlandRetainedRuleRows98 = source.RootElement.GetProperty("semantics").GetProperty("rules").EnumerateArray()
                .Select(row =>
                {
                    string? kuid = row.GetProperty("kuid").GetString();
                    // Verified English asset titles for the exact saved identities.
                    // The authored label stays in the original profile records.
                    string title = kuid switch
                    {
                        "-25:1534:127" => "Driver Setup",
                        "-16:2030:127" => "Control Type",
                        "-25:960:127" => "Weather",
                        "-3:10057:127" => "Driver Command",
                        _ => row.GetProperty("label").GetString()!,
                    };
                    string detail = row.GetProperty("scriptClass").GetString() + "  <kuid:" + kuid + ">";
                    if (row.GetProperty("authority").GetProperty("mode").GetString() == "blocked")
                        detail += "  " + HighlandDriverSetup98.MissingServices;
                    return (title, detail);
                }).ToArray();
        }
        var original=SurveyorAuthoring93.FromSource(_baseline.RouteId.ToString(),_baseline.SessionId.ToString(),sourceHash,
            _baseline.RouteConfig.ReadText("username"),_baseline.SessionConfig.ReadText("username"),source.RootElement);
        if(catalogueBytes is not null&&admittedGraph is{}graph)
        {
            original=original with{RuleGraph=graph};
            RuleMetadataStatus93="Actual original class/program/hierarchy metadata bound for "+runtimeSession;
            if(saved?.RuleGraph is{}savedGraph)
            {
                if(JsonSerializer.Serialize(savedGraph.OriginalEntry)!=JsonSerializer.Serialize(graph.OriginalEntry))throw new InvalidDataException("Saved rule structure does not match its admitted original session/program/source entry.");
            }
            _ruleCatalogueBytes93=catalogueBytes;_ruleSourceBytes93=sourceBytes;_ruleRuntimeSession93=runtimeSession;
        }
        else if(saved?.RuleGraph is not null)throw new InvalidDataException("Saved structural edits need their original admitted compiled metadata; preserve the saved envelope.");
        if (highlandProfile && admittedGraph is null)
        {
            original = original with { HighlandEditorSessionScope98 = _allowSession };
            if (saved is not null)
            {
                if (saved.HighlandEditorSessionScope98 is bool savedScope && savedScope != _allowSession)
                    throw new InvalidDataException("The Highland save belongs to another editor scope.");
                saved = saved with { HighlandEditorSessionScope98 = _allowSession };
            }
        }
        _sourceAuthoringFingerprint93=SurveyorAuthoring93.Hash(JsonSerializer.SerializeToUtf8Bytes(original,SurveyorAuthoring93.Json));
        if(saved is not null)
        {
            saved=SurveyorAuthoring93.RebindLegacySourceRecordIds93(saved,original);
            SurveyorAuthoring93.ValidateSourceRules(saved,original);
        }
        var desired=saved is not null&&saved.RuleGraph is null&&saved.Markers.Length==0?saved with{RuleGraph=original.RuleGraph}:saved??original;
        if(saved is{RuleGraph:null,Markers.Length:>0})RuleMetadataStatus93="Legacy marker records retained; explicitly rebind their canonical targets and rule continuations before play/structural editing.";
        Authoring93=new(desired,_allowRoute,_allowSession){GlobalHistoryAttached=true};
        if(desired.RuleGraph is not null&&catalogueBytes is not null&&_allowSession)Authoring93.BindCompiledRuleMetadata93(catalogueBytes,sourceBytes,runtimeSession);
        BindAuthoringWorld93(scene, sourceHash);
    }

    private void BindAuthoringWorld93(Scene scene,string sourceHash)
    {
        // These are existing canonical profile object keys emitted by the same
        // source feed used by NativeProfileObjects, not names or picked positions.
        var targets=scene.Assets.AuthoredObjects.ToDictionary(o=>"route:"+o.RouteObjectId,o=>new SessionNavigationLocation93(o.SerializedPosition.X,o.SerializedPosition.Y,o.SerializedPosition.Z),StringComparer.Ordinal);
        if(scene.Assets.AuthoredRoute is{}route)
        {
            string mapDirectory=Path.Combine(scene.Assets.AssetsDir,"maps",scene.Assets.MapId);
            if(File.Exists(Path.Combine(mapDirectory,TracksideObjectSource.FileName)))
                foreach(var target in TracksideObjectSource.Load(mapDirectory,route).Objects)
                    if(target.WorldPosition.Length==3)
                    {
                        if(!targets.TryAdd("route:"+target.Id,new(target.WorldPosition[0],target.WorldPosition[1],target.WorldPosition[2])))throw new InvalidDataException("Canonical authoring target identity is duplicated.");
                    }
        }
        if(scene.ViewerSim is{}viewer)
            foreach(var car in viewer.Trains.Where(t=>!t.Consumed).SelectMany(t=>t.Vehicles).Distinct())
            {
                int consist=car.SourceConsistIndex,vehicle=car.SourceVehicleIndex;
                if(consist<0||consist>=scene.Assets.Consists.Count||vehicle<0||vehicle>=scene.Assets.Consists[consist].Vehicles.Count)continue;
                var actual=scene.Assets.Consists[consist].Vehicles[vehicle];
                if(car.AuthoredSeed is not{}seed||seed.ProfileSha256!=sourceHash||seed!=actual.AuthoredSeed)continue;
                // Consume the real existing actor SourceKey; do not duplicate
                // its formatting/index policy or derive an ID from a position.
                var p=actual.Position;
                if(!targets.TryAdd("vehicle:"+car.SourceKey,new(p.X,p.Y,p.Z)))throw new InvalidDataException("Canonical source vehicle target identity is duplicated.");
            }
        Authoring93.BindCanonicalNavigationTargets93(targets);
        Authoring93.BeforeChange+=()=>Ready();
        Authoring93.Changed+=(before,after,label)=>
        {
            var previous=_expected;var current=Capture();
            if(_cursor<_history.Count){_history.RemoveRange(_cursor,_history.Count-_cursor);_routeTrack18.DiscardRedo20();}
            _history.Add(new(Domain.Authoring93,new(previous.RouteLayers,previous.SessionLayers,previous.Fingerprint),new(current.RouteLayers,current.SessionLayers,current.Fingerprint),Selection,Selection,label,BeforeAuthoring93:before,AfterAuthoring93:after));
            _cursor++;if(_history.Count>64){_history.RemoveAt(0);_cursor--;}Observe(current);
        };
    }
}
#endif
