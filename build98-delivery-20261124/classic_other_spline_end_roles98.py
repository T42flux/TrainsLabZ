"""Keep the authored A/B cap owners when drawing a welded Other spline."""

edit("SplineBuilder.cs", """        int[] runAt = RunLookup(spline.VertexCount, assets.OtherStyles);
        foreach (List<int> chain in Chains(spline))""", """        int[] runAt = RunLookup(spline.VertexCount, assets.OtherStyles);
        var sourceEnds = OtherSplineSourceEnds98(assets, spline);
        foreach (List<int> chain in Chains(spline))""")

edit("SplineBuilder.cs", """                int run = runAt[chain[first]], last = first + 1;
                while (last + 1 < chain.Count && runAt[chain[last]] == run) last++;
                List<int> section = chain.GetRange(first, last-first+1);
                first = last;
                string kuid = assets.OtherStyles[run].Kuid;
""", """                int run = runAt[chain[first]], last = first + 1;
                string kuid = assets.OtherStyles[run].Kuid;
                while (last + 1 < chain.Count && runAt[chain[last]] == run &&
                    sourceEnds.GetValueOrDefault((kuid, chain[last], chain[last - 1]))?.HasNeighbour != false &&
                    sourceEnds.GetValueOrDefault((kuid, chain[last], chain[last + 1]))?.HasNeighbour != false)
                    last++;
                List<int> section = chain.GetRange(first, last-first+1);
                first = last;
""")

edit("SplineBuilder.cs", """                bool reversed98 = false;
                var owners = assets.LinkHandles.Where(h => h.Class == "other" && h.Kuid == kuid &&
                    (new Vector3(h.A[0],h.A[1],h.A[2])-path[0]).Length < .01f &&
                    (new Vector3(h.B[0],h.B[1],h.B[2])-path[^1]).Length < .01f).ToList();
                if (owners.Count == 0 && assets.LinkHandles.Any(h => h.Class == "other" && h.Kuid == kuid &&
                    (new Vector3(h.B[0],h.B[1],h.B[2])-path[0]).Length < .01f &&
                    (new Vector3(h.A[0],h.A[1],h.A[2])-path[^1]).Length < .01f)) {path.Reverse();_sampleIndices20261106?.Remove(path);reversed98=true;}
""", """                var firstSource = sourceEnds.GetValueOrDefault((kuid, section[0], section[1]));
                var lastSource = sourceEnds.GetValueOrDefault((kuid, section[^1], section[^2]));
                bool reversed98 = (firstSource?.AtStart, lastSource?.AtStart) switch
                {
                    (false, true or null) or (null, true) => true,
                    (null, null) => LegacyOtherSplineReversed98(assets.LinkHandles, kuid, path),
                    _ => false,
                };
                if (reversed98)
                {
                    path.Reverse();
                    (firstSource, lastSource) = (lastSource, firstSource);
                }
                bool? firstIsSourceStart = firstSource?.AtStart, lastIsSourceStart = lastSource?.AtStart;
""")

edit("SplineBuilder.cs", """                bool openStart98 = body.Count == 0 || (reversed98 ? capEnd98 : capStart98);
                bool openEnd98 = body.Count == 0 || (reversed98 ? capStart98 : capEnd98);
                var start = openStart98 ? asset.Roles.GetValueOrDefault("initiator") : null;
                var end = openEnd98 ? asset.Roles.GetValueOrDefault("terminator") : null;
""", """                bool openStart98 = body.Count == 0 ||
                    (reversed98 ? capEnd98 : capStart98) && firstSource?.HasNeighbour != true;
                bool openEnd98 = body.Count == 0 ||
                    (reversed98 ? capStart98 : capEnd98) && lastSource?.HasNeighbour != true;
                var initiator = asset.Roles.GetValueOrDefault("initiator");
                var terminator = asset.Roles.GetValueOrDefault("terminator");
                var start = openStart98 ? (firstIsSourceStart == false ? terminator : initiator) : null;
                var end = openEnd98 ? (lastIsSourceStart == true ? initiator : terminator) : null;
                // A terminator authored behind its origin points outward from the positive-run body.
                var endBasis = ModuleFitBasis(assets, terminator ?? []);
                var bodyBasis = ModuleFitBasis(assets, body);
                bool terminatorOutward = endBasis.Anchor + endBasis.Span * .5f < 0 &&
                                         bodyBasis.Anchor + bodyBasis.Span * .5f > 0;
""")

