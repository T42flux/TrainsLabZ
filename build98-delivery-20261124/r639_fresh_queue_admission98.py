"""Keep the legacy donor guard and admit queues written from the original configs."""

edit("PreparedVehicleQueues98.cs", '''            float mass = PreparedElectricVehicle98.Number(product, "mass");''', '''            if (requested != physical)
            {
                var obsolete = product.Fields.SingleOrDefault(field => field.Name == "obsolete-table");
                bool authoredReplacement = obsolete is not null && Container(obsolete).Fields
                    .Any(field => field.Kind == 13 && field.Value.Length == 8 &&
                        BinaryPrimitives.ReadUInt32LittleEndian(field.Value) == requested.Content &&
                        BinaryPrimitives.ReadUInt32LittleEndian(field.Value.AsSpan(4)) == requested.PackedUser);
                if (!authoredReplacement)
                    throw new InvalidDataException("Prepared queue Product omits its original obsolete binding.");
            }
            float mass = PreparedElectricVehicle98.Number(product, "mass");''')
edit("PreparedLocalVehicles98.cs", '''        NativeTrainStockSource93 source;
        if (Text(row, "schema") == PreparedElectricVehicle98.Schema)''', '''        NativeTrainStockSource93 source;
        bool authoredQueues = false;
        if (Text(row, "schema") == PreparedElectricVehicle98.Schema)''')
edit("PreparedLocalVehicles98.cs", '''            source = PreparedFreshNativeStock98.Create(directory, row, resource, Store);
        }
        else''', '''            source = PreparedFreshNativeStock98.Create(directory, row, resource, Store);
            authoredQueues = row.TryGetProperty("productQueues", out var queues) && queues.GetArrayLength() != 0;
        }
        else''')
edit("PreparedLocalVehicles98.cs", '''        if (!NativeTrainStockBroker93.HasEmptyProductPass98(frame.State))''', '''        if (!authoredQueues && !NativeTrainStockBroker93.HasEmptyProductPass98(frame.State))''')
