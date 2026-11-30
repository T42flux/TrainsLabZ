"""Use the exact Highland mesh bounds and spacing in the ordinary procedural draw."""

edit("HighlandProceduralTrackData98.cs",
    "    JsonElement Material, IReadOnlyDictionary<string, string> MapFiles);",
    "    JsonElement Material, IReadOnlyDictionary<string, string> MapFiles, float LongitudinalBound);")
edit("HighlandProceduralTrackData98.cs",
    "            var shape = new List<HighlandProceduralMeshPart98>();",
    """            var shape = new List<HighlandProceduralMeshPart98>();
            float bound = -mesh.Value.GetProperty("bounds")[1].GetSingle();
            float vertexBound = float.NegativeInfinity;
            if (!float.IsFinite(bound) || bound <= 0f)
                throw new InvalidDataException("Highland mesh lacks its original longitudinal bound.");""")
edit("HighlandProceduralTrackData98.cs",
    "                    ReadVector(from, vertices, to);",
    """                    ReadVector(from, vertices, to);
                    vertexBound = MathF.Max(vertexBound, vertices[to + 2]);""")
edit("HighlandProceduralTrackData98.cs",
    "                shape.Add(new(vertices, tangents, indices, material.Clone(), files));",
    "                shape.Add(new(vertices, tangents, indices, material.Clone(), files, bound));")
edit("HighlandProceduralTrackData98.cs",
    '            if (shape.Count == 0) throw new InvalidDataException("Highland original mesh has no shape.");',
    '''            if (shape.Count == 0 || vertexBound != bound)
                throw new InvalidDataException("Highland original mesh and its source longitudinal bound differ.");''')

edit("HighlandProceduralTrackPlan98.cs",
    "    internal readonly record struct Seat(float First, float Last, float MeshFrom, float MeshTo, float Nominal);",
    "    internal readonly record struct Seat(float First, float Last, float Span);")
edit("HighlandProceduralTrackPlan98.cs",
    "        Seat Seat, float Offset, string HeightMode);",
    "        Seat Seat, float Offset, float MeshStart, float MeshSpan);")
edit("HighlandProceduralTrackPlan98.cs",
    "    private sealed record Owner(string Name, Node Tree, ExternalRouteSeasonSelector98 Season, float Offset, string HeightMode, Placement[] Seats);",
    "    private sealed record Owner(string Name, Node Tree, ExternalRouteSeasonSelector98 Season, float Offset,\n        float Before, float After, Placement[] Seats);")
edit("HighlandProceduralTrackPlan98.cs",
    '        using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(layoutPath, 1024 * 1024,\n            declaration.GetProperty("nativeLayoutSha256").GetString() ?? throw new InvalidDataException("Missing native layout fingerprint.")));',
    '''        const string layoutSha256 = "045479f397457f71789c42089d2d7fe35ba9d6d2a10c3dd0c3f830536ab75879";
        if (declaration.GetProperty("nativeLayoutSha256").GetString() != layoutSha256)
            throw new InvalidDataException("Highland procedural layout fingerprint differs.");
        using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(layoutPath, 1024 * 1024, layoutSha256));''')
edit("HighlandProceduralTrackPlan98.cs",
    '            layout.GetProperty("schema").GetString() != "trainzlab-highland-procedural-native-layout/1" ||',
    '            layout.GetProperty("schema").GetString() != "trainzlab-highland-procedural-native-layout/2" ||')
edit("HighlandProceduralTrackPlan98.cs",
    '''            string mode = row.Value.GetProperty("heightMode").GetString()!;
            if (mode is not ("curve" or "terrain-center" or "terrain-vertex"))
                throw new InvalidDataException("Unsupported source Highland height projection.");''', "")
edit("HighlandProceduralTrackPlan98.cs",
    "            var definition = config.GetProperty(slot);",
    '''            var definition = config.GetProperty(slot);
            if (definition.TryGetProperty("coordinate-transformation", out _) ||
                definition.TryGetProperty("adjust-height-to-ground-threshold", out _) ||
                definition.TryGetProperty("adjust-height-to-ground-offset", out _) ||
                OptionalScalar(definition, "adjust-cross-section-to-ground") != 0f ||
                OptionalScalar(definition, "follows-spline-gradient") != 0f ||
                OptionalScalar(definition, "follows-ground-height-at-ends-of-mesh") != 0f ||
                OptionalScalar(definition, "dont-scale-mesh-to-fit-length") != 0f)
                throw new InvalidDataException("Highland's original ordinary mesh requires a different stitch owner.");
            float before = OptionalScalar(definition, "spacing-length-before");
            float after = OptionalScalar(definition, "spacing-length-after");
            if (!float.IsFinite(before) || !float.IsFinite(after) || before < 0f || after < 0f)
                throw new InvalidDataException("Highland's original ordinary mesh spacing differs.");''')