edit("SplineBuilder.cs", """                if (start is { Count: > 0 }) { Module(start,0,startCap); seat=startCap; }
""", """                if (start is { Count: > 0 })
                {
                    Module(start, 0, startCap, firstIsSourceStart == false && !terminatorOutward);
                    seat = startCap;
                }
""")

edit("SplineBuilder.cs", """                if (end is { Count: > 0 })
                {
                    var endBasis = ModuleFitBasis(assets,end);
                    var bodyBasis = ModuleFitBasis(assets,body);
                    // A terminator authored behind its origin must point outward
                    // from the positive-run body. Rotate its whole frame, not only Z.
                    bool reverse = endBasis.Anchor + endBasis.Span*.5f < 0 &&
                                   bodyBasis.Anchor + bodyBasis.Span*.5f > 0;
                    Module(end,endAt,length-endAt,reverse);
                }
""", """                if (end is { Count: > 0 })
                    Module(end, endAt, length - endAt, lastIsSourceStart == true || terminatorOutward);
""")

edit("SplineBuilder.cs", """    // Fit the repeating surface to its cell. A minority of parts can overhang
""", """    private readonly record struct OtherSplineSourceEnd98(bool AtStart, bool? HasNeighbour);

    private static Dictionary<(string Style, int End, int Neighbour), OtherSplineSourceEnd98?> OtherSplineSourceEnds98(
        SceneAssets assets, TrackData bank)
    {
        var ends = new Dictionary<(string, int, int), OtherSplineSourceEnd98?>();
        var route = assets.AuthoredRoute;
        foreach (var link in assets.LinkHandles)
        {
            if (link.Class != "other" || !assets.SplineAssets.TryGetValue(link.Kuid, out var asset) ||
                !(asset.Roles.ContainsKey("initiator") || asset.Roles.ContainsKey("terminator")) ||
                !assets.SourceLinkPaths.TryGetValue(link.Handle, out var path) || path.Length < 2 ||
                (uint)path[0] >= (uint)bank.VertexCount || (uint)path[1] >= (uint)bank.VertexCount ||
                (uint)path[^1] >= (uint)bank.VertexCount || (uint)path[^2] >= (uint)bank.VertexCount)
                continue;
            var first = bank.Vertex(path[0]);
            var last = bank.Vertex(path[^1]);
            var a = new Vector3(link.A[0], link.A[1], link.A[2]);
            var b = new Vector3(link.B[0], link.B[1], link.B[2]);
            bool forward = (first - a).Length < .01f && (last - b).Length < .01f;
            bool backward = (first - b).Length < .01f && (last - a).Length < .01f;
            if (forward == backward) continue;
            bool hasExactOwner = route is not null && route.Links.TryGetValue(link.Handle, out var native) &&
                native.Kuid == link.Kuid && native.Start == link.KnotA && native.End == link.KnotB;
            bool? before = hasExactOwner ? HasNeighbour((uint)link.KnotA, link.Handle) : null;
            bool? after = hasExactOwner ? HasNeighbour((uint)link.KnotB, link.Handle) : null;
            Add((link.Kuid, path[0], path[1]), new(forward, forward ? before : after));
            Add((link.Kuid, path[^1], path[^2]), new(backward, backward ? before : after));
        }
        return ends;

        bool HasNeighbour(uint knotId, uint handle) =>
            route!.Knots.TryGetValue(knotId, out var knot) && knot.Handles.Contains(handle) &&
            NativeJunctionController.SelectExit(knot, knot.SelectedBranch, handle) is uint selected &&
            route.Links.TryGetValue(selected, out var neighbour) &&
            (neighbour.Start == knotId || neighbour.End == knotId);

        void Add((string, int, int) key, OtherSplineSourceEnd98 end)
        {
            if (!ends.TryAdd(key, end) && ends[key] != end) ends[key] = null;
        }
    }

    private static bool LegacyOtherSplineReversed98(List<LinkHandle> handles, string style, List<Vector3> path)
    {
        bool backward = false;
        foreach (var handle in handles)
        {
            if (handle.Class != "other" || handle.Kuid != style) continue;
            var a = new Vector3(handle.A[0], handle.A[1], handle.A[2]);
            var b = new Vector3(handle.B[0], handle.B[1], handle.B[2]);
            if ((a - path[0]).Length < .01f && (b - path[^1]).Length < .01f) return false;
            backward |= (b - path[0]).Length < .01f && (a - path[^1]).Length < .01f;
        }
        return backward;
    }

    // Fit the repeating surface to its cell. A minority of parts can overhang
""")

