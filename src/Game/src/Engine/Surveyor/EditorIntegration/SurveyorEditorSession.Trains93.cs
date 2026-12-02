#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorSession
{
    private NativeTrainAuthoring93? _nativeTrains93;
    private NativeAuthoredRouteBinding? _trainRoute93;
    private IReadOnlyDictionary<string,QuickDriveVehicleTemplate>? _trainModels93;
    private IReadOnlyList<NativeTrainStock93> _installedStockPalette98 = Array.Empty<NativeTrainStock93>();
    private readonly Dictionary<string, (QuickDriveSavedConsist Source, NativeTrainStockKey93[] Members)> _installedConsists98 =
        new(StringComparer.Ordinal);
    internal IEnumerable<QuickDriveSavedConsist> InstalledConsists98 => _installedConsists98.Values.Select(row => row.Source);
    internal bool CanGetTrainVehicle98(NativeEditorVehicle93 vehicle) =>
        (LayerFlagsCached97f10(vehicle.Layer) & 6) == 0;

    internal string? FindInstalledConsist98(NativeEditorTrain93 train)
    {
        // ANG1 0x491108 compares the consist in forward order, including each car's facing.
        foreach (var (template, members) in _installedConsists98.Values)
        {
            if (members.Length != train.Vehicles.Count) continue;
            if (Enumerable.Range(0, members.Length).All(index =>
                _nativeTrains93!.StockVehicle98(members[index]).Resource == train.Vehicles[index].Resource &&
                template.Vehicles[index].Facing == !train.Vehicles[index].Reversed))
                return template.Kuid;
        }
        return null;
    }

    public IReadOnlyList<NativeEditorTrain93> NativeTrainTemplates93=>_nativeTrains93?.Templates??System.Array.Empty<NativeEditorTrain93>();
    private NativeTrainAuthoring93? _trainListOwnerUi93;
    private long _trainListRevisionUi93=-1;
    private IReadOnlyList<NativeEditorTrain93> _trainListUi93=Array.Empty<NativeEditorTrain93>();
    public IReadOnlyList<NativeEditorTrain93> NativeTrains93
    {
        get
        {
            if (_highlandRoster98 is { } highland) return highland.EditorTrains();
            if(_nativeTrains93 is null)return Array.Empty<NativeEditorTrain93>();
            if(!ReferenceEquals(_trainListOwnerUi93,_nativeTrains93)||_trainListRevisionUi93!=_nativeTrains93.Revision)
            {_trainListUi93=_nativeTrains93.Trains;_trainListOwnerUi93=_nativeTrains93;_trainListRevisionUi93=_nativeTrains93.Revision;}
            return _trainListUi93;
        }
    }
    public void BindNativeTrainAuthoring93(NativeAuthoredRouteBinding actualCurrentRoute,IReadOnlyDictionary<string,QuickDriveVehicleTemplate> actualModels,NativeTrainAuthoringSave93? saved=null,IReadOnlyList<NativeTrainStockSource93>? installedStock=null)
    {
        Ready();if(_nativeTrains93 is not null)throw new InvalidOperationException("Native editor train owner is already bound.");
        if(actualCurrentRoute.Source.Sha256!=CurrentSource20.TrkSha256)throw new InvalidDataException("Native editor train placement route differs from its actual current source.");
        var owner=new NativeTrainAuthoring93(_originalTrainRoute93,_originalTrainProfile93,_baseline.RouteOnly98,LocalSessionTrains98);
        if(installedStock is not null)owner.AdmitInstalledStock93(installedStock);
        if(saved is not null)owner.Reopen(saved,_trainLayers19.Encode(),_profileTrains20.Encode());
        else owner.AdoptLayerOnly93(_trainLayers19.Encode(),_profileTrains20.Encode());
        _nativeTrains93=owner;_trainRoute93=actualCurrentRoute;_trainModels93=actualModels;
        static string Identity(NativeTrainStock93 s) => $"{s.Vehicle.Resource.User}:{s.Vehicle.Resource.Content}";
        _installedStockPalette98 = owner.InstalledPaletteFrames98().Where(row =>
            actualModels.TryGetValue(Identity(row), out var model) && model.Parts.Count > 0 &&
            model.Spec.Source != "fallback" && model.Spec.Engine is not null && model.Spec.Traincar == model.Kuid).ToArray();
        string path = Path.Combine(_actualScene18.Assets.AssetsDir, "catalog", "quickdrive_consists.json");
        if (File.Exists(path))
        {
            var stock = _installedStockPalette98.GroupBy(Identity, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First().Key, StringComparer.Ordinal);
            foreach (var source in QuickDriveConsistCatalog.Load(path).Where(row => row.SurveyorOrder >= 0)
                .OrderBy(row => row.SurveyorOrder))
            {
                if (!source.Vehicles.All(vehicle => stock.ContainsKey(vehicle.Kuid))) continue;
                _installedConsists98.Add(source.Kuid, (source, source.Vehicles.Select(vehicle => stock[vehicle.Kuid]).ToArray()));
            }
        }
        var local = _actualScene18.Assets.LocalAddons98.Consists;
        if (local.Count == 0) return;
        var sources = _installedConsists98.Values.Select(row => row.Source.SourceSha256).ToHashSet(StringComparer.Ordinal);
        foreach (var bound in SurveyorLocalConsistPalette98.Bind(local.Values, _installedStockPalette98, actualModels))
            if (!sources.Contains(bound.Source.SourceSha256))
                _installedConsists98.TryAdd(bound.Source.Kuid, bound);
    }
    public IReadOnlyList<NativeTrainStock93> NativeStockPalette93 => _installedStockPalette98;

    internal string? NativeStockInitialCargoText98(Native.SurveyorNativeKuid resource) =>
        _actualScene18.Assets.PreparedVehicles98.SingleOrDefault(vehicle => vehicle.Resource == resource)?.InitialCargoText98;

    internal NativeEditorTrainKey93 PlaceInstalledConsist98(string kuid, NativeTrackCoordinate front, byte layer, bool reverse)
    {
        RequireTrainRoute93();
        Destination(layer >= 128, layer);
        var (source, members) = _installedConsists98[kuid];
        var description = StockPlanDescription93(members);
        var names = CurrentVehicleNames98();
        var descriptor = description with { Vehicles = description.Vehicles.Select((vehicle, index) =>
            vehicle with { Reversed = !source.Vehicles[index].Facing, Name = DefaultVehicleName98(vehicle, names) }).ToArray() };
        var plan = NativeTrainPlacement93.Plan(descriptor, _trainRoute93!, _trainModels93!, front, layer, reverse);
        RequireUnoccupiedTrainPlacement98(plan, descriptor.Vehicles.Select(vehicle => vehicle.Resource).ToArray());
        NativeEditorTrainKey93 key = default;
        ChangeNativeTrain93("Place installed consist", () => key = _nativeTrains93!.AddInstalledConsist98(members,
            layer >= 128, layer, plan));
        return key;
    }
    public bool CanComposeNativeTrain93(NativeEditorTrainKey93 key)=>_nativeTrains93?.CanComposeStock93(key)==true;
    private NativeEditorTrain93 StockPlanDescription93(IReadOnlyList<NativeTrainStockKey93> members)
    {
        var rows=members.Select((key,i)=>_nativeTrains93!.StockVehicle98(key) with{Ordinal=i}).ToArray();
        return new(default,"placement-descriptors-only",rows,0);
    }
    public NativeEditorTrainKey93 PlaceNativeStock93(NativeTrainStockKey93 stock,NativeTrackCoordinate front,byte layer,bool reverse=false)
    {
        RequireTrainRoute93();
        Destination(layer >= 128, layer);
        var incoming = _nativeTrains93!.StockVehicle98(stock);
        var incomingModel = _trainModels93![$"{incoming.Resource.User}:{incoming.Resource.Content}"];
        // Train_Add uses the incoming vehicle's half length plus five metres
        // when testing a nearby exposed end. Walk the rail to the contact.
        float reach = .5f * (incomingModel.Offsets.FrontCoupler + incomingModel.Offsets.RearCoupler) + 5f;
        float nearestEnd = reach;
        (NativeEditorTrainKey93 Key, bool Head)? attach = null;
        foreach (var train in NativeTrains93)
        {
            if (train.Key.Session != (layer >= 128) || train.Vehicles.Count == 0 || IsRetainedOriginalConsist98(train.Key) ||
                train.Vehicles.Any(vehicle => (_layers.EffectiveFlags(vehicle.Layer) & 6) != 0)) continue;
            Consider(train, false);
            Consider(train, true);
        }
        if (attach is { } contact)
        {
            CoupleSurveyorStock98(contact.Key, stock, layer, reverse, contact.Head);
            return contact.Key;
        }

        void Consider(NativeEditorTrain93 train, bool head)
        {
            var car = head ? train.Vehicles[0] : train.Vehicles[^1];
            if (StockContactPlane98(car, head) is not { } plane ||
                !TryRailContactDistance98(plane, front, reach, out float distance, out _) ||
                (head ? distance : -distance) < -.5f * incomingModel.Spec.MaxCouplerGap ||
                MathF.Abs(distance) >= nearestEnd || !_nativeTrains93.CanComposeStock93(train.Key)) return;
            nearestEnd = MathF.Abs(distance);
            attach = (train.Key, head);
        }
        return PlaceFreeNativeStock98(stock, front, layer, reverse, incoming.Resource);
    }

    private NativeEditorTrainKey93 PlaceFreeNativeStock98(NativeTrainStockKey93 stock, NativeTrackCoordinate front,
        byte layer, bool reverse, Native.SurveyorNativeKuid resource, bool physicalEnds = false)
    {
        string name = DefaultVehicleName98(_nativeTrains93!.StockVehicle98(stock), CurrentVehicleNames98());
        var plan = NativeTrainPlacement93.Plan(StockPlanDescription93(new[] { stock }), _trainRoute93!, _trainModels93!,
            front, layer, reverse, firstName: name, physicalEnds98: physicalEnds);
        RequireUnoccupiedTrainPlacement98(plan, new[] { resource });
        NativeEditorTrainKey93 key = default;
        ChangeNativeTrain93("Place native stock vehicle",()=>key=_nativeTrains93!.AddStock93(stock,layer>=128,layer,plan));return key;
    }
    private NativeTrackCoordinate NativeTrainFront93(NativeEditorTrain93 train)
    {
        var first=train.Vehicles[0];var coordinate=first.Coordinate;
        if(first.Reversed){if(!_trainRoute93!.Route.TryLength(coordinate.Edge,out float length))throw new InvalidDataException("Native train head is not on the current route.");coordinate=coordinate with{Distance=length-coordinate.Distance,Flipped=!coordinate.Flipped};}
        var model=_trainModels93![$"{first.Resource.User}:{first.Resource.Content}"];
        var advanced=NativeTrackTraversal.Advance(_trainRoute93!.Route,coordinate,model.Offsets.FrontCoupler);if(!advanced.Completed)throw new InvalidDataException("Native train head front plane is outside the current route.");return advanced.Coordinate;
    }
    public void AddNativeStockVehicle93(NativeEditorTrainKey93 train,NativeTrainStockKey93 stock,byte layer)
        => AddNativeStockVehicle97f11(train, stock, layer, false);

    private void AddNativeStockVehicle97f11(NativeEditorTrainKey93 train, NativeTrainStockKey93 stock, byte layer, bool reverseStock)
    {
        CoupleSurveyorStock98(train, stock, layer, reverseStock, false);
    }
    public void RemoveNativeTrainVehicle93(NativeEditorTrainKey93 train, int ordinal)
        => DeleteNativeTrainVehicle98(train, ordinal);
    private void RequireTrainRoute93()
    {Ready();RefreshNativeTrainRouteUi93();if(_nativeTrains93 is null||_trainRoute93?.Source.Sha256!=CurrentSource20.TrkSha256||_trainModels93 is null||PublishNativeTrainPreview93 is null)throw new InvalidOperationException("Bind the real current editor native route, original model brokers and actual Scene publisher before train editing.");}
    internal NativeTrackCoordinate? PickStockAdd98(SceneIntegration.SurveyorWorldRay ray, Camera? camera,
        OpenTK.Mathematics.Vector2 viewport, byte layerLimit, out bool aboveLayer)
    {
        aboveLayer = false;
        if (camera is null || viewport.X <= 0 || viewport.Y <= 0)
            return PickNativeTrainFrontPlane93(ray);
        RequireTrainRoute93();
        if (PickTerrain96(ray)?.Position is not { } ground) return null;

        // ANG1 Train_Add projects the terrain hit and chooses an eligible rail
        // sample in screen space, even when a vehicle obscures the rail.
        var packet = CurrentSource20;
        var compositeParents = packet.Source!.CompositeParents.Values.ToHashSet();
        var owners = packet.NativeCurves.Keys.Where(owner => !compositeParents.Contains(owner) &&
            _trainRoute93!.Route.TryLength(checked((int)owner), out _));
        var eligible = _trackBanks20.LayerReferences().Where(row => row.Layer <= layerLimit)
            .Select(row => row.Id).ToHashSet();
        var picked = PickTracksideProjected98(ground, camera, viewport, 0,
            owners.Where(eligible.Contains));
        if (picked is not { } rail)
        {
            aboveLayer = PickTracksideProjected98(ground, camera, viewport, 0, owners) is not null;
            return null;
        }
        int edge = checked((int)rail.Owner);
        return _trainRoute93!.Route.TryLength(edge, out float length)
            ? new NativeTrackCoordinate(edge, Math.Clamp(rail.Arc, 0, length), true) : null;
    }

    public NativeTrackCoordinate? PickNativeTrainFrontPlane93(SceneIntegration.SurveyorWorldRay actualRay)
    {
        RequireTrainRoute93();
        actualRay = actualRay.Normalized();
        var links = CurrentSource20.Links;
        uint? handle = PickPublishedTrackStretch98(actualRay, candidate =>
            links.TryGetValue(candidate, out var link) && _actualScene18.Assets.SplineAssets.TryGetValue(link.Kuid, out var asset) &&
            NativeTopologyGraph93.SourceClass93(_actualScene18.Assets, link, asset) == "rail");
        if (handle is not uint id || !_trainRoute93!.Route.TryLength((int)id, out float length)) return null;
        float best=0,bestCost=float.PositiveInfinity;
        float Cost(float arc)
        {var p=_trainRoute93.Route.Position(new((int)id,arc,true));var v=p-actualRay.Origin;float along=OpenTK.Mathematics.Vector3.Dot(v,actualRay.Direction);if(along<0)return float.PositiveInfinity;return (v-actualRay.Direction*along).LengthSquared;}
        int samples=Math.Max(32,(int)MathF.Ceiling(length/2));for(int i=0;i<=samples;i++){float arc=length*i/samples,cost=Cost(arc);if(cost<bestCost){best=arc;bestCost=cost;}}
        float lo=Math.Max(0,best-length/samples),hi=Math.Min(length,best+length/samples);for(int i=0;i<18;i++){float a=lo+(hi-lo)/3,b=hi-(hi-lo)/3;if(Cost(a)<Cost(b))hi=b;else lo=a;}
        return new((int)id,(lo+hi)*.5f,true);
    }
    public NativeEditorTrainKey93 PlaceNativeTrain93(NativeEditorTrainKey93 template,NativeTrackCoordinate actualFrontPlane,byte layer,bool reverse=false)
    {
        RequireTrainRoute93();Destination(layer>=128,layer);var selected=_nativeTrains93!.Templates.Single(t=>t.Key==template);var edits=NativeTrainPlacement93.Plan(selected,_trainRoute93!,_trainModels93!,actualFrontPlane,layer,reverse);
        RequireUnoccupiedTrainPlacement98(edits,selected.Vehicles.Select(vehicle=>vehicle.Resource).ToArray());
        NativeEditorTrainKey93 result=default;ChangeNativeTrain93("Place native train",()=>result=_nativeTrains93.Add(template,layer>=128,layer,edits));return result;
    }
    public void MoveNativeTrain93(NativeEditorTrainKey93 train,NativeTrackCoordinate actualFrontPlane,byte layer,bool reverse=false)
    {
        if (_highlandRoster98 is not null)
        {
            Destination(train.Session, layer);
            MoveHighlandTrainFromFront98(train, actualFrontPlane, reverse);
            return;
        }
        RequireTrainRoute93();
        NativeTrainEditableUi93(train);
        Destination(train.Session, layer);
        var selected = _nativeTrains93!.Trains.Single(t => t.Key == train);
        var edits = NativeTrainPlacement93.Plan(selected, _trainRoute93!, _trainModels93!, actualFrontPlane, layer, reverse)
            .Select((edit, index) => edit with { Layer = selected.Vehicles[index].Layer }).ToArray();
        RequireUnoccupiedTrainPlacement98(edits, selected.Vehicles.Select(vehicle => vehicle.Resource).ToArray(), train);
        ChangeNativeTrain93("Move/orient native train", () => _nativeTrains93.Edit(train, edits));
    }
    public void RenameNativeTrainVehicle93(NativeEditorTrainKey93 train,int ordinal,string name)
    {
        var selected = CurrentTrainVehicle98(train, ordinal);
        if (selected.Vehicles[ordinal].Name == name) return;
        var edits = NativeTrainEdits93(selected);
        edits[ordinal] = edits[ordinal] with { Name = name };
        ChangeNativeTrain93("Name native vehicle", () => _nativeTrains93!.Edit(train, edits));
    }
    public void SetNativeTrainRunningNumber98(NativeEditorTrainKey93 train, int ordinal, string number)
    {
        var selected = CurrentTrainVehicle98(train, ordinal);
        var frame = selected.Vehicles[ordinal];
        if (frame.RunningNumber98 is null || !_actualScene18.Assets.PreparedVehicles98.Any(vehicle =>
                vehicle.Resource == frame.Resource && vehicle.AlphaNumbers98 is not null))
            throw new InvalidOperationException("This vehicle has no admitted running-number edit owner.");
        if (number.Length > 6 || number.Any(digit => !char.IsAsciiDigit(digit)))
            throw new ArgumentException("Enter up to six digits for the original road number.");
        if (frame.RunningNumber98 == number) return;
        var edits = NativeTrainEdits93(selected);
        edits[ordinal] = edits[ordinal] with { RunningNumber98 = number };
        ChangeNativeTrain93("Change vehicle running number", () => _nativeTrains93!.Edit(train, edits));
    }

    private NativeTrainVehicleEdit93[] NativeTrainEdits93(NativeEditorTrain93 train)
    {
        var bank=new NativeTrainAuthoringBank93(train.Key.Session?_nativeTrains93!.ProfileBytes():_nativeTrains93!.RouteBytes(),
            train.Key.Session,absentProfile98:false,localSessionTrains98:train.Key.Session && LocalSessionTrains98);
        byte[] raw=bank.Record(train.Key.Id);
        return train.Vehicles.Select(v=>
        {
            int p=v.ActorOffset+1;var position=new Native.SurveyorNativeCoordinate(System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(raw.AsSpan(p,2)),System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(raw.AsSpan(p+2,2)),NativeTrainAuthoringBank93.U(raw,p+4),NativeTrainAuthoringBank93.U(raw,p+8),NativeTrainAuthoringBank93.U(raw,p+12));return new NativeTrainVehicleEdit93(v.Ordinal,v.Name,v.Layer,v.Coordinate,position,NativeTrainAuthoringBank93.U(raw,v.ActorOffset+17),v.Reversed) { RunningNumber98 = v.RunningNumber98 };
        }).ToArray();
    }
    public void DeleteNativeTrain93(NativeEditorTrainKey93 train)
    {RequireTrainRoute93();NativeTrainEditableUi93(train);ChangeNativeTrain93("Delete native train",()=>_nativeTrains93!.Delete(train));}
    public void UndoNativeTrain93()=>Undo();
    public void RedoNativeTrain93()=>Redo();
    private void PublishNativeTrainSource93()
    {
        var owner=_nativeTrains93!;
        // Replace the layer-field readers with readers over the ACTUAL newly
        // authored bytes. PrepareSave must validate the typed construction
        // receipt instead of applying the obsolete layer-only population law.
        _trainLayers19=new(owner.RouteBytes());_profileTrains20=OpenProfileTrainLayers98(owner.ProfileBytes());
        Authoring93.AssignNativeTrainAuthority93(owner.CaptureAuthority());
        if(PublishNativeTrainPreview93 is{} actualPublisher){actualPublisher(owner.CaptureAuthority(),owner.RouteBytes(),owner.ProfileBytes());return;}
        throw new InvalidOperationException("The actual native train Scene publisher is not bound.");
    }
    private sealed record NativeTrainFrame93(int Before,int After,NativeTrainAuthoringSave93? BeforeAuthority,NativeTrainAuthoringSave93? AfterAuthority);
    private readonly Dictionary<Frame,NativeTrainFrame93> _nativeTrainFrames93=new();
    public Action<NativeTrainAuthoringSave93,byte[],byte[]>? PublishNativeTrainPreview93 {get;set;}
    private void ChangeNativeTrain93(string label,Action change)
    {
        Ready();var before=_expected;int position=_nativeTrains93!.HistoryPosition93;var checkpoint=_nativeTrains93.CaptureCheckpoint93();var selection=Selection;
        var priorAuthority=Authoring93.Snapshot().TrainAuthoring93;
        try
        {
            change();PublishNativeTrainSource93();var after=Capture();
            if(_cursor<_history.Count)_history.RemoveRange(_cursor,_history.Count-_cursor);
            var frame=new Frame(Domain.TrainAuthoring93,new(before.RouteLayers,before.SessionLayers,before.Fingerprint),new(after.RouteLayers,after.SessionLayers,after.Fingerprint),selection,Selection,label);
            _nativeTrainFrames93.Add(frame,new(position,_nativeTrains93.HistoryPosition93,priorAuthority,Authoring93.Snapshot().TrainAuthoring93));_history.Add(frame);_cursor++;
            if(_history.Count>64){_history.RemoveAt(0);_cursor--;}
            foreach(var retained in _nativeTrainFrames93.Keys.Where(f=>!_history.Contains(f)).ToArray())_nativeTrainFrames93.Remove(retained);
            Observe(after);
        }
        catch(Exception error)
        {
            try{_nativeTrains93.RestoreCheckpoint93(checkpoint);PublishNativeTrainSource93();Authoring93.AssignNativeTrainAuthority93(priorAuthority);Observe(Capture());}
            catch(Exception rollback){throw new AggregateException("Native train edit and its exact checkpoint/preview restoration failed.",error,rollback);}
            throw;
        }
        Publish();
    }
    private void ReplayNativeTrain93(Frame frame,bool redo)
    {var state=_nativeTrainFrames93[frame];_nativeTrains93!.RestoreHistoryPosition93(redo?state.After:state.Before);PublishNativeTrainSource93();Authoring93.AssignNativeTrainAuthority93(redo?state.AfterAuthority:state.BeforeAuthority);}
    private sealed record NativeTrainMerge93(NativeTrainAuthoring93.Checkpoint93 Checkpoint,int Position,NativeTrainAuthoringSave93? Authority);
    private NativeTrainMerge93? BeginNativeTrainLayerMerge93()=>_nativeTrains93 is null?null:new(_nativeTrains93.CaptureCheckpoint93(),_nativeTrains93.HistoryPosition93,Authoring93.Snapshot().TrainAuthoring93);
    private void EndNativeTrainLayerMerge93(Frame actualFrame,NativeTrainMerge93? before)
    {
        if(_nativeTrains93 is null||before is null)return;
        _nativeTrainFrames93[actualFrame]=new(before.Position,_nativeTrains93.HistoryPosition93,before.Authority,Authoring93.Snapshot().TrainAuthoring93);
    }
    private void CancelNativeTrainLayerMerge93(NativeTrainMerge93? before)
    {if(_nativeTrains93 is null||before is null)return;_nativeTrains93.RestoreCheckpoint93(before.Checkpoint);Authoring93.AssignNativeTrainAuthority93(before.Authority);}
    private void RestoreNativeTrainLayerMerge93(Frame actualFrame,bool redo)
    {
        if (_nativeTrains93 is null || !_nativeTrainFrames93.TryGetValue(actualFrame, out var state)) return;
        _nativeTrains93.RestoreHistoryPosition93(redo ? state.After : state.Before);
        Authoring93.AssignNativeTrainAuthority93(redo ? state.AfterAuthority : state.BeforeAuthority);
    }
    public NativeTrainAuthoringSave93? CaptureNativeTrainAuthority93()=>_nativeTrains93?.CaptureAuthority();
    private bool ValidateNativeTrainSave93(byte[] actualRoute,byte[] actualProfile)
    {
        if(_nativeTrains93 is not null){_nativeTrains93.ValidateCurrent(actualRoute,actualProfile);return true;}
        if(_savedTrainAuthority93 is null)return false;
        _=new NativeEditorTrainHydration93(_originalTrainRoute93,_originalTrainProfile93,_savedTrainAuthority93,actualRoute,actualProfile,_installedTrainStockUi93,null,_baseline.RouteOnly98,LocalSessionTrains98);return true;
    }
}
#endif
