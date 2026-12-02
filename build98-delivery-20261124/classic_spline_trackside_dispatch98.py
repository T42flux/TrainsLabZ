"""Use the shared native geometry preparation for raw rail, object splines and trackside items."""

owner = "ClassicSourceImports98.cs"
edit(owner, "supported Classic scenery, grounds and consists", "supported Classic assets")
edit(owner,
     'return kind is "groundtexture" or "consist" or "scenery" ? kind :',
     'return kind is "groundtexture" or "consist" or "scenery" or "track" or "bridge" or "mospeedboard" or "mosignal" ? kind :')
edit(owner,
     '            "scenery" => ClassicStaticScenery98.ValidateOwnerMetadata(configName, config, expected),',
     '''            "track" => ClassicSourceSplines98.ValidateOwnerMetadata(configName, config, expected),
            "bridge" => ClassicSourceBridge98.ValidateOwnerMetadata(configName, config, expected),
            "scenery" or "mospeedboard" or "mosignal" => ClassicStaticScenery98.ValidateOwnerMetadata(configName, config, expected),''')
edit(owner,
     '            "scenery" => ClassicStaticScenery98.ConvertOwner(files, key, downloadStationId, cancellation),',
     '''            "track" => ClassicSourceSplines98.ConvertOwner(files, key, downloadStationId, cancellation),
            "bridge" => ClassicSourceBridge98.ConvertOwner(files, key, downloadStationId, cancellation),
            "scenery" or "mospeedboard" or "mosignal" => ClassicStaticScenery98.ConvertOwner(files, key, downloadStationId, cancellation),''')
edit("TrainzLabWindow.Browser93.cs",
     "Copy Classic scenery, paint, consists or prepared content here, then restart TrainzLab.",
     "Copy Classic asset folders, CDP files or prepared content here, then restart TrainzLab.")