edit("SurveyorSourceGeometry20.cs", """            // Claude, 2 Dec 2026: an "other" spline (platform, wall, kerb) draws its authored initiator/terminator
            // only where its run is open, as Driver's BuildOtherSplines does over welded chains. A knot continues the
            // run when exactly two "other" links meet there and both use this link's style.
            var otherEnds98 = new Dictionary<uint, List<AuthoredRouteLink>>();
            foreach (var otherLink98 in source.Links.Values)
            {
                if (!_actual.SplineAssets.TryGetValue(otherLink98.Kuid, out var otherAsset98) || otherAsset98.Class != "other")
                    continue;
                foreach (uint end98 in new[] { otherLink98.Start, otherLink98.End })
                {
                    if (!otherEnds98.TryGetValue(end98, out var at98)) otherEnds98.Add(end98, at98 = new());
                    at98.Add(otherLink98);
                }
            }
            bool OpenOtherEnd98(uint knot98, AuthoredRouteLink owner98) =>
                !otherEnds98.TryGetValue(knot98, out var meeting98) || meeting98.Count != 2 ||
                meeting98.Any(other98 => other98.Kuid != owner98.Kuid);
""", """            // Native stretch 0x606a2c queries endpoint continuation through 0x5ff754/0x5ff7d4.
            bool OpenOtherEnd98(uint knot, AuthoredRouteLink owner) =>
                catalog.Neighbour(knot, owner.Id) is null;
""")

edit("SurveyorSplinePlacement98.cs", """                    // Claude, 2 Dec 2026: as SurveyorSourceGeometry20 publishes it, an end continues its run when
                    // exactly two "other" links of one style meet there; the draft being placed counts as one of them.
                    string draftStyle98 = FormattableString.Invariant(
                        $"{unchecked((int)span.Resource.PackedUser)}:{span.Resource.Content}");
                    bool Open98(uint? knot)
                    {
                        if (knot is not uint id) return true;
                        var meeting98 = new List<string>();
                        if (graph98.Knots.TryGetValue(id, out var point98))
                            foreach (uint handle98 in point98.Handles)
                                if (handle98 != uint.MaxValue && graph98.Links.TryGetValue(handle98, out var other98) &&
                                    _actual.SplineAssets.TryGetValue(other98.Kuid, out var otherAsset98) &&
                                    otherAsset98.Class == "other")
                                    meeting98.Add(other98.Kuid);
                        if (span.StartKnot == id || span.EndKnot == id) meeting98.Add(draftStyle98);
                        return meeting98.Count != 2 || meeting98.Any(kuid => kuid != selected.Kuid);
                    }
                    capStart98 = Open98(original is null ? span.StartKnot : original.Start);
                    capEnd98 = Open98(original is null ? span.EndKnot : original.End);
""", """                    bool Open(uint? endpoint, sbyte branch)
                    {
                        if (endpoint is not uint id || !graph98.Knots.TryGetValue(id, out var knot)) return true;
                        // Use the draft's authored slot and side, as PlacementCurve98 does for the live refit.
                        if (span.StartKnot == id || span.EndKnot == id)
                        {
                            var handles = knot.Handles.ToArray();
                            int free = Array.IndexOf(handles, uint.MaxValue);
                            if (free >= 0)
                            {
                                var groups = knot.Groups.ToArray();
                                handles[free] = DraftHandle98;
                                groups[free] = span.StartKnot == id ? span.StartSide : span.EndSide;
                                knot = knot with { Handles = handles, Groups = groups };
                            }
                        }
                        uint current = original?.Id ?? DraftHandle98;
                        return !knot.Handles.Contains(current) ||
                            NativeJunctionController.SelectExit(knot, branch, current) is not uint replacement ||
                            replacement != DraftHandle98 && !graph98.Links.ContainsKey(replacement);
                    }
                    capStart98 = Open(original is null ? span.StartKnot : original.Start, state.PlacementStartBranch98);
                    capEnd98 = Open(original is null ? span.EndKnot : original.End, state.PlacementEndBranch98);
""")