edit("HighlandProceduralTrackPlan98.cs",
    '''            owners.Add(new(row.Name, tree, ExternalRouteSeasonSelector98.Read(config.GetProperty("season-selector")), offset, mode, seats));''',
    '''            owners.Add(new(row.Name, tree, ExternalRouteSeasonSelector98.Read(config.GetProperty("season-selector")),
                offset, before, after, seats));''')
edit("HighlandProceduralTrackPlan98.cs",
    '''        if (a.Length != 5 || a.Any(n => !float.IsFinite(n)) || a[0] < -20f || a[1] > sourceLength + 20f ||
            !(a[0] < a[1]) || a[2] == a[3] || MathF.Min(a[2], a[3]) < a[0] || MathF.Max(a[2], a[3]) > a[1] ||
            !(a[4] > 0f) || depth > 4)''',
    '''        if (a.Length != 3 || a.Any(n => !float.IsFinite(n)) || a[0] < -20f || a[1] > sourceLength + 20f ||
            !(a[0] < a[1]) || !(a[2] > 0f) || depth > 4)''')
edit("HighlandProceduralTrackPlan98.cs",
    "        return new(new(a[0], a[1], a[2], a[3], a[4]), splits);",
    "        return new(new(a[0], a[1], a[2]), splits);")
edit("HighlandProceduralTrackPlan98.cs",
    "    private static float Scalar(JsonElement obj, string key) => obj.GetProperty(key)[0].GetSingle();",
    """    private static float Scalar(JsonElement obj, string key) => obj.GetProperty(key)[0].GetSingle();

    private static float OptionalScalar(JsonElement obj, string key)
        => obj.TryGetProperty(key, out var value) ? value[0].GetSingle() : 0f;""")
edit("HighlandProceduralTrackPlan98.cs",
    "                foreach (var part in _source.Meshes[file]) yield return new(owner.Name, file, part, slice, owner.Offset, owner.HeightMode);",
    """                foreach (var part in _source.Meshes[file])
                {
                    // TRS22 0x1668cc7 / 0x1668fba use the selected model's negative Y bound.
                    float denominator = owner.Before + part.LongitudinalBound;
                    denominator += owner.After;
                    float scale = slice.Span / denominator;
                    float start = slice.First + owner.Before * scale;
                    float width = slice.Span - (owner.Before + owner.After) * scale;
                    yield return new(owner.Name, file, part, slice, owner.Offset, start, width);
                }""")
edit("HighlandProceduralTrackPlan98.cs",
    "                node.Length is float length ? slice.Last - slice.First < length : node.Season is int threshold && season >= threshold;",
    "                node.Length is float length ? (b - a).LengthSquared < length * length : node.Season is int threshold && season >= threshold;")
edit("HighlandProceduralTrackPlan98.cs",
    '''            float along = visual.Seat.MeshFrom + input[at + 2] / visual.Seat.Nominal * (visual.Seat.MeshTo - visual.Seat.MeshFrom);
            Vector3 direction = NativeVehicleRenderPlacement.ToRender(_curve.Curve.PlanarTangentAt(along));
            if (visual.Seat.MeshTo < visual.Seat.MeshFrom) direction = -direction;
            Vector3 across = Vector3.Cross(Vector3.UnitY, direction);
            Vector3 middle = Point(along), p = middle + across * (visual.Offset + input[at]);
            if (visual.HeightMode != "curve")
            {
                Vector3 sample = visual.HeightMode == "terrain-center" ? middle : p;
                p.Y = terrain.SampleNativeSurveyorHeight98(sample.X, sample.Z) ??
                    throw new InvalidDataException("A projected Highland vertex leaves admitted ground.");
            }''',
    '''            float along = visual.MeshStart + (input[at + 2] / visual.Part.LongitudinalBound) * visual.MeshSpan;
            Vector3 direction = NativeVehicleRenderPlacement.ToRender(_curve.Curve.PlanarTangentAt(along));
            Vector3 across = Vector3.Cross(Vector3.UnitY, direction);
            Vector3 middle = Point(along, visual.Owner), p = middle + across * (visual.Offset + input[at]);
            // The authored zero cross-section flag and native initialized ground mode
            // sample height at the spline center, then retain the source vertex height.
            p.Y = terrain.SampleNativeSurveyorHeight98(middle.X, middle.Z) ??
                throw new InvalidDataException("A projected Highland vertex leaves admitted ground.");''')
