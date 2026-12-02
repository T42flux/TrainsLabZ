"""Expose honest loose-file provenance for prepared electric cabs."""

edit("PreparedElectricVehicle98.cs",
     '''        var pin = row.GetProperty("sources").GetProperty("interior");
        var parts = new List<CabPartData>();''',
     '''        var pin = row.GetProperty("sources").GetProperty("interior");
        bool looseSource = pin.TryGetProperty("sourceKind", out var sourceKind) && sourceKind.GetString() == "loose";
        var parts = new List<CabPartData>();''')
edit("PreparedElectricVehicle98.cs",
     '''            SourceArchive = PreparedLocalVehicleStore98.Text(pin, "archive"),
            SourceArchiveSha256 = PreparedLocalVehicleStore98.Text(pin, "archiveSha256"),''',
     '''            SourceArchive = PreparedLocalVehicleStore98.Text(pin, looseSource ? "directory" : "archive"),
            SourceArchiveSha256 = PreparedLocalVehicleStore98.Text(pin, looseSource ? "sourceTreeSha256" : "archiveSha256"),''')
