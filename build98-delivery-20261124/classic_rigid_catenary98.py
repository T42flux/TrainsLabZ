"""Use the original rigid TrackSpec seating for authored one-body catenary."""

edit('ClassicSourceSplines98.cs', r'''            if (rigidLegacyRoad && (splineClass != "road" || normalizedType == "catenary" || modern ||''',
    r'''            if (rigidLegacyRoad && (splineClass != "road" || modern ||''')

edit('LocalKuidAddons98.cs', r'''        if (!owner.RigidLegacyRoad || asset.Class != owner.Class || asset.SegmentLengthM != owner.Length ||
            asset.GroundedOffsetM != owner.Grounded || asset.Upright != owner.Upright || asset.Roles.Count != 1)''',
    r'''        if (!owner.RigidLegacyRoad || asset.Class != owner.Class || asset.SegmentLengthM != owner.Length ||
            !asset.SourceType.Equals(owner.Type, StringComparison.OrdinalIgnoreCase) ||
            asset.GroundedOffsetM != owner.Grounded || asset.Upright != owner.Upright ||
            asset.Roles.Count != 1 || !asset.Roles.ContainsKey("body"))''')

roles = 'SplineBuilder.ClassicImportedRoles98.cs'
edit(roles, r'''    private sealed record ImportedSplineModule98(List<SplineAssetMeshInfo> Meshes, float Origin, float Width);''',
    r'''    private static bool UsesClassicRigidCatenary98(SplineAssetInfo asset) =>
        asset.RigidLegacyRoad98 && asset.SourceType.Trim().Equals("Catenary", StringComparison.OrdinalIgnoreCase);

    private sealed record ImportedSplineModule98(List<SplineAssetMeshInfo> Meshes, float Origin, float Width);''')

edit(roles, r'''                    stats.RoadPieces++;
                }
            }
            position = next;''',
    r'''                    if (UsesClassicRigidCatenary98(asset)) stats.WirePieces++;
                    else stats.RoadPieces++;
                }
            }
            position = next;''')

edit('SplineBuilder.Surveyor20.cs',
    r'''        if (asset.SourceType.Equals("Catenary", StringComparison.OrdinalIgnoreCase) || asset.Kuid == "-12:220")''',
    r'''        if (UsesClassicRigidCatenary98(asset))
            EmitImportedClassSpline98(view, stats, asset, actualCurrentPath, null, 0f, false, null, null);
        else if (asset.SourceType.Equals("Catenary", StringComparison.OrdinalIgnoreCase) || asset.Kuid == "-12:220")''')

driver = 'SplineBuilder.cs'
edit(driver, r'''                if (importedDirections is not null && UsesClassicImportedRoles98(asset) &&
                    !carriedRoadPairs.Contains((chain[k], chain[k + 1])) && !carriedRoadPairs.Contains((chain[k + 1], chain[k])))''',
    r'''                bool rigidCatenary = UsesClassicRigidCatenary98(asset);
                if (importedDirections is not null && UsesClassicImportedRoles98(asset) &&
                    (rigidCatenary || !carriedRoadPairs.Contains((chain[k], chain[k + 1])) && !carriedRoadPairs.Contains((chain[k + 1], chain[k]))))''')
edit(driver, r'''                        !carriedRoadPairs.Contains((chain[end], chain[end + 1])) && !carriedRoadPairs.Contains((chain[end + 1], chain[end])) &&''',
    r'''                        (rigidCatenary || !carriedRoadPairs.Contains((chain[end], chain[end + 1])) && !carriedRoadPairs.Contains((chain[end + 1], chain[end]))) &&''')
edit(driver, r'''                    bool conform = fix23 && clazz == "road" && (authored || RunClassEquals(assets, styles, runAt[chain[k]], clazz));''',
    r'''                    bool conform = fix23 && clazz == "road" && !rigidCatenary &&
                        (authored || RunClassEquals(assets, styles, runAt[chain[k]], clazz));''')
