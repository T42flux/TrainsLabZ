"""Read additional Classic route data through the common runtime readers."""

add("ClassicRouteBufferData98.cs")
edit("RouteCatalogues98.cs", '''        new("lightingProfiles", "lighting", 1, null, "simulator-lighting-profiles/2", false),''', '''        new("lightingProfiles", "lighting", 1, null, "simulator-lighting-profiles/2", false),
        new("bufferSpeeds", "backend", 1, "maps", "original-route-buffer-speeds/1", true),''')
edit("RouteCatalogues98.cs", '''        "lightingProfiles" => (NativeRouteContent111.LightingProfilesFile(map), DeclaredSha(map, kind)),''', '''        "lightingProfiles" => (NativeRouteContent111.LightingProfilesFile(map), DeclaredSha(map, kind)),
        "bufferSpeeds" => (DeclaredFile(map, kind) ?? "", DeclaredSha(map, kind)),''')
edit("NativeNormalSession.cs", '''        IReadOnlyDictionary<string, float>? bufferSpeeds = null;
        if (assets.MapId == ClassicTrackNavigation98.OlderHighlandMap)
        {
            const string railEnd = "-1:110007";
            if (!original(railEnd).Any(file => Path.GetFileName(file) == "rail_end_us.im"))
                throw new InvalidDataException("The original older Highland rail-end owner differs.");
            // Exact Classic buffer-speed from the source MOSignal config.
            bufferSpeeds = new Dictionary<string, float>(StringComparer.Ordinal) { [railEnd] = 3f };
        }''', '''        var bufferSpeeds = ClassicRouteBufferData98.Load(assets, mapDir);''')
edit("ClassicTrackNavigation98.cs", '''        int restrictedCount = 0;''', '''        int restrictedCount = 0, nullResources = 0;''')
edit("ClassicTrackNavigation98.cs", '''            var asset = sourceAssets.GetProperty(wireKuid);''', '''            string? approved = row.GetProperty("approvedKuid").GetString();
            if (approved is null)
            {
                if (wireKuid != "-1:4294967295:127" || row.GetProperty("role").GetString() != "nullResource" ||
                    row.GetProperty("specSearchLimitMask").ValueKind != JsonValueKind.Null ||
                    row.GetProperty("kind").ValueKind != JsonValueKind.Null ||
                    row.GetProperty("scriptClass").ValueKind != JsonValueKind.Null)
                    throw new InvalidDataException("A Classic null Trackside record has a physical provider: " + key);
                nullResources++;
                continue;
            }
            int wireRevision = wireKuid.LastIndexOf(':'), approvedRevision = approved.LastIndexOf(':');
            if (wireRevision < 0 || approvedRevision < 0 || wireKuid[..wireRevision] != approved[..approvedRevision] ||
                !uint.TryParse(wireKuid.AsSpan(wireRevision + 1), out uint request) ||
                !uint.TryParse(approved.AsSpan(approvedRevision + 1), out uint provider) || provider < request)
                throw new InvalidDataException("A Classic asset provider changed the source resource: " + key);
            var asset = sourceAssets.GetProperty(approved);''')
edit("ClassicTrackNavigation98.cs", '''                null when kind == "mospeedboard" => "speedboard",''', '''                null when kind == "mospeedboard" && config.TryGetProperty("speedlimit", out _) => "speedboard",
                null when kind == "mospeedboard" => "crossingBoard",''')
edit("ClassicTrackNavigation98.cs", '''            if (wireKuid != row.GetProperty("approvedKuid").GetString() || role is null || role != row.GetProperty("role").GetString() ||''', '''            if (role is null || role != row.GetProperty("role").GetString() ||''')
edit("ClassicTrackNavigation98.cs", '''        if (count != map.GetProperty("records").GetInt32() || count != map.GetProperty("concreteRecords").GetInt32() ||''', '''        if (count != map.GetProperty("records").GetInt32() || count - nullResources != map.GetProperty("concreteRecords").GetInt32() ||''')
edit("NativeJunctionVisualCatalogue89.cs", '''            string kuid=record.GetProperty("kuid").GetString()!;
            if (record.TryGetProperty("sourceModeMeshes98", out var sourceModes))''', '''            string kuid=record.GetProperty("kuid").GetString()!;
            // An original locator without an installed drawable provider cannot own a render batch.
            if (record.GetProperty("placementIndices").GetArrayLength()==0) continue;
            if (record.TryGetProperty("sourceModeMeshes98", out var sourceModes))''')
