"""Use the same stitched rail fitting in Surveyor and retain map-only train save provenance."""

edit("SplineBuilder.NorthbayFittedRail98.cs",
    "    private static bool UsesNorthbayFittedRail98(", "    internal static bool UsesNorthbayFittedRail98(")
edit("SplineBuilder.NorthbayFittedRail98.cs",
    """        SplineAssetInfo asset, NativePortCurveState state, NativeAuthoredTrackRoute route, uint handle)
    {
        // The short stitched body must fill""",
    """        SplineAssetInfo asset, NativePortCurveState state, NativeAuthoredTrackRoute route, uint handle)
        => EmitNorthbayFittedRail98(assets, stats, asset, state, handle,
            arc => route.Position(new NativeTrackCoordinate(checked((int)handle), arc, true)));

    private static void EmitNorthbayFittedRail98(SceneAssets assets, SplineBuildStats stats,
        SplineAssetInfo asset, NativePortCurveState state, uint handle, Func<float, Vector3> pointAt)
    {
        // The short stitched body must fill""")
edit("SplineBuilder.NorthbayFittedRail98.cs",
    """        int span = checked((int)handle);
        Vector3 Point(float arc) => route.Position(new NativeTrackCoordinate(span, arc, true));
""", "")
edit("SplineBuilder.NorthbayFittedRail98.cs", "Vector3 origin = Point(start);", "Vector3 origin = pointAt(start);")
edit("SplineBuilder.NorthbayFittedRail98.cs", "Vector3 centerlinePoint = Point(sample) +", "Vector3 centerlinePoint = pointAt(sample) +")
edit("SplineBuilder.NorthbayFittedRail98.cs",
    """            }
        }
    }
}""",
    """            }
        }
    }

#if TRAINZLAB_SURVEYOR_90S1
    internal static IReadOnlyList<Surveyor.Backend20.SurveyorSourceMesh20> BuildNorthbaySurveyorFittedRail98(
        SceneAssets assets, SplineAssetInfo asset, NativePortCurveState state, uint handle, Func<float, Vector3> pointAt)
    {
        var stats = new SplineBuildStats();
        EmitNorthbayFittedRail98(assets, stats, asset, state, handle, pointAt);
        stats.FinishBentMeshes();
        return Surveyor.Backend20.SurveyorSourceMesh20.FromProduction(handle, assets, stats.BentMeshes,
            Array.Empty<SplinePlacement>());
    }
#endif
}""")

edit("SurveyorSourceGeometry20.cs",
    """            PlainSplineOutput98 EmitPlain(PlainSplineEmission98 input)""",
    """            Func<float, Vector3> ProjectedArc98(NativePortCurveState state, uint handle)
            {
                var sampled = state.Cache.SamplingCurve();
                return arc =>
                {
                    var p = sampled.PositionAt(arc);
                    uint sector = state.Sector;
                    p = projection.Projection.Project(handle, ref sector, p);
                    return new(p.X + (short)sector * 720f, p.Z, -(p.Y + (short)(sector >> 16) * 720f));
                };
            }

            PlainSplineOutput98 EmitPlain(PlainSplineEmission98 input)""")
edit("SurveyorSourceGeometry20.cs",
    """                using (sampledSections is null ? null : view.Terrain.ObserveSplineSections98(sampledSections))
                    produced=SplineBuilder.BuildSurveyorSourceWithShades98(view,input.Link,input.Path,
                        input.PreservesCurve,input.RoadDeck,readAuthoredShades,indexPaths98);""",
    """                if (SplineBuilder.UsesNorthbayFittedRail98(_actual, input.Asset))
                {
                    var state = curves[input.Link.Id];
                    produced = SplineBuilder.BuildNorthbaySurveyorFittedRail98(_actual, input.Asset, state,
                        input.Link.Id, ProjectedArc98(state, input.Link.Id));
                }
                else
                {
                    using (sampledSections is null ? null : view.Terrain.ObserveSplineSections98(sampledSections))
                        produced=SplineBuilder.BuildSurveyorSourceWithShades98(view,input.Link,input.Path,
                            input.PreservesCurve,input.RoadDeck,readAuthoredShades,indexPaths98);
                }""")
edit("SurveyorSourceGeometry20.cs",
    """                        var sampled = state.Cache.SamplingCurve();
                        Vector3 Position(float arc)
                        {
                            var p = sampled.PositionAt(arc);
                            uint sector = state.Sector;
                            p = projection.Projection.Project(link.Id, ref sector, p);
                            return new(p.X + (short)sector * 720f, p.Z, -(p.Y + (short)(sector >> 16) * 720f));
                        }
                        var modules = new List<ExternalSplineLodModule98>();
                        SplineBuilder.EmitExternalRouteLodLink98(source, link, lodStyle, _terrain, state, Position, modules);""",
    """                        var modules = new List<ExternalSplineLodModule98>();
                        SplineBuilder.EmitExternalRouteLodLink98(source, link, lodStyle, _terrain, state,
                            ProjectedArc98(state, link.Id), modules);""")
edit("SurveyorSourceGeometry20.cs",
    """                bool sameTerrainOther = link.Kind == "tSkt" && asset.Class == "other";""",
    """                bool sameTerrainOther = (link.Kind == "tSkt" && asset.Class == "other") ||
                    SplineBuilder.UsesNorthbayFittedRail98(_actual, asset);""")

edit("NativeTrainAuthoring93.cs",
    "    private readonly byte[] originalRoute,originalProfile;",
    """    private readonly byte[] originalRoute,originalProfile;
    private readonly bool absentProfile98;""")
edit("NativeTrainAuthoring93.cs",
    """        profile=new(profileDat,true,absentProfile98);""",
    """        this.absentProfile98 = absentProfile98;
        profile=new(profileDat,true,absentProfile98);""")
edit("NativeTrainAuthoring93.cs",
    """    {Ready();var proof=new NativeTrainAuthoring93(originalRoute,originalProfile);proof.AdmitInstalledStock93(installedSources);proof.Reopen(CaptureAuthority(),actualRoute,actualProfile);}""",
    """    {
        Ready();
        var proof = new NativeTrainAuthoring93(originalRoute, originalProfile, absentProfile98);
        proof.AdmitInstalledStock93(installedSources);
        proof.Reopen(CaptureAuthority(), actualRoute, actualProfile);
    }""")
edit("NativeTrainAuthoring93.cs",
    """new TrainzLab.Engine.Surveyor.Backend20.SurveyorProfileTrains20(beforeProfile).ValidateSave(beforeProfile,actualProfile);""",
    """new TrainzLab.Engine.Surveyor.Backend20.SurveyorProfileTrains20(beforeProfile, absentProfile98).ValidateSave(beforeProfile,actualProfile);""")
edit("NativeTrainAuthoring93.cs",
    """        var constructions = authority.Constructions.ToDictionary(recipe => recipe.Target);""",
    """        var constructions = authority.Constructions.ToDictionary(recipe => recipe.Target);
        if (absentProfile98 && (actualProfile.Length != 0 || constructions.Keys.Any(key => key.Session)))
            throw new InvalidDataException("The route train receipt cannot own a session on a map-only save.");""")
