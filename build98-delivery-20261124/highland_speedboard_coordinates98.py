"""Read Highland speedboard coordinates from authenticated Trackside5 records."""

edit("NativeAuthoredObstacles.cs",
    '''        using var doc = JsonDocument.Parse(NativeEffectiveMetadata93.Read(assets,mapDirectory,AttachmentsFileName));
        JsonElement root = doc.RootElement;''',
    '''        byte[] source = NativeEffectiveMetadata93.Read(assets,mapDirectory,AttachmentsFileName);
        using var doc = JsonDocument.Parse(source);
        JsonElement root = doc.RootElement;
        bool highland = assets?.NativeRemainingPlan93 is null &&
            root.TryGetProperty("routeKuid", out var routeKuid) &&
            routeKuid.GetString() == HighlandProfile4Placement98.RouteKuid;
        if (highland &&
            (PreparedLocalVehicleStore98.Hash(source) != "46118f9e2f5c086d842bbdff9a4e84dfa3059e2bca404bc058374921d274a5f6" ||
             root.GetProperty("trackSha256").GetString() != route.Sha256))
            throw new InvalidDataException("Highland speedboards do not belong to the retained Trackside5 bank.");''')
edit("NativeAuthoredObstacles.cs",
    '''            // The saved authored coordinate is the authoritative placement. A record that
            // does not carry it is not silently given one.''',
    '''            if (highland)
            {
                float distance = row.GetProperty("resolvedDistance").GetSingle();
                bool forward = row.GetProperty("resolvedForward").GetBoolean();
                if (BitConverter.SingleToUInt32Bits(distance) != row.GetProperty("distanceWord").GetUInt32() ||
                    row.GetProperty("facingByte").GetByte() != (forward ? 1 : 0))
                    throw new InvalidDataException("Highland speedboard has inconsistent saved coordinate words: " + offset);
                records.Add((false, offset), (row.GetProperty("resolvedHandle").GetUInt32(), distance, forward,
                    row.GetProperty("kuid").GetString()!));
                continue;
            }
            // The saved authored coordinate is the authoritative placement. A record that
            // does not carry it is not silently given one.''')
