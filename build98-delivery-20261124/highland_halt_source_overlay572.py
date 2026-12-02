"""Keep the installed shared script catalogue pinned while admitting Halt Train's source."""

edit("GslHost.InProcessDriverMenu83.cs",
    """            records[group.Key]=group.OrderByDescending(r=>r.GetProperty("revision").GetInt32()).First().Clone();
        return records;""",
    """            records[group.Key]=group.OrderByDescending(r=>r.GetProperty("revision").GetInt32()).First().Clone();
        string additional = Path.Combine(Path.GetDirectoryName(path)!, "halt-train-source98.json");
        if (File.Exists(additional))
        {
            byte[] bytes = TrainzLab.Assets.PreparedLocalVehicleStore98.Read(additional, 8 * 1024,
                "79e269a8eebb9aba482c30fb7659520281ad28600d72aa16ededbe1318141afa");
            using var halt = JsonDocument.Parse(bytes);
            var row = halt.RootElement;
            if (row.GetProperty("kuid").GetString() != HaltTrain98.Asset ||
                row.GetProperty("revision").GetInt32() != 0 ||
                !records.TryAdd(HaltTrain98.Asset, row.Clone()))
                throw new InvalidDataException("Halt Train's original command source is not unique.");
        }
        return records;""")
