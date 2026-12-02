"""Seat the authored non-bendy Classic road body on the original chord path."""

raw = 'ClassicSourceSplines98.cs'
edit(raw, r'''            ChunkySource98? Chunky, bool? VisibleOnMinimap, bool Invisible);''',
    r'''            ChunkySource98? Chunky, bool? VisibleOnMinimap, bool Invisible, bool RigidLegacyRoad);''')

edit(raw, r'''            if (length <= 0)
                throw new InvalidDataException("Classic spline needs a positive authored segment length.");''',
    r'''            if (length <= 0)
                throw new InvalidDataException("Classic spline needs a positive authored segment length.");
            bool rigidLegacyRoad = config.TryGetValue("bendy", out var bendy) && Number(bendy, "bendy") == 0f;
            if (rigidLegacyRoad && (splineClass != "road" || normalizedType == "catenary" || modern ||
                chunky is not null || length < .1f ||
                initiator is not null || divider is not null || terminator is not null))
                throw new InvalidDataException("Classic spline field requires its own runtime support: bendy");''')

edit(raw, r'''            int light = Integer(config, "light", 1);''',
    r'''            int upright = Integer(config, "upright");
            if (rigidLegacyRoad && (grounded != 0f || upright != 0))
                throw new InvalidDataException("Classic rigid road grounded and upright behavior needs its own receiver.");
            int light = Integer(config, "light", 1);''')

edit(raw, r'''            return new(key, name, dependencies, splineClass, type, length, Integer(config, "upright"),
                Integer(config, "is_silent") != 0, grounded, river, light == 0,
                body, initiator, divider, terminator, dsid, chunky, visibleOnMinimap, invisible);''',
    r'''            return new(key, name, dependencies, splineClass, type, length, upright,
                Integer(config, "is_silent") != 0, grounded, river, light == 0,
                body, initiator, divider, terminator, dsid, chunky, visibleOnMinimap, invisible, rigidLegacyRoad);''')

edit(raw, r'''            if (owner.Invisible)
                spline.Add("invisibleInDriver", true);''',
    r'''            if (owner.RigidLegacyRoad)
                spline.Add("legacyRigidRoad", new { config = configName, configSha256 = Hash(config) });
            if (owner.Invisible)
                spline.Add("invisibleInDriver", true);''')

edit(raw, r'''            Default("bendy", 1);''',
    r'''            if (config.TryGetValue("bendy", out var bendy) && Number(bendy, "bendy") is not (0f or 1f))
                throw new InvalidDataException("Classic spline field requires its own runtime support: bendy");''')

edit('SceneData.cs', r'''    internal bool UsesImportedSplineRoles98 { get; init; }''',
    r'''    internal bool UsesImportedSplineRoles98 { get; init; }
    internal bool RigidLegacyRoad98 { get; init; }''')

addons = 'LocalKuidAddons98.cs'
edit(addons, r'''                splines.Add(wire, info);''',
    r'''                if (spline.TryGetProperty("legacyRigidRoad", out var rigidSource))
                    CheckLocalRigidRoad98(PortablePath98(root, PortableOriginalFolder98(key)), key, info, rigidSource);
                splines.Add(wire, info);''')

edit(addons, r'''    private static SplineAssetInfo ReadLocalSpline98(JsonElement row, string wire, string name, int offset, int count,''',
    r'''    private static void CheckLocalRigidRoad98(string original, SurveyorNativeKuid key, SplineAssetInfo asset, JsonElement source)
    {
        string configName = source.GetProperty("config").GetString()!;
        if (configName.ToLowerInvariant() is not ("config.chump" or "config.txt"))
            throw new InvalidDataException("Invalid original config for a prepared Classic rigid road.");
        string path = Path.Combine(original, configName);
        TrainzLab.Engine.UserSessionRegistry93.NoLinks(path);
        using var stream = File.OpenRead(path);
        byte[] bytes = ClassicSourceGroundTextures98.ReadBounded(stream, 1024 * 1024, CancellationToken.None);
        if (!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))
            .Equals(source.GetProperty("configSha256").GetString(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Classic rigid road source config SHA-256 mismatch.");
        var owner = ClassicSourceGroundTextures98.RawSpline.ReadOwner(configName, bytes, key);
        if (!owner.RigidLegacyRoad || asset.Class != owner.Class || asset.SegmentLengthM != owner.Length ||
            asset.GroundedOffsetM != owner.Grounded || asset.Upright != owner.Upright || asset.Roles.Count != 1)
            throw new InvalidDataException("Prepared Classic rigid road disagrees with its authored body or config.");
        var files = OriginalMembers(original).Distinct(StringComparer.OrdinalIgnoreCase)
            .ToDictionary(member => member, _ => Array.Empty<byte>(), StringComparer.OrdinalIgnoreCase);
        string body = ClassicStaticIm98.ResolveMember(files, owner.Body, "rigid road");
        if (asset.Meshes.Any(piece => !string.Equals(piece.File, body, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Prepared Classic rigid road disagrees with its authored body or config.");
    }

    private static SplineAssetInfo ReadLocalSpline98(JsonElement row, string wire, string name, int offset, int count,''')

