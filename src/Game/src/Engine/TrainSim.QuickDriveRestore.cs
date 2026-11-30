using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    /// <summary>Rebuild package-owned model/spec containers in an unpublished
    /// restore candidate before ordinary snapshot membership lookup. This does
    /// not apply an initial track position or allocate native identities.</summary>
    public void ReconstructQuickDriveTemplates(SceneAssets assets,IReadOnlyList<NativeQuickDrivePlacementOrigin> origins)
    {
        if(NativeWorld is not null||AuthoredGeometry is not null||_quickDriveOrigins.Count!=0)
            throw new InvalidOperationException("QuickDrive reconstruction requires a fresh unpublished restore candidate.");
        if(origins.Count==0)return;
        var consists=QuickDriveConsistCatalog.Load(Path.Combine(assets.AssetsDir,"catalog","quickdrive_consists.json"));
        var models=QuickDriveVehicleTemplates.Load(assets,Path.Combine(assets.AssetsDir,"catalog","quickdrive_vehicle_templates.json"));
        var sourceCars=Trains.SelectMany(t=>t.Vehicles).ToDictionary(c=>c.SourceKey,StringComparer.Ordinal);
        var sourceKeys=sourceCars.Keys.ToHashSet(StringComparer.Ordinal);
        var groups=new List<(Train Train,NativeQuickDrivePlacementOrigin Origin)>();
        var indices=new HashSet<int>();
        var trackClassSource = ReadQuickDriveTrackClassSource07(assets);
        foreach(var origin in origins.OrderBy(o=>o.SourceConsistIndex))
        {
            if(origin.ClassMarker!=QuickDriveTrackClass07(trackClassSource,origin.ClickedFrontPlane))
                throw new InvalidDataException("Saved placement class differs from its original clicked-track source byte.");
            QuickDriveSavedConsist? consist=null;
            QuickDriveRouteVehicle[]? routeVehicles=null;
            IReadOnlyList<QuickDriveSavedVehicle> expected;
            string expectedHash,name;
            if(origin.User is{} user)
            {
                if(origin.Route is not null||origin.Recipe is not null||origin.ConsistKuid.Length!=0)
                    throw new InvalidDataException("User definition cannot masquerade as an installed consist, route clone or portal recipe.");
                user.ValidateModelCatalog(File.ReadAllBytes(Path.Combine(assets.AssetsDir,"catalog","quickdrive_vehicle_templates.json")));
                user.ValidatePreparedModels98(assets);
                expected=origin.Forward?user.Vehicles:user.Vehicles.Reverse().ToArray();
                expectedHash=user.DefinitionSha256;name=user.Name;
            }
            else if(origin.Recipe is{} recipe)
            {
                if(origin.Route is not null||origin.ConsistKuid.Length!=0||!origin.Forward)throw new InvalidDataException("Recipe origin cannot masquerade as a consist or route clone.");
                recipe.ValidateModelCatalog(File.ReadAllBytes(Path.Combine(assets.AssetsDir,"catalog","quickdrive_vehicle_templates.json")));
                expected=new[]{new QuickDriveSavedVehicle(recipe.ModelKuid,true)};
                expectedHash=recipe.DescriptorSha256;name="Portal recipe";
            }
            else if(origin.Route is{} route)
            {
                route.Validate(origin.SourceConsistIndex);
                if(origin.ConsistKuid.Length!=0)throw new InvalidDataException("A captured route consist cannot claim an installed consist KUID.");
                routeVehicles=(origin.Forward?route.Vehicles:route.Vehicles.Reverse()).ToArray();
                expected=routeVehicles.Select(v=>new QuickDriveSavedVehicle(v.Kuid,v.Facing)).ToArray();
                expectedHash=route.DescriptorSha256;name=route.Name;
            }
            else
            {
                consist=consists.SingleOrDefault(c=>c.Kuid==origin.ConsistKuid)
                    ??throw new InvalidDataException("Saved QuickDrive consist asset is not installed.");
                expected=origin.Forward?consist.Vehicles:consist.Vehicles.Reverse().ToArray();
                expectedHash=consist.SourceSha256;name=consist.Name;
            }
            if(!indices.Add(origin.SourceConsistIndex)||origin.SourceConsistIndex<assets.Consists.Count||
                origin.SourceSha256!=expectedHash||!origin.Descriptors.SequenceEqual(expected))
                throw new InvalidDataException("Saved QuickDrive template provenance/order differs from the original consist asset.");
            var cars=new List<TrainVehicle>();
            for(int i=0;i<origin.Descriptors.Count;i++)
            {
                var descriptor=origin.Descriptors[i];
                QuickDriveVehicleTemplate? model;
                if(routeVehicles is not null)
                {
                    if(!sourceCars.TryGetValue(routeVehicles[i].SourceVehicleKey,out var parent)||parent.Spec.Traincar!=descriptor.Kuid||
                        parent.Spec.Source=="fallback"||parent.SourceParts.Count==0)
                        throw new InvalidDataException("Saved route-clone parent original model is unavailable: "+routeVehicles[i].SourceVehicleKey);
                    model=new(parent.Spec.Traincar,parent.Name,parent.Spec,parent.SourceParts,NativeProductionVehicleInputs.Spans(parent));
                }
                else models.TryGetValue(descriptor.Kuid,out model);
                if (model is null || model.Spec.Traincar != descriptor.Kuid ||
                    model.PreparedResource98.HasValue && !assets.MatchesPreparedVehicle98(descriptor))
                    throw new InvalidDataException("Saved QuickDrive vehicle model/physics identity is unavailable: " + descriptor.Kuid);
                var(front,rear)=VehicleContactSpan.Select(model.Parts);
                var car=new TrainVehicle{Name=model.Name+" ["+origin.SourceConsistIndex+":"+i+"]",
                    SourceConsistIndex=origin.SourceConsistIndex,SourceVehicleIndex=i,AuthoredSeed=null,
                    Length=model.Offsets.FrontCoupler+model.Offsets.RearCoupler,Reversed=!descriptor.Facing,
                    Spec=model.Spec,SourceParts=model.Parts,ContactFrontZ=front?.Offset.Z,ContactRearZ=rear?.Offset.Z,
                    OriginalCouplerOffsets=new(model.Offsets.FrontCoupler,model.Offsets.RearCoupler)};
                if(!sourceKeys.Add(car.SourceKey))throw new InvalidDataException("Saved QuickDrive source identity collides with a loaded car.");
                sourceCars.Add(car.SourceKey,car);
                cars.Add(car);
            }
            var train=new Train(Network){Name=name,ConsistIndex=origin.SourceConsistIndex,Vehicles=cars,
                BindProjectionError=0,BindReconstructionError=0};
            train.RecomputePhysics();groups.Add((train,origin));
        }
        foreach(var group in groups)
        {
            Trains.Add(group.Train);
            foreach(var car in group.Train.Vehicles)_quickDriveOrigins.Add(car,group.Origin);
        }
    }

    /// <summary>Use only current saved native coordinates. Immutable offsets
    /// come from the validated installed template, never from a fabricated
    /// source-profile seed or from a fitted render pose.</summary>
    public IReadOnlyList<NativeAuthoredVehicleBinding> CreateRestoredQuickDriveBindings(SnapshotNativeContinuation snapshot)
    {
        if(AuthoredGeometry is not null)throw new InvalidOperationException("Retain existing geometry owners.");
        var rows=snapshot.Vehicles.ToDictionary(v=>v.Id,StringComparer.Ordinal);
        var result=new List<NativeAuthoredVehicleBinding>();
        foreach(var car in Trains.SelectMany(t=>t.Vehicles).Where(c=>c.AuthoredSeed is null))
        {
            if(!ValidateQuickDriveVehicleOrigin(car)||!rows.TryGetValue(car.SourceKey,out var saved))
                throw new InvalidDataException("Saved new vehicle lacks validated original-template/current-coordinate provenance.");
            var offsets=NativeProductionVehicleInputs.Spans(car);
            var live=new[]{offsets.FrontCoupler,offsets.RearCoupler,offsets.Bogie0,offsets.Bogie1};
            if(!live.Select(BitConverter.SingleToUInt32Bits).SequenceEqual(saved.Offsets.Select(BitConverter.SingleToUInt32Bits)))
                throw new InvalidDataException("Saved QuickDrive spans differ from the installed original model.");
            var motion=new NativeMotionVehicle{Id=car.SourceKey,MassKg=car.Spec.MassKg,SlackMeters=car.Spec.MaxCouplerGap,
                HasControls=car.Dynamics is not null,HasPhysics=car.Dynamics is not null,HasManager=true};
            var owner=new NativeSourceVehicleGeometry.Vehicle{Motion=motion,Offsets=offsets,
                Coordinate=new(saved.Coordinate.Edge,saved.Coordinate.Distance,saved.Coordinate.Flipped)};
            result.Add(new(car,owner,AuthoredSeedCoordinateKind.Raw));
        }
        return result.AsReadOnly();
    }
}

public sealed partial class NativeProductionVehicleInputs
{
    public NativeProductionVehicleInputs WithRestoredQuickDriveBindings(IReadOnlyList<NativeAuthoredVehicleBinding> additional,
        SnapshotNativeContinuation snapshot)
    {
        var rows=snapshot.Vehicles.ToDictionary(v=>v.Id,StringComparer.Ordinal);
        var bindings=Bindings.Concat(additional).ToArray();
        if(bindings.Select(b=>b.Vehicle).Distinct().Count()!=bindings.Length||
            bindings.Select(b=>b.Vehicle.SourceKey).Distinct(StringComparer.Ordinal).Count()!=bindings.Length)
            throw new InvalidDataException("Duplicate authored/template restore identity.");
        var orientation=ControlOrientation.ToDictionary(p=>p.Key,p=>p.Value);
        foreach(var binding in additional)
        {
            if(!rows.TryGetValue(binding.Vehicle.SourceKey,out var row)||row.PhysicalOrientation>1)
                throw new InvalidDataException("Saved QuickDrive vehicle has no original physical orientation byte.");
            orientation.Add(binding.Vehicle,row.PhysicalOrientation);
        }
        return new(bindings,orientation);
    }
}
