"""Pass the original empty single-product queue through fresh native placement."""

add("PreparedVehicleQueues98.cs")
edit("PreparedFreshNativeStock98.cs", '''            fields.Any(field => field.Name is "queue" or "queues" or "script" or "class") ||''', '''            fields.Any(field => field.Name is "queue" or "script" or "class") ||''')
edit("PreparedFreshNativeStock98.cs", '''        writer.Write(0u); // No product queues.''', '''        PreparedVehicleQueues98.Write(writer, PreparedVehicleQueues98.Read(directory, row, body));''')
edit("PreparedLocalVehicles98.cs", '''        var fields = config.Fields;
        string schema = PreparedLocalVehicleStore98.Text(row, "schema");''', '''        var fields = config.Fields;
        var inventory = row.TryGetProperty("productQueues", out _)
            ? PreparedVehicleQueues98.Inventory(PreparedVehicleQueues98.Read(directory, row, config)) : null;
        string schema = PreparedLocalVehicleStore98.Text(row, "schema");''')
edit("PreparedLocalVehicles98.cs", '''            MeshSlots = slots.ToArray(),
            AttachmentLod98''', '''            MeshSlots = slots.ToArray(),
            PreparedProducts98 = inventory,
            AttachmentLod98''')
