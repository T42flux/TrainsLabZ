"""Retain imported train identities in the draw and cab checkpoint paths."""

edit("Scene.QuickDrive.cs",
    '''            Vehicles=vehicles.Select(car=>new ConsistVehicleData{Name=car.Name,TraincarKuid=car.SourceTraincarKuid, // build97-fix10: LOD needs the asset''',
    '''            Vehicles=vehicles.Select(car=>new ConsistVehicleData{Name=car.Name,
                TraincarKuid=car.SourceTraincarKuid ?? (car.Spec.Source == "prepared-local-vehicle" ? car.Spec.Traincar : null),''')

edit("GslHost.InProcessRequestCheckpoint83.cs",
    '''            ?TrainzLab.Assets.VehicleRenderAttachments.Load(Path.Combine(attachmentsCandidate.Assets.AssetsDir,"catalog","vehicle_render_attachments.json")):null;''',
    '''            ? attachmentsCandidate.Assets.Cabs?.RenderAttachments ?? TrainzLab.Assets.VehicleRenderAttachments.Load(
                Path.Combine(attachmentsCandidate.Assets.AssetsDir, "catalog", "vehicle_render_attachments.json"))
            : null;''')
