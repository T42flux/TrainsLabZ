"""Attach the two Highland searchlight families' original lamp tables to their saved poses."""

add("HighlandSearchlights98.cs")
edit("Scene.Lighting.cs", 'using OpenTK.Mathematics;\n', 'using OpenTK.Mathematics;\nusing TrainzLab.Assets;\n')
edit("JunctionOverlay.cs", '''                    _labelAtVertex.Add(vertex, lever);
''', '''                    if (!_labelAtVertex.TryAdd(vertex, lever) && !ReferenceEquals(_labelAtVertex[vertex], lever))
                        throw new InvalidDataException("Multiple Highland lever actors own one fitted vertex.");
''')

edit("AssetLoader.HighlandTracksideVisuals98.cs", '''    private static void AppendHighlandTracksideVisuals98(string mapDirectory, string catalogue,
''', '''    private static IReadOnlyDictionary<string, HighlandSearchlight98>? AppendHighlandTracksideVisuals98(
        string assets, string mapDirectory, string catalogue,
''')
edit("AssetLoader.HighlandTracksideVisuals98.cs", '''        if (!map.TryGetProperty("externalHighlandTracksideVisuals98", out var declaration))
            return;
''', '''        if (!map.TryGetProperty("externalHighlandTracksideVisuals98", out var declaration))
            return null;
''')
edit("AssetLoader.HighlandTracksideVisuals98.cs", '''        var modelUses = new Dictionary<string, int>(StringComparer.Ordinal);
''', '''        var modelUses = new Dictionary<string, int>(StringComparer.Ordinal);
        var aspects = new Dictionary<string, IReadOnlyDictionary<int, HighlandSearchlight98.Aspect>>(StringComparer.Ordinal);
        var lamps = new Dictionary<string, HighlandSearchlight98>(StringComparer.Ordinal);
''')
edit("AssetLoader.HighlandTracksideVisuals98.cs", '''            modelUses[kuid] = modelUses.GetValueOrDefault(kuid) + 1;
''', '''            modelUses[kuid] = modelUses.GetValueOrDefault(kuid) + 1;
            if (kuid is "-12:214" or "-12:24004")
            {
                if (!aspects.TryGetValue(kuid, out var table))
                    aspects.Add(kuid, table = HighlandSearchlight98.ReadAspects(assets, model));
                string actor = "native:route:" + row.GetProperty("recordId").GetUInt32();
                lamps.Add(actor, new(kuid, placements.Count + prepared.Count, table));
            }
''')
edit("AssetLoader.HighlandTracksideVisuals98.cs", '''                Name = part.Name, SourceAttached = true
            });
    }
''', '''                Name = part.Name, SourceAttached = true
            });
        if (lamps.Count != 185) throw new InvalidDataException("The Highland searchlight actor bank is incomplete.");
        return lamps;
    }
''')
edit("AssetLoader.cs", '''        AppendHighlandTracksideVisuals98(mapDir, catalogDir, mapMan, authoredRoute, materials, meshes, textures, placements);
''', '''        var highlandSearchlights = AppendHighlandTracksideVisuals98(assetsDir, mapDir, catalogDir, mapMan,
            authoredRoute, materials, meshes, textures, placements);
''')
edit("AssetLoader.cs", '''            HighlandStaticExpansion98 = highlandStaticExpansion98,
''', '''            HighlandStaticExpansion98 = highlandStaticExpansion98,
            HighlandSearchlights98 = highlandSearchlights,
''')
edit("Scene.Lighting.cs", '''            var state=states[info.Index];
#if TRAINZLAB_SURVEYOR_90S1
''', '''            var state=states[info.Index];
            if (scene.Assets.HighlandSearchlights98 is { } searchlights && info.Kuid is "-12:214" or "-12:24004")
            {
                HighlandSearchlight98? light = null;
                foreach (string id in info.RecordIds)
                    if (searchlights.TryGetValue(id, out light)) break;
                if (light is null || light.Kuid != info.Kuid) { UnboundSignalsLastFrame++; continue; }
                if (!state.Decided || !state.Lit || !scene.LightingPlacementVisible98(light.Placement) ||
                    !light.Aspects.TryGetValue(state.State, out var aspect) || !FlashVisible(time, aspect.Frequency, aspect.Offset, aspect.Duty)) continue;
                Matrix4 pose = scene.LightingPlacementTransform(light.Placement);
                string key = light.CoronaKey;
                if (!coronas.TryGetValue(key, out var corona)) coronas[key] = corona = NativeLighting.SignalCorona();
                output.Add(new(Vector3.TransformPosition(aspect.Position, pose), Vector3.One, .15f,
                    Vector3.Normalize(Vector3.TransformNormal(aspect.Facing, pose)), aspect.Texture, Corona: corona));
                SignalLightsLastFrame++;
                continue;
            }
#if TRAINZLAB_SURVEYOR_90S1
''')
