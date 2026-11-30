"""Use the same source attachment catalogue for cab rendering, live controls and restore."""

edit("TrainSim.NativeCabControls.cs",
    '''        cabControlAttachments=VehicleRenderAttachments.Load(Path.Combine(catalog,"vehicle_render_attachments.json"));''',
    '''        cabControlAttachments = assets.Cabs?.RenderAttachments ??
            VehicleRenderAttachments.Load(Path.Combine(catalog, "vehicle_render_attachments.json"));''')

edit("TrainSim.NativeCabControls.cs",
    '''        var attachments=VehicleRenderAttachments.Load(Path.Combine(catalog,"vehicle_render_attachments.json"));''',
    '''        var attachments = assets.Cabs?.RenderAttachments ??
            VehicleRenderAttachments.Load(Path.Combine(catalog, "vehicle_render_attachments.json"));''')
