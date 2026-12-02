"""Supplier edits added with wq.py."""

edit('PreparedLocalVehicles98.cs', r'''            bool fresh = row.TryGetProperty("nativePlacement", out var placement) &&
                placement.GetString() == PreparedFreshNativeStock98.Placement;''',
    r'''            bool fresh = row.TryGetProperty("nativePlacement", out var placement) &&
                (placement.GetString() == PreparedFreshNativeStock98.Placement ||
                 electric && placement.GetString() == PreparedElectricNativeStock98.Placement &&
                 bogey.TryGetProperty("reversed", out var electricReversal) && electricReversal.ValueKind != JsonValueKind.Null);''')

edit('PreparedLocalVehicles98.cs', r'''                byte reversed = declaredReversal.GetByte();
                if (!fresh || reversed > 1 || PreparedElectricVehicle98.Number(original, "reversed", -1) != reversed)''',
    r'''                byte reversed = declaredReversal.GetByte();
                string bogeyField = original.Fields.Any(field => field.Name == "bogey-kuid") ? "bogey-kuid" : "bogey";
                if (!fresh || reversed > 1 || PreparedElectricVehicle98.Number(original, "reversed", -1) != reversed ||
                    electric && original.ReadKuid(bogeyField) != PreparedLocalVehicleStore98.Kuid(bogey.GetProperty("requested")))''')
