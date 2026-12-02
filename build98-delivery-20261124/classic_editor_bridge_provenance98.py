"""Use the loaded Classic route's declared bridge input during edited topology review."""

edit("UserTrackMetadataFootprint93.cs", """        string prefix = "maps/" + map + "/";
        if (!collectCurveOwners)""",
    """        string prefix = "maps/" + map + "/";
        string bridge = "catalog/source_bridge_specs.json";
        string? bridgeHash = null;
        if (routeOnly98)
        {
            using var manifest = Read(prefix + "manifest.json");
            if (manifest.RootElement.TryGetProperty("externalBridgeSpecs98", out var declaration))
            {
                if (manifest.RootElement.GetProperty("id").GetString() != map)
                    throw new InvalidDataException("The bridge declaration belongs to another route.");
                bridge = prefix + "source_bridge_specs.json";
                bridgeHash = declaration.GetProperty("manifestSha256").GetString() ??
                    throw new InvalidDataException("The route-local bridge source has no identity.");
            }
        }
        if (!collectCurveOwners)""")
edit("UserTrackMetadataFootprint93.cs", '            Verify("catalog/source_bridge_specs.json");',
    "            Verify(bridge, bridgeHash);")
edit("UserTrackMetadataFootprint93.cs", '        using(Read("catalog/source_bridge_specs.json")){}',
    '        using(Read(bridge, bridgeHash)){}')
