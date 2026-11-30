"""Bend Northbay's verified continuous wire panels and keep the posts upright."""

edit("SplineBuilder.cs",
    """            uint chainSeed = Hash((uint)chain[0] * 2654435761u);
            Dictionary<int, SplineModulePlan98?>? modulePlans = null;""",
    """            uint chainSeed = Hash((uint)chain[0] * 2654435761u);
            List<Vector3>? fittedFencePath = null;
            Dictionary<int, SplineModulePlan98?>? modulePlans = null;""")
edit("SplineBuilder.cs",
    """    private static void BuildSplineClass(SceneAssets assets, TrackData? spline,""",
    """    private static bool UsesNorthbayFenceFit98(SceneAssets assets, string kuid) =>
        assets.MapId == NorthbayFreeDrive98.MapId && assets.SourceRailTopology98 && kuid is "-1:1018" or "-1:101183";

    private static void BuildSplineClass(SceneAssets assets, TrackData? spline,""")
edit("SplineBuilder.cs",
    """                var (groups, posts, starts, ends, tileParts, period) = plan;

                while (nextAt <= dist + len - 1e-5f)""",
    """                var (groups, posts, starts, ends, tileParts, period) = plan;
                bool originalWireFence = fix24 && clazz == "fence" && UsesNorthbayFenceFit98(assets, run.Kuid);
                if (originalWireFence) period = asset.SegmentLengthM;

                while (nextAt <= dist + len - 1e-5f)""")
edit("SplineBuilder.cs",
    """                    (float tz0, float tz1) = EmitRunSpan(assets, emit);
                    float span = tz1 - tz0;""",
    """                    if (originalWireFence)
                    {
                        // The German 3 m panel has an authored 2.9 m cadence.
                        // Project the panel across the bend and keep its overlap.
                        fittedFencePath ??= chainPts.ToList();
                        float finalScale = MathF.Min(1f, (chainLen - nextAt) / period);
                        foreach (var panel in emit.Where(mesh => mesh.LengthM >= .5f))
                        {
                            BendModule(assets, stats, fittedFencePath, chainLen, panel, nextAt, 0f, 0f, lift, finalScale);
                            stats.FencePieces++;
                        }
                        emit.RemoveAll(mesh => mesh.LengthM >= .5f);
                        Matrix4 postModel = Orient(dir) * Matrix4.CreateTranslation(pos + new Vector3(0f, lift, 0f));
                        if (EmitChecked(assets, placements, stats, clazz, run.Kuid, emit, ref postModel, pos, corridor, fix24, network))
                            stats.FencePieces += emit.Count;
                        emitCount++;
                        nextAt += period;
                        continue;
                    }

                    (float tz0, float tz1) = EmitRunSpan(assets, emit);
                    float span = tz1 - tz0;""")
edit("SplineBuilder.cs",
    """                dist += len;
            }
        }
        }
        finally{_roadBatch926=previousBatch926;batch926?.Dispose();}""",
    """                dist += len;
            }
            int lastRun = drawRun[chain[^2]];
            if (fittedFencePath is not null && lastRun >= 0 &&
                UsesNorthbayFenceFit98(assets, styles[lastRun].Kuid))
            {
                // The supported source fences declare the same upright mesh as their terminator.
                string kuid = styles[lastRun].Kuid;
                var posts = assets.SplineAssets[kuid].Meshes.Where(mesh => mesh.LengthM < .5f).ToList();
                Sample(fittedFencePath, chainLen, out Vector3 end, out Vector3 tangent);
                Matrix4 model = Orient(tangent) * Matrix4.CreateTranslation(end + new Vector3(0f, lift, 0f));
                if (EmitChecked(assets, placements, stats, clazz, kuid, posts, ref model, end, corridor, fix24, network))
                    stats.FencePieces += posts.Count;
            }
        }
        }
        finally{_roadBatch926=previousBatch926;batch926?.Dispose();}""")
