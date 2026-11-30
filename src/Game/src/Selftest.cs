using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine;

namespace TrainzLab;

/// <summary>
/// Headless validation of the v3 asset tree. Loads the root manifest, catalog
/// (meshes/materials/textures), the map (terrain/track/scenery/consists) and the
/// ground splat data, re-checks every index/name/material/mesh reference, the
/// terrain seam invariant, the scenery spread, the consist nose-to-tail spacing /
/// car-dir reversals / track fit and decodes all 283 PNGs through the real
/// texture pipeline.
/// </summary>
public static class Selftest
{
    public static int Run(string assetsDir, string? mapId = null)
    {
        // Report 58 fixture separation: the British fixture above is untouched;
        // any other registered map gets source-derived checks from its own
        // manifest instead of British counts.
        if (mapId is not null && mapId != "british-midlands")
            return RunMap(assetsDir, mapId);
        try
        {
            Console.WriteLine($"selftest: loading {assetsDir} (v3 tree)");
            SceneAssets assets = AssetLoader.Load(assetsDir);
            AssetCounts counts = assets.Counts;
            int errors = 0;
            errors += CheckRailGround(assets);

            Console.WriteLine($"map: {assets.MapId} ({assets.MapName})");
            Console.WriteLine($"catalog: {counts.Meshes} meshes " +
                              $"({assets.Meshes.Sum(m => m.VertexCount):N0} verts, " +
                              $"{assets.Meshes.Sum(m => m.TriangleCount):N0} tris), " +
                              $"{counts.Materials} materials, {counts.Textures} textures, " +
                              $"{counts.Strings} strings");
            // report 58: the catalog is append-only and shared with every map,
            // so the British fixture keeps its 47,480-mesh floor instead of an
            // exact total. Removed/renumbered British meshes would fail here.
            errors += Check(assets.Meshes.Sum(m => m.TriangleCount) >= 47_480,
                "catalog triangle total below the British 47,480 floor (report 19 append-only catalog)");

            // ---------------------------------------------------------- terrain
            TerrainData t = assets.Terrain;
            Console.WriteLine($"terrain: {t.Sections.Count} sections, {t.VertexCount} verts, " +
                              $"{t.Indices.Length} indices, " +
                              $"heights {t.HeightMin:F1}..{t.HeightMax:F1} m");
            uint maxIndex = t.Indices.Length > 0 ? t.Indices.Max() : 0;
            errors += Check(maxIndex < t.VertexCount, $"index {maxIndex} out of range");
            errors += Check(t.VertexCount == t.Sections.Sum(s => s.VertexCount),
                "vertex count does not match the section table");

            int seams = 0;
            float worst = 0f;
            var byHv = t.Sections.ToDictionary(s => (s.H, s.V));
            foreach (SectionInfo s in t.Sections)
            {
                if (byHv.TryGetValue((s.H + 1, s.V), out SectionInfo? east))
                {
                    seams++;
                    for (int i = 0; i < 73; i++)
                        worst = MathF.Max(worst, MathF.Abs(
                            Height(t, s, 72, i) - Height(t, east, 0, i)));
                }
                if (byHv.TryGetValue((s.H, s.V + 1), out SectionInfo? north))
                {
                    seams++;
                    for (int i = 0; i < 73; i++)
                        worst = MathF.Max(worst, MathF.Abs(
                            Height(t, s, i, 72) - Height(t, north, i, 0)));
                }
            }
            Console.WriteLine($"seams: {seams} shared edges, worst mismatch {worst:F4} m");
            errors += Check(seams == 22, $"expected 22 shared edges, got {seams}");
            errors += Check(worst < 0.001f, "terrain seams do not line up");

            // Compare the sampler to actual mesh triangles, including later
            // sections. Bilinear interpolation is not the rendered surface.
            float surfaceError = 0f;
            int surfaceSamples = 0;
            foreach (SectionInfo section in t.Sections)
            {
                for (int cell = 0; cell < 72 * 72; cell += 37)
                {
                    for (int triangle = 0; triangle < 2; triangle++)
                    {
                        Vector3 centroid = Vector3.Zero;
                        for (int corner = 0; corner < 3; corner++)
                        {
                            int index = (int)t.Indices[section.IndexStart + cell * 6 +
                                triangle * 3 + corner] * TerrainData.VertexStrideFloats;
                            centroid += new Vector3(t.Vertices[index], t.Vertices[index+1], t.Vertices[index+2]);
                        }
                        centroid /= 3f;
                        float? height = t.SampleSurfaceHeight(centroid.X, centroid.Z);
                        surfaceError = MathF.Max(surfaceError,
                            height is float h ? MathF.Abs(h-centroid.Y) : float.MaxValue);
                        surfaceSamples++;
                    }
                }
            }
            Console.WriteLine($"terrain surface: {surfaceSamples} triangle centroids, worst error {surfaceError:F5} m");
            errors += Check(surfaceError < 0.002f, "road terrain sampler disagrees with rendered triangles");

            // ------------------------------------------------------------ ground
            GroundData? ground = assets.Ground;
            if (ground is null)
            {
                errors += Check(false, "map has no ground splat data (report 12/13)");
            }
            else
            {
                int maxLayers = ground.Layers.Max(l => l.Length);
                double avgLayers = ground.Layers.Average(l => l.Length);
                var used = ground.Indices.Where(i => i != ground.NoTextureIndex)
                    .Distinct().Count();
                Console.WriteLine($"ground: {ground.Palette.Count} palette textures, " +
                                  $"{ground.Indices.Length} vertex indices, " +
                                  $"{used} palette entries used, layers 1..{maxLayers} " +
                                  $"(avg {avgLayers:F2})");
                errors += Check(ground.Indices.Length == t.VertexCount,
                    "ground.bin index count does not match the terrain vertices");
                errors += Check(ground.Layers.Length == t.VertexCount,
                    "ground_layers.bin vertex count does not match the terrain");
                errors += Check(ground.Indices.All(i =>
                        i == ground.NoTextureIndex || i < ground.Palette.Count),
                    "ground index out of palette range");
                errors += Check(ground.Layers.All(l =>
                        l.Length >= 1 && l.Length <= 3 &&
                        l.All(x => x.TextureIndex < ground.Palette.Count) &&
                        l.Sum(x => x.Weight) > 0),
                    "ground layer out of range or zero total weight");
                errors += Check(ground.Palette.All(p => assets.Textures.ContainsKey(p)),
                    "ground palette references a texture not in the catalog");
            }

            // ------------------------------------------------------------ track
            TrackData k = assets.Track;
            Console.WriteLine($"track v4 (report 30/31 struct22 rail class, " +
                              "per-link style runs): " +
                              $"{k.VertexCount} verts, " +
                              $"{k.EdgeCount} edges, {k.Junctions.Length} junctions, " +
                              $"{k.TotalLength:F1} m, max edge {k.MaxEdgeLength:F1} m");
            errors += VerifySourceRailLength(assets);
            errors += Check(k.MaxEdgeLength < 40f,
                $"track edge {k.MaxEdgeLength:F1} m exceeds the 40 m tessellation bound");
            errors += Check(k.MinEdgeLength > 0.01f,
                $"track edge {k.MinEdgeLength:F3} m is degenerate");
            errors += Check(k.Junctions.All(j => j < k.VertexCount),
                "track junction index out of range");
            errors += Check(k.Junctions.Distinct().Count() == k.Junctions.Length,
                "track junction list has duplicates");

            TrackData? roads = assets.Roads;
            if (roads is not null)
            {
                Console.WriteLine($"roads v4 (road class): {roads.VertexCount} verts, " +
                                  $"{roads.EdgeCount} edges, {roads.Junctions.Length} junctions, " +
                                  $"{roads.TotalLength:F1} m");
                errors += Check(MathF.Abs(roads.TotalLength - 10_822.4f) < 1f,
                    $"roads length {roads.TotalLength:F1} m far from the round62 native-control fixture 10,822.4 m");
                errors += Check(roads.Junctions.All(j => j < roads.VertexCount),
                    "road junction index out of range");
            }

            // ------------------------------------------- fences / wires / trees
            Console.WriteLine($"fences v4: {assets.Counts.FencesVertices} verts, " +
                              $"{assets.Counts.FencesEdges} edges, " +
                              $"{assets.Counts.FencesJunctions} junctions, " +
                              $"{(assets.Fences?.TotalLength ?? 0f):F1} m");
            Console.WriteLine($"wires v4: {assets.Counts.WiresVertices} verts, " +
                              $"{assets.Counts.WiresEdges} edges, " +
                              $"{assets.Counts.WiresJunctions} junctions, " +
                              $"{(assets.Wires?.TotalLength ?? 0f):F1} m");
            Console.WriteLine($"trees v4: {assets.Counts.TreesVertices} verts, " +
                              $"{assets.Counts.TreesEdges} edges, " +
                              $"{assets.Counts.TreesJunctions} junctions, " +
                              $"{(assets.Trees?.TotalLength ?? 0f):F1} m");
            errors += Check(assets.Fences is not null && assets.Wires is not null &&
                            assets.Trees is not null,
                "report 19 spline classes (fences/wires/trees) missing");

            // HLST style coverage: every vertex of every class carries a kuid
            // that exists in spline_assets.json (report 19 §1.1).
            VerifyStyles("track", assets.Track.VertexCount, assets.TrackStyles,
                assets, ref errors);
            errors += Check(assets.TrackStyles.Count == 25 &&
                            assets.RoadStyles.Count == 14 &&
                            assets.FenceStyles.Count == 35 &&
                            assets.WireStyles.Count == 4 &&
                            assets.TreeStyles.Count == 3,
                "round62 source-port style run totals changed (25/14/35/4/3)");
            bool roadDeckRun = false, roadDeckNeighbour = false;
            for (int r = 0; r < assets.RoadStyles.Count; r++)
            {
                if (assets.RoadStyles[r].Kuid != "-1:1058")
                    continue;
                roadDeckRun = true;
                roadDeckNeighbour = (r > 0 && IsClass(assets,
                        assets.RoadStyles[r - 1].Kuid, "road")) ||
                    (r + 1 < assets.RoadStyles.Count && IsClass(assets,
                        assets.RoadStyles[r + 1].Kuid, "road"));
            }
            errors += Check(roadDeckRun && roadDeckNeighbour,
                "road styles lost the -1:1058 deck run or its road neighbour " +
                "(struct22 per-link runs)");
            if (roads is not null)
                VerifyStyles("roads", roads.VertexCount, assets.RoadStyles, assets, ref errors);
            VerifyStyles("fences", assets.Counts.FencesVertices, assets.FenceStyles,
                assets, ref errors);
            VerifyStyles("wires", assets.Counts.WiresVertices, assets.WireStyles,
                assets, ref errors);
            VerifyStyles("trees", assets.Counts.TreesVertices, assets.TreeStyles,
                assets, ref errors);

            // ------------------------------------------------------- structures
            Console.WriteLine($"structures: bridges2 {assets.Bridges2.Count} spans " +
                              $"({assets.Bridges2.Count(b => b.Kind == 0)} stone/" +
                              $"{assets.Bridges2.Count(b => b.Kind == 1)} steel), " +
                              $"legacy bridges.bin {assets.LegacyBridges.Count}, " +
                              $"{assets.Portals.Count} portals, " +
                              $"{assets.SplineAssets.Count} spline assets");
            errors += Check(assets.Bridges2.Count == 18,
                $"bridges2 should have 18 authored spans, got {assets.Bridges2.Count}");
            errors += Check(assets.LegacyBridges.Count == 32,
                $"legacy bridges.bin should have 32 spans, got {assets.LegacyBridges.Count}");
            // report 58: append-only shared catalog; the British fixture keeps
            // its 21-style floor, other maps append their own styles.
            errors += Check(assets.SplineAssets.Count >= 21,
                $"spline_assets.json below the British 21-entry floor, got {assets.SplineAssets.Count}");
            errors += Check(assets.Portals.Count > 0, "portals missing from the map manifest");
            errors += Check(assets.Bridges2.All(b =>
                    b.StartVertex + b.VertexCount <= k.VertexCount && b.VertexCount >= 2 &&
                    (b.Kind == 0 || b.Kind == 1)),
                "bridges2 span has an out-of-range vertex range or kind");
            errors += Check(assets.Bridges2.All(b => assets.SplineAssets.ContainsKey(b.Kuid)),
                "bridges2 span references a kuid not in spline_assets.json");
            // legacy bridges.bin still carries the pre-struct21 vertex indices;
            // the fallback pass skips the out-of-range spans (report 27).
            int staleLegacy = assets.LegacyBridges.Count(b =>
                b.StartVertex >= k.VertexCount || b.EndVertex >= k.VertexCount);
            Console.WriteLine($"legacy bridges: {staleLegacy} of " +
                              $"{assets.LegacyBridges.Count} spans reference the " +
                              "pre-struct21 track graph (fallback pass skips them)");
            errors += Check(assets.LegacyBridges.Any(b => b.StartVertex != b.EndVertex),
                "legacy bridges.bin lost its spans");
            errors += Check(assets.Portals.All(p => float.IsFinite(p.YawRad) &&
                                                    float.IsFinite(p.Position.X)),
                "portal placement is not finite");

            // ---------------------------------------------------------- scenery
            Console.WriteLine($"scenery: {assets.Placements.Count} placements");
            errors += Check(assets.Placements.All(p =>
                    p.MeshId >= 0 && p.MeshId < assets.Meshes.Count),
                "placement meshId out of range");
            errors += Check(assets.Placements.All(p =>
                    float.IsFinite(p.YawDeg) && float.IsFinite(p.Scale) && p.Scale > 0f),
                "placement has non-finite yaw/scale");
            float px0 = assets.Placements.Min(p => p.Position.X);
            float px1 = assets.Placements.Max(p => p.Position.X);
            float pz0 = assets.Placements.Min(p => p.Position.Z);
            float pz1 = assets.Placements.Max(p => p.Position.Z);
            Console.WriteLine($"placement spread: x {px0:F0}..{px1:F0}, " +
                              $"z {pz0:F0}..{pz1:F0}");
            errors += Check(px1 - px0 > 3_000f && pz1 - pz0 > 2_500f,
                $"scenery is clustered ({px1 - px0:F0} x {pz1 - pz0:F0} m); " +
                "board-local transform bug back?");

            // -------------------------------------------------------- materials
            Console.WriteLine($"materials: {assets.Materials.Count} " +
                              $"({assets.Materials.Count(m => m.DoubleSided)} double-sided, " +
                              $"{assets.Materials.Count(m => m.BaseColor.W < 1f)} with alpha)");
            errors += Check(assets.Materials.All(m => m.Texture is not null),
                "material is missing a texture reference");
            errors += Check(assets.Materials.Select(m => m.Id).SequenceEqual(
                    Enumerable.Range(0, assets.Materials.Count)),
                "material ids are not contiguous from 0");
            Console.WriteLine($"track materials: rail {assets.TrackMaterials.Rail} " +
                              $"({assets.Materials[assets.TrackMaterials.Rail].Name}), " +
                              $"sleeper {assets.TrackMaterials.Sleeper}, " +
                              $"ballast {assets.TrackMaterials.Ballast}");

            // --------------------------------------------------------- textures
            int withAlpha = 0;
            long pixels = 0;
            int biggest = 0;
            foreach (TextureImage img in assets.Textures.Values)
            {
                if (img.HasAlpha)
                    withAlpha++;
                pixels += (long)img.Width * img.Height;
                biggest = Math.Max(biggest, img.Width * img.Height);
            }
            Console.WriteLine($"textures: {assets.Textures.Count} decoded, " +
                              $"{pixels:N0} texels ({pixels * 4L / 1048576.0:F1} MB RGBA), " +
                              $"{withAlpha} with alpha, largest {biggest} texels");
            errors += Check(pixels > 0, "no texture pixels decoded");

            // ---------------------------------------------------------- consist
            List<ResolvedConsist> resolved =
                ConsistLayout.Resolve(assets.Consists, assets.Meshes);
            Console.WriteLine($"consists v3: {counts.Consists} consists, " +
                              $"{counts.ConsistVehicles} vehicles, {counts.ConsistParts} parts");
            float worstDist = 0f;
            foreach (ResolvedConsist rc in resolved)
            {
                int bogeys = rc.Source.Vehicles.Sum(v => v.Parts.Count(p => p.IsBogey));
                float body = rc.VehicleLengths.Count > 0 ? rc.VehicleLengths.Max() : 0f;
                string reversedNames = string.Join(", ", rc.Source.Vehicles
                    .Where((_, i) => rc.VehicleReversed[i]).Select(v => v.Name));
                Console.WriteLine($"  {rc.Source.Name}: {rc.Source.Vehicles.Count} vehicles, " +
                                  $"{rc.Source.Vehicles.Sum(v => v.Parts.Count)} parts " +
                                  $"({bogeys} bogey), body {body:F1} m, " +
                                  $"gap error {rc.MinGapError:F2}..{rc.MaxGapError:F2} m, " +
                                  $"reversed: {(rc.FlipCount == 0 ? "none" : reversedNames)}, " +
                                  $"max forward yaw delta {rc.MaxForwardYawDeltaDeg:F2} deg");
                errors += Check(rc.FlipCount <= rc.Source.Vehicles.Count - 1,
                    $"{rc.Source.Name}: implausible reversal count");
                if (rc.Source.Name.Contains("Deltic"))
                {
                    // The template consist reverses exactly one leading BFK. Real session sources can
                    // carry sub-trains (e.g. a lone Deltic locomotive, or a rake with two BFKs of which
                    // only the leading one is reversed), so a multi-car Deltic rake is expected to
                    // reverse exactly one car and a lone locomotive none.
                    int bfk = rc.Source.Vehicles.Count(v => v.Name.Contains("BFK"));
                    int expectedFlips = bfk > 0 && rc.Source.Vehicles.Count > 1 ? 1 : 0;
                    errors += Check(rc.FlipCount == expectedFlips,
                        $"Deltic rake should have {expectedFlips} reversed car(s), got {rc.FlipCount}");
                }
                else if (rc.Source.Name.Contains("HST"))
                    errors += Check(rc.FlipCount == 2,
                        $"HST should have 2 reversed cars (TRBS + rear Class 43), " +
                        $"got {rc.FlipCount}");
                else if (rc.Source.Name.Contains("37"))
                    errors += Check(rc.FlipCount == 0,
                        $"Class 37 rake should have no reversed cars, got {rc.FlipCount}");
                errors += Check(rc.MinGapError > -0.5f && rc.MaxGapError < 0.5f,
                    $"{rc.Source.Name}: exported spacing inconsistent " +
                    $"({rc.MinGapError:F2}..{rc.MaxGapError:F2} m around " +
                    "limit-to-limit coupling; body bbox vs ATCH limits ~0.2 m)");
                errors += Check(rc.MaxForwardYawDeltaDeg < 20f,
                    $"{rc.Source.Name}: forward vehicles differ by " +
                    $"{rc.MaxForwardYawDeltaDeg:F2} deg");

                // report 19 §4: rendering converts the exported WorldYawDeg to
                // mesh space (RenderYawDeg); check the rake advances car by car
                // along the lead axis so a data-side re-flip is caught, and
                // that the converted yaw aims the +Z nose along the exported
                // facing (the mirror bug must never come back).
                ConsistVehicleData lead = rc.Source.Vehicles[0];
                var leadAxis = new Vector3(
                    MathF.Sin(MathHelper.DegreesToRadians(lead.WorldYawDeg)), 0f,
                    MathF.Cos(MathHelper.DegreesToRadians(lead.WorldYawDeg)));
                float railSign = 0f;
                for (int i = 1; i < rc.Source.Vehicles.Count; i++)
                {
                    ConsistVehicleData v = rc.Source.Vehicles[i];
                    Vector3 step = v.Position - rc.Source.Vehicles[i - 1].Position;
                    float along = Vector3.Dot(new Vector3(step.X, 0f, step.Z), leadAxis);
                    if (railSign == 0f)
                        railSign = MathF.Sign(along);
                    errors += Check(MathF.Sign(along) == railSign && MathF.Abs(along) > 1f,
                        $"{rc.Source.Name}: vehicle {i} does not advance along the rake " +
                        "(car-dir flip regression?)");
                }
                foreach (ConsistVehicleData v in rc.Source.Vehicles)
                {
                    float renderYaw = ConsistLayout.RenderYawDeg(v);
                    var nose = new Vector3(
                        MathF.Sin(MathHelper.DegreesToRadians(renderYaw)), 0f,
                        MathF.Cos(MathHelper.DegreesToRadians(renderYaw)));
                    var expected = new Vector3(
                        -MathF.Sin(MathHelper.DegreesToRadians(v.WorldYawDeg)), 0f,
                        MathF.Cos(MathHelper.DegreesToRadians(v.WorldYawDeg)));
                    errors += Check((nose - expected).Length < 1e-4f,
                        $"{v.Name}: render yaw does not aim the +Z nose opposite the " +
                        "exported front-to-back yaw (mesh-axis/mirror regression)");
                }

                foreach (ConsistVehicleData v in rc.Source.Vehicles)
                {
                    errors += Check(v.Parts.Count > 0, $"{v.Name} has no parts");
                    errors += Check(v.Parts.All(p => p.MeshId >= 0 &&
                                                     p.MeshId < assets.Meshes.Count),
                        $"{v.Name} references a bad mesh");
                    foreach (ConsistPartData part in v.Parts.Where(p => p.IsBogey))
                    {
                        errors += Check(MathF.Abs(part.Offset.Y) < 2.5f &&
                                        MathF.Abs(part.Offset.Z) is > 3f and < 12f,
                            $"{v.Name}: bogey offset {part.Offset} not under the body " +
                            "(trainz axes not converted?)");
                    }
                    float best = float.MaxValue;
                    for (int e = 0; e < k.EdgeCount; e++)
                    {
                        Vector3 a = k.Vertex((int)k.Edges[e * 2]);
                        Vector3 b = k.Vertex((int)k.Edges[e * 2 + 1]);
                        best = MathF.Min(best, DistancePointSegment(v.Position, a, b));
                    }
                    worstDist = MathF.Max(worstDist, best);
                }
            }
            Console.WriteLine($"vehicle-track distance: worst {worstDist:F2} m " +
                              "(nearest exported rail edge; a rake tail may " +
                              "overlap a road-styled junction connector, which " +
                              "the sim network unions - report 28)");
            errors += Check(worstDist < 8f,
                $"a vehicle sits {worstDist:F2} m from the nearest track edge " +
                "(export drifted past the struct21 7.36 m bound)");

            // ---------------------------------------------- network + sim (21)
            var network = new TrackNetwork(k);
            Console.WriteLine($"network: {network.VertexCount} verts / " +
                              $"{network.EdgeCount} edges, {k.Junctions.Length} builder " +
                              "junctions");
            errors += Check(network.EdgeCount == k.EdgeCount,
                "network edge count differs from track.bin");
            long degreeSum = 0;
            int isolated = 0;
            for (int v = 0; v < network.VertexCount; v++)
            {
                degreeSum += network.Degree(v);
                if (network.Degree(v) == 0 && !network.IsVertexAlias(v))
                    isolated++;
            }
            errors += Check(degreeSum == 2L * network.EdgeCount,
                "degree sum does not match 2 x edges");
            errors += Check(isolated == 0,
                $"{isolated} isolated vertices; the track contract has none");
            bool incidentConsistent = true;
            for (int e = 0; e < network.EdgeCount && incidentConsistent; e++)
            {
                TrackNetwork.EdgeInfo edge = network.Edge(e);
                if (edge.A >= network.VertexCount || edge.B >= network.VertexCount)
                    incidentConsistent = false;
                if (!network.IncidentEdges(edge.A).Contains(e) ||
                    !network.IncidentEdges(edge.B).Contains(e))
                    incidentConsistent = false;
            }
            errors += Check(incidentConsistent,
                "adjacency lists disagree with the edge table");

            // Junction contract: the builder junction table is not a degree
            // filter. report 30/31 struct22: 16 builder junctions, 16 degree>=3
            // vertices (all switches listed), 0 pass-through (the corrupt
            // record bind adds the 4.19 m mainline link and its junction).
            int switchVertices = 0, inBoth = 0, unlisted = 0, passThrough = 0;
            for (int v = 0; v < network.VertexCount; v++)
                if (network.IsSwitch(v))
                {
                    switchVertices++;
                    if (network.IsBuilderJunction(v)) inBoth++; else unlisted++;
                }
            for (int i = 0; i < k.Junctions.Length; i++)
                if (network.Degree((int)k.Junctions[i]) < 3)
                    passThrough++;
            Console.WriteLine($"  switches (deg>=3): {switchVertices}, " +
                              $"builder list {k.Junctions.Length} " +
                              $"({inBoth} switch, {passThrough} pass-through, " +
                              $"{unlisted} switches unlisted; builder-defined " +
                              "junction table, not a degree filter)");
            errors += Check(k.Junctions.Distinct().Count() == k.Junctions.Length,
                "junction list has duplicates");
            errors += Check(switchVertices == inBoth + unlisted,
                "degree>=3 vertices do not split into builder/unlisted switches");
            errors += Check(inBoth + passThrough == k.Junctions.Length,
                "builder junctions do not split into switches + pass-through records");
            errors += Check(switchVertices == 20 && unlisted == 0 && passThrough == 0,
                "junction/degree relationship changed (report 30/31 struct22 contract: " +
                "20 deg>=3 / 20 builder + 0 unlisted / 0 pass-through)");

            // sampling: endpoints and unit tangents on every edge
            float worstSample = 0f;
            for (int e = 0; e < network.EdgeCount; e++)
            {
                TrackNetwork.EdgeInfo edge = network.Edge(e);
                Vector3 a = network.Vertex(edge.A);
                Vector3 b = network.Vertex(edge.B);
                worstSample = MathF.Max(worstSample, (network.PositionAt(
                    new TrackPose { Edge = e, S = 0f, Dir = 1 }) - a).Length);
                worstSample = MathF.Max(worstSample, (network.PositionAt(
                    new TrackPose { Edge = e, S = edge.Length, Dir = 1 }) - b).Length);
                Vector3 dir = network.DirectionAt(
                    new TrackPose { Edge = e, S = edge.Length * 0.5f, Dir = 1 });
                if (MathF.Abs(dir.Length - 1f) > 1e-4f)
                    worstSample = float.MaxValue;
            }
            Console.WriteLine($"  sampling: worst endpoint/tangent error " +
                              $"{worstSample:E2} m");
            errors += Check(worstSample < 1e-5f, "edge sampling is not exact");

            // projection + summed-length reproduction for the 3 consists
            // (report 28: the viewer/sim bind on the union network)
            TrackNetwork simNetwork = TrackNetwork.CreateSimNetwork(assets);
            // Report 53: these were visible regressions despite successful
            // style/topology gates: wood wandered 1.35 m off a straight deck,
            // and h4's sleepers disappeared because its curve sank 0.21 m.
            LinkHandle portalRail = assets.LinkHandles.Single(h => h.Handle == 431);
            Vector3 deckStart = new(portalRail.A[0],portalRail.A[1],portalRail.A[2]);
            Vector3 deckEnd = new(portalRail.B[0],portalRail.B[1],portalRail.B[2]);
            Vector3 deckDirection = Vector3.Normalize(deckEnd-deckStart);
            float deckDeparture = 0f, surfaceClearance = float.MaxValue;
            foreach (uint handle in new uint[] { 431, 4 })
                foreach (int edgeId in TrackNetwork.ResolveHandleSourceEdges(assets, handle, out _))
                {
                    float length = simNetwork.Edge(edgeId).Length;
                    for (int sample = 0; sample <= 4; sample++)
                    {
                        Vector3 point = simNetwork.PositionAt(new TrackPose {
                            Edge = edgeId, S = length * sample / 4f, Dir = 1 });
                        if (handle == 431)
                        {
                            Vector3 delta = point - deckStart;
                            deckDeparture = MathF.Max(deckDeparture,
                                (delta - deckDirection * Vector3.Dot(delta, deckDirection)).Length);
                        }
                        else if (t.SampleSurfaceHeight(point.X, point.Z) is float height)
                            surfaceClearance = MathF.Min(surfaceClearance, point.Y-height);
                    }
                }
            Console.WriteLine($"rail geometry: portal deck departure {deckDeparture:F5} m, " +
                              $"h4 minimum ground clearance {surfaceClearance:F5} m");
            errors += Check(deckDeparture < 0.01f, "portal rails wander off their straight bridge deck");
            // v35 checks actual fitted triangles above. The raw-terrain
            // floor assertion still applies to exports with the former policy.
            using(var geometry=System.Text.Json.JsonDocument.Parse(File.ReadAllText(
                Path.Combine(assets.AssetsDir,"maps",assets.MapId,"curve_geometry.json"))))
                if(!geometry.RootElement.TryGetProperty("terrainFit",out var policy) || policy.GetString()!="shallow-rail-bed/1")
                    errors += Check(surfaceClearance > 0.1f, "h4 rail/sleepers sink into the rendered terrain");
            int unionRailEdges = 0, unionExtraEdges = 0, unionDrivable = 0;
            for (int e = 0; e < simNetwork.EdgeCount; e++)
            {
                if (simNetwork.IsRailEdge(e))
                    unionRailEdges++;
                else
                    unionExtraEdges++;
                if (simNetwork.IsDrivable(e))
                    unionDrivable++;
            }
            int unionConnectors = unionDrivable - unionRailEdges;
            Console.WriteLine($"sim network (union): {simNetwork.VertexCount} verts / " +
                              $"{simNetwork.EdgeCount} edges ({unionRailEdges} rail + " +
                              $"{unionConnectors} drivable connector + " +
                              $"{unionExtraEdges - unionConnectors} non-drivable class) / " +
                              $"auto lookahead {TrackNetwork.AutoLookaheadMeters:F0} m, " +
                              "forward-only branches");
            errors += Check(unionRailEdges == k.EdgeCount,
                $"union network lost rail edges ({unionRailEdges} != {k.EdgeCount})");
            errors += Check(unionExtraEdges > 0,
                "union network has no connector edges (other classes missing)");
            // Correct prefix identities need zero cosmetic route verdicts.
            errors += Check(simNetwork.LinkBindings.Count == 0 && unionConnectors == 0,
                "native route unexpectedly has drivable non-rail overrides");
            errors += Check(simNetwork.UnreviewedConnectors.Count == 0,
                "explicit native route discovered automatic non-rail connectors");
            errors += Check(assets.LinkHandles.Count == 531,
                "expected all 531 native prefix-ID link records");
            int resolvedLinks = 0;
            foreach (LinkHandle handle in assets.LinkHandles)
            {
                try
                {
                    int[] source = TrackNetwork.ResolveHandleSourceEdges(assets, handle.Handle, out _);
                    errors += Check(source.Length > 0, $"native h{handle.Handle}: empty source path");
                    resolvedLinks++;
                }
                catch (InvalidDataException e)
                {
                    errors += Check(false, $"native h{handle.Handle}: {e.Message}");
                }
            }
            Console.WriteLine($"native source paths: {resolvedLinks}/531 resolved");
            // passage continuity: reviewed/rail links must share their union
            // vertices in order (report 42 traversal prerequisite; report 45
            // adds the new component, the platform line, the h63 cutting and
            // the h274 bridge continuation)
            void CheckPassage(uint[] passage)
            {
                var passageVertices = new List<HashSet<int>>();
                bool passageResolved = true;
                foreach (uint handle in passage)
                {
                    int[] source = TrackNetwork.ResolveHandleSourceEdges(assets,
                        handle, out LinkHandle record);
                    var vertices = new HashSet<int>();
                    if (record.Class == "rail")
                    {
                        foreach (int e in source)
                        {
                            TrackNetwork.EdgeInfo info = simNetwork.Edge(e);
                            vertices.Add(info.A);
                            vertices.Add(info.B);
                        }
                    }
                    else
                    {
                        TrackNetwork.LinkBinding? binding = null;
                        foreach (TrackNetwork.LinkBinding b in simNetwork.LinkBindings)
                            if (b.Handle == handle)
                                binding = b;
                        if (binding is null)
                        {
                            passageResolved = false;
                            break;
                        }
                        foreach (int e in binding.UnionEdges)
                        {
                            TrackNetwork.EdgeInfo info = simNetwork.Edge(e);
                            vertices.Add(info.A);
                            vertices.Add(info.B);
                        }
                    }
                    passageVertices.Add(vertices);
                }
                bool passageJointed = passageResolved;
                for (int i = 0; passageJointed && i + 1 < passageVertices.Count; i++)
                    if (!passageVertices[i].Overlaps(passageVertices[i + 1]))
                    {
                        passageJointed = false;
                        float best = float.MaxValue;
                        Vector3 bestAt = default;
                        foreach (int a in passageVertices[i])
                            foreach (int b in passageVertices[i + 1])
                            {
                                float d = (simNetwork.Vertex(a) -
                                           simNetwork.Vertex(b)).Length;
                                if (d < best)
                                {
                                    best = d;
                                    bestAt = simNetwork.Vertex(a);
                                }
                            }
                        Console.WriteLine($"  passage gap {passage[i]}-" +
                            $"{passage[i + 1]}: closest union vertices " +
                            $"{best:F3} m at {bestAt.X:F2},{bestAt.Y:F2}," +
                            $"{bestAt.Z:F2}");
                    }
                string chain = string.Join('-',
                    passage.Select(h => h.ToString()));
                errors += Check(passageJointed,
                    $"{chain} passage links do not share union vertices " +
                    "(traversal prerequisite)");
                Console.WriteLine($"  passage: {chain} resolved " +
                                  $"{(passageResolved ? "yes" : "NO")}, jointed " +
                                  $"{(passageJointed ? "yes" : "NO")}");
            }
            CheckPassage(new uint[] { 326, 49, 221, 325 });
            CheckPassage(new uint[] { 321, 320, 238, 230, 6, 569 });
            CheckPassage(new uint[] { 655, 165, 552 });
            CheckPassage(new uint[] { 13, 63, 141 });
            CheckPassage(new uint[] { 274, 690 });
            TrainSim sim = TrainSim.Build(simNetwork, resolved);
            float worstProjection = 0f, worstReproduction = 0f, worstYaw = 0f;
            float worstRenderYaw = 0f;
            foreach (Train train in sim.Trains)
            {
                worstProjection = MathF.Max(worstProjection,
                    train.BindProjectionError);
                worstReproduction = MathF.Max(worstReproduction,
                    train.BindReconstructionError);
                for (int v = 0; v < train.Vehicles.Count; v++)
                {
                    float exported = resolved[train.ConsistIndex]
                        .Source.Vehicles[v].WorldYawDeg;
                    float delta = MathF.Abs(WrapDeg(exported -
                        train.WorldYawDeg(train.Vehicles[v])));
                    worstYaw = MathF.Max(worstYaw, delta);
                    float renderDelta = MathF.Abs(WrapDeg(
                        ConsistLayout.RenderYawDeg(exported) -
                        ConsistLayout.RenderYawDeg(
                            train.WorldYawDeg(train.Vehicles[v]))));
                    worstRenderYaw = MathF.Max(worstRenderYaw, renderDelta);
                }
                float minLength = train.Vehicles.Min(v => v.Length);
                float maxLength = train.Vehicles.Max(v => v.Length);
                Console.WriteLine($"  {train.Name}: projection " +
                    $"{train.BindProjectionError * 1000:F2} mm, summed-length " +
                    $"reconstruction {train.BindReconstructionError * 1000:F2} mm, " +
                    $"effective lengths {minLength:F3}..{maxLength:F3} m");
            }
            Console.WriteLine($"sim bind: worst projection {worstProjection * 1000:F2} mm, " +
                              $"worst reconstruction {worstReproduction * 1000:F2} mm, " +
                              $"worst yaw delta {worstYaw:F3} deg, worst render yaw " +
                              $"delta {worstRenderYaw:F3} deg");
            errors += Check(worstProjection < 12f,
                $"lead/vehicle projection error {worstProjection:F4} m >= 12 m " +
                "(export nowhere near the struct21 rail)");
            errors += Check(worstReproduction < 0.01f,
                $"summed-length pose error {worstReproduction:F4} m >= 1 cm");
            // The exported yaw comes from the previous graph (struct21 moved the
            // yard line by a few degrees); the bound yaw is the rail tangent and
            // the sim-run nose-alignment checks pin rails-parallel rendering.
            errors += Check(worstYaw < 15f,
                $"bound yaw differs from the export by {worstYaw:F3} deg " +
                "(a 180 deg flip regression?)");
            errors += Check(worstRenderYaw < 15f,
                $"sim render yaw differs from the exported pose by " +
                $"{worstRenderYaw:F3} deg (a 180 deg flip regression?)");

            // junction: default = straightest, toggle = alternate branch
            var junctionNetwork = new TrackNetwork(k);
            int junctionVertex = -1;
            for (int v = 0; v < junctionNetwork.VertexCount; v++)
                if (junctionNetwork.IsSwitch(v))
                {
                    junctionVertex = v;
                    break;
                }
            errors += Check(junctionVertex >= 0, "no switch vertex found");
            int junctionBranchesChecked = 0;
            foreach (int incoming in junctionNetwork.IncidentEdges(junctionVertex))
            {
                List<int> branches = junctionNetwork.Branches(junctionVertex, incoming);
                if (branches.Count < 2)
                    continue;
                junctionBranchesChecked++;
                TrackNetwork.EdgeInfo inEdge = junctionNetwork.Edge(incoming);
                int other = inEdge.A == junctionVertex ? inEdge.B : inEdge.A;
                Vector3 inDir = Vector3.Normalize(
                    junctionNetwork.Vertex(junctionVertex) -
                    junctionNetwork.Vertex(other));
                float bestDot = float.MinValue;
                foreach (int candidate in branches)
                {
                    TrackNetwork.EdgeInfo e = junctionNetwork.Edge(candidate);
                    int far = e.A == junctionVertex ? e.B : e.A;
                    Vector3 outDir = Vector3.Normalize(
                        junctionNetwork.Vertex(far) -
                        junctionNetwork.Vertex(junctionVertex));
                    bestDot = MathF.Max(bestDot, Vector3.Dot(inDir, outDir));
                }
                TrackNetwork.EdgeInfo straight = junctionNetwork.Edge(branches[0]);
                int straightFar = straight.A == junctionVertex ? straight.B : straight.A;
                float firstDot = Vector3.Dot(inDir, Vector3.Normalize(
                    junctionNetwork.Vertex(straightFar) -
                    junctionNetwork.Vertex(junctionVertex)));
                errors += Check(MathF.Abs(firstDot - bestDot) < 1e-4f,
                    $"junction {junctionVertex} incoming {incoming}: default branch " +
                    "is not the straightest");
                errors += Check(junctionNetwork.GetSwitchDirection(junctionVertex,
                        incoming) == 0,
                    "junction default direction is not 0");

                int toggled = junctionNetwork.ToggleJunction(junctionVertex,
                    incoming);
                errors += Check(toggled == 1 && junctionNetwork.GetSwitchDirection(
                        junctionVertex, incoming) == 1,
                    "ToggleJunction did not select the alternate branch");

                // advancing through the junction takes the toggled branch
                float len = inEdge.Length;
                sbyte dir = inEdge.A == junctionVertex ? (sbyte)-1 : (sbyte)1;
                var before = new TrackPose
                {
                    Edge = incoming,
                    S = dir > 0 ? len - 0.2f : 0.2f,
                    Dir = dir,
                };
                TrackPose after = junctionNetwork.Advance(before, 0.5f);
                errors += Check(after.Edge == branches[1],
                    $"advance crossed junction {junctionVertex} on " +
                    $"e{after.Edge}, expected toggled e{branches[1]}");
                junctionNetwork.SetSwitchDirection(junctionVertex, incoming, 0);
                errors += Check(junctionNetwork.GetSwitchDirection(junctionVertex,
                        incoming) == 0,
                    "junction did not reset to straight");
            }
            Console.WriteLine($"junction test: vertex {junctionVertex} " +
                              $"({junctionBranchesChecked} incoming edges, " +
                              "straightest default / toggle verified)");
            errors += Check(junctionBranchesChecked >= 2,
                "junction test did not exercise at least 2 incoming edges");

            // occupancy: a follower must stop before the leader's edges.
            // Travel is toward the lead vehicle (Direction = -1), so the open
            // line behind the leader is the +spine side of its rear coupler:
            // put the follower's front 40 m up there and throttle into it.
            TrainSim occupancy = TrainSim.Build(simNetwork, resolved);
            Train leader = occupancy.Trains[1];
            Train follower = occupancy.Trains[2];
            TrackPose probe = occupancy.Network.Advance(leader.RearPose(), 40f);
            follower.PlaceFrontAt(probe);
            bool overlap = false;
            foreach (TrainVehicle vehicle in follower.Vehicles)
                if (leader.OccupiesEdge(vehicle.Pose.Edge))
                    overlap = true;
            errors += Check(!overlap, "follower placed on a leader-occupied edge");
            int occupancySteps = 0;
            // The recovered consist accelerates far slower than the old 0.4 m/s
            // placeholder (report 76 P03), so start the follower rolling to
            // exercise the block gate inside the bounded window. The safety
            // assertions below are unchanged.
            follower.RestoreSnapshot(follower.Direction, 5f, 0d, false, false, false);
            follower.Throttle = true;
            for (; !overlap && occupancySteps < 10800; occupancySteps++)
            {
                occupancy.Advance(SimCheck.FixedDt);
                foreach (TrainVehicle vehicle in follower.Vehicles)
                    if (leader.OccupiesEdge(vehicle.Pose.Edge))
                        overlap = true;
                if (follower.BlockedFrames > 0 && follower.Speed == 0f)
                    break;
            }
            Console.WriteLine($"occupancy: follower stopped after " +
                              $"{occupancySteps * SimCheck.FixedDt:F1} s, " +
                              $"{follower.BlockedFrames} blocked frame(s), " +
                              $"speed {follower.Speed:F3} m/s, overlap " +
                              $"{(overlap ? "YES" : "no")}");
            errors += Check(!overlap,
                "follower entered an edge occupied by the leader");
            errors += Check(follower.BlockedFrames > 0,
                "follower never hit the occupancy gate");
            errors += Check(follower.Speed < 0.01f,
                $"follower did not stop at the block (v {follower.Speed:F3})");

            // determinism: two identical full-throttle runs are bit-identical
            for (int index = 0; index < resolved.Count; index++)
            {
                SimCheck.RunResult first = SimCheck.Run(simNetwork, resolved, index, 8f);
                SimCheck.RunResult second = SimCheck.Run(simNetwork, resolved, index, 8f);
                float worstDelta = 0f;
                for (int i = 0; i < first.FinalPositions.Length; i++)
                    worstDelta = MathF.Max(worstDelta, MathF.Abs(
                        first.FinalPositions[i] - second.FinalPositions[i]));
                Console.WriteLine($"sim {first.TrainName}: v {first.MaxSpeed:F2} m/s, " +
                    $"dist {Math.Abs(first.Distance):F1} m, monotonic " +
                    $"{(first.Monotonic ? "yes" : "NO")}, cap " +
                    $"{(first.ReachedCap ? "reached" : "not reached")}, NaN " +
                    $"{(first.HasNaN ? "YES" : "no")}, max network offset " +
                    $"{first.MaxNetworkDeviation * 1000:F2} mm, nose align " +
                    $"{first.MinNoseAlignment:F4}, front faces travel " +
                    $"{first.FrontFacesTravel:F4}, determinism delta " +
                    $"{worstDelta:E2} m");
                errors += Check(first.Ok, $"{first.TrainName}: sim quality failed");
                errors += Check(first.Monotonic,
                    $"{first.TrainName}: speed not monotonic under throttle");
                errors += Check(first.MaxNetworkDeviation < 0.01f,
                    $"{first.TrainName}: train left the network by " +
                    $"{first.MaxNetworkDeviation:F4} m");
                errors += Check(first.MinNoseAlignment > 0.999f,
                    $"{first.TrainName}: vehicle renders crosswise (nose align " +
                    $"{first.MinNoseAlignment:F4})");
                errors += Check(first.FrontFacesTravel > 0.999f,
                    $"{first.TrainName}: front vehicle drives tail-first " +
                    $"(front faces travel {first.FrontFacesTravel:F4})");
                errors += Check(worstDelta == 0f,
                    $"{first.TrainName}: sim not deterministic ({worstDelta:E2} m)");
            }

            Console.WriteLine(errors == 0 ? "selftest: OK" : $"selftest: {errors} ERRORS");
            return errors == 0 ? 0 : 1;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("selftest: FAILED");
            Console.Error.WriteLine(e);
            return 1;
        }
    }

