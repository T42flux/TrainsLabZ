"""Use the selected physical root locomotive for the stock Cab camera."""

edit("TrainzLabWindow.CabCamera.cs",
     '''    private void UpdateInteriorCameraCore87()
    {''',
     '''    private TrainVehicle? ResolveDriverInteriorVehicle98(Train? train)
    {
        if (SelectedNativeRouteCameraVehicle() is { } split) return split;
        if (train is not { Vehicles.Count: > 0 }) return null;
        if (_sim is { NativeWorld: not null } world && ReferenceEquals(_activeSelectionSim, world) &&
            _activeSelectedVehicleKey is { } selectedKey &&
            train.Vehicles.FirstOrDefault(v => v.SourceKey == selectedKey) is { } selected &&
            CameraSaveAdmission137.HasAdmittedInterior98(selected, _scene?.Cabs))
            return selected;
        return train.Vehicles.FirstOrDefault(v => v.SourceKey == train.Driver?.VehicleKey)
            ?? train.Vehicles[Math.Clamp(train.FrontVehicleIndex, 0, train.Vehicles.Count - 1)];
    }

    private void UpdateInteriorCameraCore87()
    {''')

edit("TrainzLabWindow.CabCamera.cs",
     '''        TrainVehicle? lead=SelectedNativeRouteCameraVehicle()??train?.Vehicles.FirstOrDefault(v=>v.SourceKey==train.Driver?.VehicleKey)
            ??(train is{Vehicles.Count:>0}?train.Vehicles[Math.Clamp(train.FrontVehicleIndex,0,train.Vehicles.Count-1)]:null);''',
     '''        TrainVehicle? lead = ResolveDriverInteriorVehicle98(train);''')

edit("TrainzLabWindow.Prewarm97f13.cs",
     '''            Train? train = ActiveShellTrain();
            TrainVehicle? lead = SelectedNativeRouteCameraVehicle() ?? train?.Vehicles.FirstOrDefault(v => v.SourceKey == train.Driver?.VehicleKey)
                ?? (train is { Vehicles.Count: > 0 } ? train.Vehicles[Math.Clamp(train.FrontVehicleIndex, 0, train.Vehicles.Count - 1)] : null);''',
     '''            TrainVehicle? lead = ResolveDriverInteriorVehicle98(ActiveShellTrain());''')

edit("CameraSaveAdmission137.cs",
     '''    public static float MinimumFov(SnapshotUi ui,bool exactInteriorOwner)=>''',
     '''    internal static bool HasAdmittedInterior98(TrainVehicle vehicle, TrainzLab.Assets.CabCatalogueSet? cabs)
        => cabs?.RenderAttachments is not null &&
            cabs.CatalogueFor(cabs.InteriorFor(vehicle.Name, vehicle.Spec.Traincar)) is not null;

    public static float MinimumFov(SnapshotUi ui,bool exactInteriorOwner)=>''')

edit("NormalSessionCandidateService.cs",
     '''        if(doc.Ui.CameraMode=="Map view"&&CameraSaveAdmission137.IsInteriorMode(CameraSaveAdmission137.UnderlyingMode(doc.Ui))&&doc.Ui.InteriorLook is not null&&!exactCabOwner137)''',
     '''        if (!exactCabOwner137 && doc.Native is not null && doc.Ui.InteriorLook is { } selectedLook)
        {
            var selection = RestoredCameraSelection149.Prepare(candidate, candidate.Trains, doc);
            if (selection.SavedMiscOwner && !selection.NativeClone && selection.Vehicle == selectedLook.Vehicle &&
                selection.ConsistIndex == doc.Ui.ConsistIndex)
            {
                var selected = candidate.Trains.SelectMany(train => train.Vehicles).Single(car => car.SourceKey == selection.Vehicle);
                exactCabOwner137 = CameraSaveAdmission137.HasAdmittedInterior98(selected, assets.Cabs);
            }
        }
        if(doc.Ui.CameraMode=="Map view"&&CameraSaveAdmission137.IsInteriorMode(CameraSaveAdmission137.UnderlyingMode(doc.Ui))&&doc.Ui.InteriorLook is not null&&!exactCabOwner137)''')