edit(addons, r'''            UsesImportedSplineRoles98 = bridge is null,
            VisibleOnMinimap98 = visibleOnMinimap,''',
    r'''            UsesImportedSplineRoles98 = bridge is null,
            RigidLegacyRoad98 = row.TryGetProperty("legacyRigidRoad", out _),
            VisibleOnMinimap98 = visibleOnMinimap,''')

roles = 'SplineBuilder.ClassicImportedRoles98.cs'
edit(roles, r'''        asset.UsesImportedSplineRoles98 && asset.Roles.Count > 1 && asset.Class is "road" or "fence" or "rail";''',
    r'''        asset.UsesImportedSplineRoles98 && (asset.RigidLegacyRoad98 || asset.Roles.Count > 1) &&
        asset.Class is "road" or "fence" or "rail";''')

edit(roles, r'''        var body = ImportedSplineModule(assets, asset, "body");
        var start = ImportedSplineModule(assets, asset, "initiator");''',
    r'''        var body = ImportedSplineModule(assets, asset, "body");
        if (asset.RigidLegacyRoad98)
        {
            EmitRigidLegacyRoad98(assets, stats, asset, body.Meshes, chain, arc, preserveHeight, conform);
            return;
        }
        var start = ImportedSplineModule(assets, asset, "initiator");''')

edit(roles, r'''    private readonly record struct ImportedSplineDirection98(uint Owner, bool Forward, SplineAssetInfo? Asset);''',
    r'''    private static void EmitRigidLegacyRoad98(SceneAssets assets, SplineBuildStats stats, SplineAssetInfo asset,
        List<SplineAssetMeshInfo> body, Vector3[] samples, float[] arc, bool[]? preserveHeight, bool conform)
    {
        if (body.Count == 0) return;
        float length = arc[^1];
        // ANG1 TrackStretch 0x606a2c seats at span/count. TrackSpec 0x5b50f8 and 0x5b4f18
        // orient from adjacent positions and scale the authored local longitudinal axis about its origin.
        int count = Math.Max(1, checked((int)(length / asset.SegmentLengthM)));
        float step = length / count;
        float scale = step / asset.SegmentLengthM;
        TerrainData? terrain = conform ? assets.Terrain : null;
        Vector3 position = SampleSeat(0f);
        for (int cell = 0; cell < count; cell++)
        {
            Vector3 next = SampleSeat(cell + 1 == count ? length : (cell + 1) * step);
            Vector3 direction = next - position;
            if (direction.LengthSquared > 1e-8f)
            {
                Matrix4 frame = Orient(direction.Normalized());
                foreach (var piece in body)
                {
                    MeshData source = assets.Meshes[piece.MeshId];
                    var (vertices, indices) = stats.BentBucket(source.MaterialId, position);
                    uint first = (uint)(vertices.Count / MeshData.VertexStrideFloats);
                    var words = source.Vertices;
                    for (int at = 0; at < words.Length; at += MeshData.VertexStrideFloats)
                    {
                        Vector3 local = new(words[at], words[at + 1], words[at + 2] * scale);
                        Vector3 world = position + Vector3.TransformVector(local, frame);
                        Vector3 normal = new(words[at + 3], words[at + 4], words[at + 5] / scale);
                        normal = Vector3.TransformVector(normal, frame);
                        if (normal.LengthSquared > 0f) normal.Normalize();
                        vertices.Add(world.X); vertices.Add(world.Y); vertices.Add(world.Z);
                        vertices.Add(normal.X); vertices.Add(normal.Y); vertices.Add(normal.Z);
                        vertices.Add(words[at + 6]); vertices.Add(words[at + 7]);
                    }
                    foreach (uint index in source.Indices) indices.Add(first + index);
                    stats.RoadPieces++;
                }
            }
            position = next;
        }

        Vector3 SampleSeat(float distance)
        {
            int segment = ChainSegment20261106(arc, samples.Length, distance);
            float span = arc[segment + 1] - arc[segment];
            Vector3 seat = span > 0f ? Vector3.Lerp(samples[segment], samples[segment + 1],
                Math.Clamp((distance - arc[segment]) / span, 0f, 1f)) : samples[segment];
            if (preserveHeight?[segment] != true && terrain is { Sections.Count: > 0 } &&
                terrain.SampleSurfaceHeight(seat.X, seat.Z) is float ground)
                seat.Y = ground;
            return seat;
        }
    }

    private readonly record struct ImportedSplineDirection98(uint Owner, bool Forward, SplineAssetInfo? Asset);''')
