"""Decode nested authored Product KUID fields through the original CHUMP reader."""

edit("PreparedVehicleQueues98.cs", '''                bool authoredReplacement = obsolete is not null && Container(obsolete).Fields
                    .Any(field => field.Kind == 13 && field.Value.Length == 8 &&
                        BinaryPrimitives.ReadUInt32LittleEndian(field.Value) == requested.Content &&
                        BinaryPrimitives.ReadUInt32LittleEndian(field.Value.AsSpan(4)) == requested.PackedUser);''', '''                var aliases = obsolete is null ? null : Container(obsolete);
                bool authoredReplacement = aliases is not null && aliases.Fields
                    .Any(field => field.Kind == 13 && aliases.ReadKuid(field.Name) == requested);''')
