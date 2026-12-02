"""Validate Classic signal actor aliases separately from physical mesh placements."""

add("ClassicSignalAliases98.cs")

edit("InProcessRouteRegistry83.cs", '''            var group = new List<JsonElement>();
            int inactive = 0;
''', '''            var group = new List<JsonElement>();
            var originals = new List<JsonElement>();
''')
edit("InProcessRouteRegistry83.cs", '''                    throw new InvalidDataException("Default signal has no unique original source alias: " + id);
                var coordinate = source.GetProperty("resolvedCoordinate");
''', '''                    throw new InvalidDataException("Default signal has no unique original source alias: " + id);
                originals.Add(original);
                var coordinate = source.GetProperty("resolvedCoordinate");
''')
edit("InProcessRouteRegistry83.cs", '''                    inactive++;
                    continue;
''', '''                    continue;
''')
edit("InProcessRouteRegistry83.cs", '''                if (DormantTrackside(row)) inactive++;
                else group.Add(row);
            }
            if (group.Count + inactive == 0 || group.Count + inactive != HighlandSignalRegistry98.AliasCount(mapId, source))
                throw new InvalidDataException("Default signal physical alias population differs.");
''', '''                if (!DormantTrackside(row)) group.Add(row);
            }
            if (!ClassicSignalAliases98.Matches(mapId, source, originals))
                throw new InvalidDataException("Default signal physical alias population differs: " + owner.Name);
''')

edit("NativeDefaultSignalBindings83.cs", '''            if(!result.assets.Contains(kuid)||aliases.Length==0||aliases.Distinct(StringComparer.Ordinal).Count()!=aliases.Length||
                aliases.Length!=HighlandSignalRegistry98.AliasCount(mapId,row))
''', '''            if(!result.assets.Contains(kuid)||aliases.Length==0||aliases.Distinct(StringComparer.Ordinal).Count()!=aliases.Length||
                !aliases.All(route.ContainsKey)||!ClassicSignalAliases98.Matches(mapId,row,aliases.Select(alias=>route[alias]).ToArray()))
''')