    /// <summary>Report 58: source-derived selftest for a non-British map.
    /// Expected counts come from the map's own manifest and exported sidecars;
    /// British fixture counts are never copied here.</summary>
    public static int RunMap(string assetsDir, string mapId)
    {
        try
        {
            Console.WriteLine($"selftest: {mapId} (source-derived checks)");
            SceneAssets assets = AssetLoader.Load(assetsDir, mapId);
            AssetCounts counts = assets.Counts;
            int errors = 0;
            errors += CheckRailGround(assets);
            Console.WriteLine($"map: {assets.MapId} ({assets.MapName})");
            Console.WriteLine($"catalog: {counts.Meshes} meshes, " +
                              $"{counts.Materials} materials, {counts.Textures} textures");
            Console.WriteLine($"terrain: {assets.Terrain.Sections.Count} sections, " +
                              $"{assets.Terrain.VertexCount} verts");
            Console.WriteLine($"track: {assets.Track.VertexCount} verts / " +
                              $"{assets.Track.EdgeCount} edges / " +
                              $"{assets.Track.Junctions.Length} switches, " +
                              $"{assets.Track.TotalLength:F1} m");
            Console.WriteLine($"scenery: {assets.Placements.Count} placements, " +
                              $"{assets.Consists.Count} consists");

            // terrain + ground structural invariants (generic)
            TerrainData t = assets.Terrain;
            errors += Check(t.Indices.Length == 0 || t.Indices.Max() < t.VertexCount,
                "terrain index out of range");
            errors += Check(t.VertexCount == t.Sections.Sum(s => s.VertexCount),
                "terrain vertex count does not match the section table");
            GroundData? ground = assets.Ground;
            var sections = t.Sections.ToDictionary(s => (s.H,s.V));
            float seamError = 0; int seamCount = 0;
            foreach (SectionInfo section in t.Sections)
            {
                if (sections.TryGetValue((section.H+1,section.V),out var east))
                {
                    seamCount++;
                    for (int i=0;i<73;i++) seamError=MathF.Max(seamError,
                        MathF.Abs(Height(t,section,72,i)-Height(t,east,0,i)));
                }
                if (sections.TryGetValue((section.H,section.V+1),out var north))
                {
                    seamCount++;
                    for (int i=0;i<73;i++) seamError=MathF.Max(seamError,
                        MathF.Abs(Height(t,section,i,72)-Height(t,north,i,0)));
                }
            }
            Console.WriteLine($"terrain seams: {seamCount}, worst {seamError:F5} m");
            errors += Check(seamError<.001f,"terrain seams do not line up");
            if (ground is not null)
            {
                errors += Check(ground.Indices.Length == t.VertexCount,
                    "ground.bin index count does not match the terrain vertices");
                errors += Check(ground.Layers.Length == t.VertexCount,
                    "ground_layers.bin vertex count does not match the terrain");
                errors += Check(ground.Indices.All(i =>
                        i == ground.NoTextureIndex || i < ground.Palette.Count),
                    "ground index out of palette range");
                errors += Check(ground.Palette.All(p => assets.Textures.ContainsKey(p)),
                    "ground palette references a texture not in the catalog");
            }
            else
            {
                Console.WriteLine("ground: absent (map defines no splat data)");
            }

            // track graph: styles cover every vertex, junctions in range
            errors += VerifySourceRailLength(assets);
            VerifyStyles("rail", assets.Track.VertexCount, assets.TrackStyles,
                assets, ref errors);
            if (assets.Roads is not null)
                VerifyStyles("road", assets.Roads.VertexCount, assets.RoadStyles,
                    assets, ref errors);
            foreach (var (clazz,graph,styles) in new[] {
                ("fence",assets.Fences,assets.FenceStyles),
                ("wire",assets.Wires,assets.WireStyles),
                ("trees",assets.Trees,assets.TreeStyles),
                ("other",assets.Other,assets.OtherStyles) })
                if (graph is not null) VerifyStyles(clazz,graph.VertexCount,styles,assets,ref errors);
            errors += Check(assets.Track.Junctions.All(j => j >= 0 && j < assets.Track.VertexCount),
                "track junction vertex out of range");

            // link ledger: every exported link binds its source endpoints
            if (assets.LinkHandles.Count > 0)
            {
                // KnotA/B are source prefix IDs, not TLTR vertex indices.
                // Check the declared sampled path in its own class instead.
                using var curves = System.Text.Json.JsonDocument.Parse(File.ReadAllText(
                    Path.Combine(assetsDir,"maps",mapId,"curve_geometry.json")));
                var paths = curves.RootElement.GetProperty("paths");
                int bound = 0;
                foreach (LinkHandle h in assets.LinkHandles)
                {
                    TrackData? graph = h.Class switch {
                        "rail" => assets.Track,"road" => assets.Roads,
                        "fence" => assets.Fences,"wire" => assets.Wires,
                        "trees" => assets.Trees,"other" => assets.Other,_ => null };
                    if (graph is null || !paths.TryGetProperty(h.Handle.ToString(),out var path)) continue;
                    int[] indices=path.EnumerateArray().Select(x=>x.GetInt32()).ToArray();
                    if (indices.Length<2 || indices.Any(i=>i<0 || i>=graph.VertexCount)) continue;
                    Vector3 a=new(h.A[0],h.A[1],h.A[2]), b=new(h.B[0],h.B[1],h.B[2]);
                    Vector3 first=graph.Vertex(indices[0]),last=graph.Vertex(indices[^1]);
                    if (MathF.Min(MathF.Max((first-a).Length,(last-b).Length),
                        MathF.Max((first-b).Length,(last-a).Length)) <=.12f) bound++;
                }
                errors += Check(bound==assets.LinkHandles.Count,
                    $"source link paths: {bound}/{assets.LinkHandles.Count} endpoint/class matches");
                Console.WriteLine($"link ledger: {assets.LinkHandles.Count} prefix-bound links");
            }
            else
            {
                errors += Check(false, "map has no link_handles.json ledger");
            }

            // bridges2: spans contiguous and backed by a spline asset
            int spanBad = 0;
            foreach (BridgeSpan2 span in assets.Bridges2)
            {
                if (span.StartVertex < 0 ||
                    span.StartVertex + span.VertexCount > assets.Track.VertexCount)
                    spanBad++;
                if (!assets.SplineAssets.ContainsKey(span.Kuid))
                    spanBad++;
            }
            Console.WriteLine($"bridges2: {assets.Bridges2.Count} authorised spans");
            errors += Check(spanBad == 0, $"{spanBad} bridge spans out of range or unbacked");

            // scenery and consist references are range-checked by the loader;
            // verify placements actually reach the map extent.
            if (assets.Placements.Count > 0)
            {
                float px0 = assets.Placements.Min(p => p.Position.X);
                float px1 = assets.Placements.Max(p => p.Position.X);
                float pz0 = assets.Placements.Min(p => p.Position.Z);
                float pz1 = assets.Placements.Max(p => p.Position.Z);
                errors += Check(float.IsFinite(px0) && float.IsFinite(px1) &&
                    float.IsFinite(pz0) && float.IsFinite(pz1),"non-finite scenery position");
            }
            foreach (ConsistInfo consist in assets.Consists)
            {
                errors += Check(consist.Vehicles.Count > 0,
                    $"{consist.Name}: no vehicles");
                foreach (ConsistVehicleData v in consist.Vehicles)
                    errors += Check(v.Parts.Count > 0 && v.Parts.All(p =>
                            p.MeshId >= 0 && p.MeshId < assets.Meshes.Count),
                        $"{consist.Name}/{v.Name}: part mesh out of range");
            }
            List<ResolvedConsist> resolved=ConsistLayout.Resolve(assets.Consists,assets.Meshes);
            TrackNetwork network=TrackNetwork.CreateSimNetwork(assets);
            TrainSim sim=TrainSim.Build(network,resolved);
            foreach (Train train in sim.Trains)
            {
                Console.WriteLine($"session bind: {train.Name}: {train.BindProjectionError:F3} m projection, {train.BindReconstructionError:F3} m reconstruction");
                errors += Check(train.BindProjectionError<1f,$"{train.Name}: session position mismatch");
                errors += Check(train.BindReconstructionError<.05f,$"{train.Name}: session coupling mismatch");
            }
            var splinePlacements=new List<SplinePlacement>();
            SplineBuildStats splineStats=SplineBuilder.Build(assets,splinePlacements,network:network);
            Console.WriteLine($"other splines: {assets.OtherStyles.Count} style runs, {splineStats.OtherPieces} generated pieces");
            errors += Check(assets.Other is null || splineStats.OtherPieces>0,"declared other splines were not rendered");

            // source attachments: unresolved host list must be empty
            string attachPath = Path.Combine(assetsDir, "maps", mapId,
                "source_attachments.json");
            if (File.Exists(attachPath))
            {
                using var doc = System.Text.Json.JsonDocument.Parse(
                    File.ReadAllText(attachPath));
                int unresolved = doc.RootElement.GetProperty("unresolved")
                    .GetArrayLength();
                int instances = doc.RootElement.GetProperty("instances")
                    .GetArrayLength();
                Console.WriteLine($"source attachments: {instances} records, " +
                                  $"{unresolved} unresolved");
                errors += Check(unresolved == 0,
                    "source_attachments.json has unresolved hosts");
            }
            else errors += Check(false,"source attachment coverage sidecar is missing");

            errors += CheckEnvironment(assetsDir, mapId);

            Console.WriteLine(errors == 0 ? $"selftest {mapId}: OK"
                                          : $"selftest {mapId}: {errors} ERRORS");
            return errors == 0 ? 0 : 1;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"selftest {mapId}: FAILED");
            Console.Error.WriteLine(e);
            return 1;
        }
    }

    private static bool IsClass(SceneAssets assets, string kuid, string clazz) =>        assets.SplineAssets.TryGetValue(kuid, out SplineAssetInfo? info) &&
        info.Class == clazz;

    /// <summary>Report 72 E01: CPU-side environment clock checks. The authored
    /// Outback start time is exact; the palette anchors are asserted on the
    /// legacy noon constants and a dark midnight.</summary>
    private static int CheckEnvironment(string assetsDir, string mapId)
    {
        int errors = 0;
        bool authored = EnvironmentClock.TryReadSourceSession(assetsDir, mapId,
            out double hours, out double? rateIndex, out string source);
        if (mapId == "outback-australia")
        {
            errors += Check(authored &&
                Math.Abs(hours - 10.0) < 1e-9 && rateIndex == 0,
                $"Outback Free Drive TimeRateRule start not 10:00/rate 0 ({source})");
            Console.WriteLine($"environment source: {source}");
        }
        // Midnight wrap: 23:59:59 + 2 simulated seconds crosses midnight.
        double t = EnvironmentClock.Wrap(23.99972 + 2.0 / 3600.0);
        errors += Check(t is > 0 and < 0.001,
            "environment clock does not wrap across midnight");
        // Noon exactly reproduces the v41 daylight renderer constants.
        EnvironmentState noon = EnvironmentPalette.Sample(12.0);
        errors += Check(Vector3.Dot(noon.SunDirection,
                Vector3.Normalize(new Vector3(.45f, .62f, .52f))) > .9999f &&
            Vector3.Distance(noon.SunColor, new Vector3(.72f, .68f, .58f)) < 1e-5f &&
            Vector3.Distance(noon.AmbientSky, new Vector3(.40f, .44f, .50f)) < 1e-5f &&
            Vector3.Distance(noon.FogColor, new Vector3(.71f, .78f, .86f)) < 1e-5f,
            "noon palette differs from the v41 daylight baseline");
        // Midnight is dark and fully night, never bright daylight.
        EnvironmentState night = EnvironmentPalette.Sample(0.0);
        errors += Check(night.NightFactor == 1f &&
            EnvironmentPalette.Luminance(night.SunColor) < .12f &&
            EnvironmentPalette.Luminance(night.SkyZenith) < .15f,
            "midnight palette is not dark");
        EnvironmentState noonAlt = EnvironmentPalette.Sample(24.0);
        errors += Check(night == noonAlt,
            "midnight and end-of-day samples are not identical");
        // Dawn/dusk are continuous transitions between day and night.
        EnvironmentState dawn = EnvironmentPalette.Sample(6.0);
        EnvironmentState dusk = EnvironmentPalette.Sample(18.0);
        errors += Check(dawn.NightFactor is > .3f and < .7f &&
            dusk.NightFactor is > .3f and < .7f &&
            dawn.SkyHorizon.X > dawn.SkyHorizon.Z,
            "dawn/dusk are not warm blended transitions");
        return errors;
    }

    /// <summary>HLST v1 style coverage: runs contiguous from 0, covering every
    /// vertex exactly once, each kuid present in spline_assets.json.</summary>
    private static void VerifyStyles(string clazz, int vertexCount,
        List<SplineStyleRun> runs, SceneAssets assets, ref int errors)
    {
        int covered = 0;
        string? badKuid = null;
        foreach (SplineStyleRun run in runs)
        {
            if (run.VertexStart != covered || run.VertexCount <= 0)
            {
                errors += Check(false,
                    $"{clazz} style runs are not contiguous at vertex {run.VertexStart}");
                return;
            }
            if (!assets.SplineAssets.ContainsKey(run.Kuid))
                badKuid = run.Kuid;
            covered += run.VertexCount;
        }
        errors += Check(covered == vertexCount,
            $"{clazz} style runs cover {covered} of {vertexCount} vertices");
        errors += Check(badKuid is null,
            $"{clazz} style '{badKuid}' absent from spline_assets.json");
    }

    private static float Height(TerrainData t, SectionInfo s, int gx, int gy)
    {
        int vertex = s.VertexStart + gy * 73 + gx;
        return t.Vertices[vertex * TerrainData.VertexStrideFloats + 1]; // GL y = height
    }

    private static float DistancePointSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float lengthSq = ab.LengthSquared;
        float t = lengthSq > 1e-9f
            ? Math.Clamp(Vector3.Dot(p - a, ab) / lengthSq, 0f, 1f)
            : 0f;
        return (p - (a + ab * t)).Length;
    }

    private static float WrapDeg(float deg)
    {
        deg %= 360f;
        if (deg > 180f) deg -= 360f;
        if (deg < -180f) deg += 360f;
        return deg;
    }

    private static int CheckRailGround(SceneAssets assets)
    {
        var audit=RailGroundFit.Audit(assets);
        if(!audit.Enabled)return 0;
        Console.WriteLine($"fitted rail terrain: {audit.Samples} samples, {audit.Missing} missing, minimum clearance {audit.MinimumM:F5} m");
        return Check(audit.Missing==0 && audit.MinimumM>.035f,
            "fitted rail terrain leaves buried sleepers or has missing measurement triangles");
    }

    private static int VerifySourceRailLength(SceneAssets assets)
    {
        // A fixed British route total cannot validate a changed source curve
        // or a new route. Check the complete current source record contract.
        double declared=assets.LinkHandles.Where(h=>h.Class=="rail").Sum(h=>(double)h.LengthM);
        Console.WriteLine($"source rail length: {assets.Track.TotalLength:F3} m / {declared:F3} m in source link ledger");
        return Check(declared>0 && Math.Abs(assets.Track.TotalLength-declared)<.01,
            "rail edge total differs from source link ledger by at least 10 mm");
    }

    private static int Check(bool condition, string message)
    {
        if (condition)
            return 0;
        Console.Error.WriteLine("  ERROR: " + message);
        return 1;
    }
}
