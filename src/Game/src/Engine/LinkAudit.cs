using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>
/// report 42: raw-handle link audit. Resolves every link_handles.json record
/// against the loaded bins and reports, per raw handle, the authored identity,
/// the resolved source/union edges, drivability, the role that granted it
/// (native rail / route verdict / unreviewed), and the mesh the source style
/// would draw. Writes JSON for the ledger; no images and no TLTR vertex
/// offsets enter the decision.
/// </summary>
public static class LinkAudit
{
    public static int Run(string assetsDir, string outPath, string? mapId = null)
    {
        try
        {
            SceneAssets assets = AssetLoader.Load(assetsDir, mapId);
            TrackNetwork network = TrackNetwork.CreateSimNetwork(assets);
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            using FileStream stream = File.Create(outPath);
            using var json = new Utf8JsonWriter(stream,
                new JsonWriterOptions { Indented = true });
            json.WriteStartObject();
            json.WriteString("format", "TLKA1");
            json.WriteString("map", assets.MapId);
            json.WriteNumber("linkHandleRecords", assets.LinkHandles.Count);
            json.WriteNumber("simEdges", network.EdgeCount);
            json.WriteNumber("railEdges", assets.Track.EdgeCount);

            var bindingByHandle = new Dictionary<uint, TrackNetwork.LinkBinding>();
            foreach (TrackNetwork.LinkBinding b in network.LinkBindings)
                bindingByHandle[b.Handle] = b;
            var unreviewedEdges = new HashSet<int>(network.UnreviewedConnectors);

            json.WriteStartArray("links");
            foreach (LinkHandle handle in assets.LinkHandles)
            {
                int[] source;
                string resolveError = "";
                try
                {
                    source = TrackNetwork.ResolveHandleSourceEdges(assets,
                        handle.Handle, out _);
                }
                catch (InvalidDataException e)
                {
                    source = Array.Empty<int>();
                    resolveError = e.Message;
                }
                bool hasBinding = bindingByHandle.TryGetValue(handle.Handle,
                    out TrackNetwork.LinkBinding? binding);
                bool drivable = false;
                var unionEdges = new List<int>();
                string role;
                if (handle.Class == "rail")
                {
                    role = "native-rail";
                    drivable = true;
                    unionEdges.AddRange(source);
                }
                else if (hasBinding && binding!.Verdict == "rail")
                {
                    role = "verdict-rail";
                    drivable = true;
                    unionEdges.AddRange(binding.UnionEdges);
                }
                else if (hasBinding && binding!.Verdict == "drive")
                {
                    role = "verdict-drive";
                    drivable = true;
                    unionEdges.AddRange(binding.UnionEdges);
                }
                else if (hasBinding)
                {
                    role = "verdict-keep";
                }
                else if (unreviewedEdges.Count > 0 && source.Length > 0)
                {
                    bool any = false;
                    foreach (int e in source)
                        if (unreviewedEdges.Contains(e))
                            any = true;
                    role = any ? "unreviewed-connector" : "source-" + handle.Class;
                }
                else
                {
                    role = "source-" + handle.Class;
                }

                string rendered;
                if (role is "verdict-rail")
                    rendered = "rail via connector run 9:50003 (source mesh suppressed)";
                else if (role is "verdict-drive")
                    rendered = $"source class {handle.Class} (drive verdict: " +
                               "drivable, authored mesh kept)";
                else if (handle.Kuid == "9:50003")
                    rendered = "rail 9:50003 (native style)";
                else if (assets.SplineAssets.TryGetValue(handle.Kuid,
                        out SplineAssetInfo? asset))
                    rendered = $"source class {asset.Class}: " +
                        string.Join(", ", asset.Meshes.Select(m => m.File));
                else
                    rendered = "no asset config (not rendered)";

                json.WriteStartObject();
                json.WriteNumber("handle", handle.Handle);
                json.WriteString("kind", handle.Kind);
                json.WriteString("class", handle.Class);
                json.WriteString("kuid", handle.Kuid);
                json.WriteNumber("knotA", handle.KnotA);
                json.WriteNumber("knotB", handle.KnotB);
                json.WritePropertyName("endA");
                WriteVec(json, handle.A);
                json.WritePropertyName("endB");
                WriteVec(json, handle.B);
                json.WriteNumber("lengthM", handle.LengthM);
                json.WriteNumber("sourceEdgeCount", source.Length);
                json.WriteNumber("unionEdgeCount", unionEdges.Count);
                json.WriteBoolean("drivable", drivable);
                json.WriteString("role", role);
                json.WriteString("rendered", rendered);
                if (resolveError.Length > 0)
                    json.WriteString("resolveError", resolveError);
                json.WriteEndObject();
            }
            json.WriteEndArray();
            // A short-edge connector check cannot find long authored non-rail
            // stretches between rail links. Expose every such component for
            // review; this is a candidate list, never a class conversion.
            var byKnot = new Dictionary<int, List<LinkHandle>>();
            foreach (LinkHandle h in assets.LinkHandles.Where(h => h.Class != "rail"))
            {
                foreach (int knot in new[] { h.KnotA, h.KnotB })
                {
                    if (knot < 0)
                        continue;
                    if (!byKnot.TryGetValue(knot, out List<LinkHandle>? atKnot))
                        byKnot[knot] = atKnot = new List<LinkHandle>();
                    atKnot.Add(h);
                }
            }
            var railKnots = new HashSet<int>(assets.LinkHandles
                .Where(h => h.Class == "rail")
                .SelectMany(h => new[] { h.KnotA, h.KnotB })
                .Where(knot => knot >= 0));
            var visited = new HashSet<uint>();
            json.WriteStartArray("railGapCandidates");
            foreach (LinkHandle first in assets.LinkHandles.Where(h => h.Class != "rail"))
            {
                if (!visited.Add(first.Handle))
                    continue;
                var component = new List<LinkHandle>();
                var pending = new Stack<LinkHandle>();
                pending.Push(first);
                while (pending.Count > 0)
                {
                    LinkHandle h = pending.Pop();
                    component.Add(h);
                    foreach (int knot in new[] { h.KnotA, h.KnotB })
                    {
                        if (knot < 0)
                            continue;
                        foreach (LinkHandle next in byKnot[knot])
                            if (visited.Add(next.Handle))
                                pending.Push(next);
                    }
                }
                int[] attachments = component
                    .SelectMany(h => new[] { h.KnotA, h.KnotB })
                    .Where(knot => knot >= 0)
                    .Where(railKnots.Contains).Distinct().Order().ToArray();
                if (attachments.Length < 2)
                    continue;
                json.WriteStartObject();
                json.WriteStartArray("handles");
                foreach (uint id in component.Select(h => h.Handle).Order())
                    json.WriteNumberValue(id);
                json.WriteEndArray();
                json.WriteStartArray("railAttachmentKnots");
                foreach (int knot in attachments)
                    json.WriteNumberValue(knot);
                json.WriteEndArray();
                json.WriteNumber("totalLengthM", component.Sum(h => h.LengthM));
                json.WriteBoolean("reviewed", component.All(h =>
                    bindingByHandle.ContainsKey(h.Handle)));
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteEndObject();
            json.Flush();

            int verdictRail = 0, verdictDrive = 0, connectorEdges = 0;
            foreach (TrackNetwork.LinkBinding b in network.LinkBindings)
                if (b.Verdict == "rail")
                {
                    verdictRail++;
                    connectorEdges += b.UnionEdges.Length;
                }
                else if (b.Verdict == "drive")
                {
                    verdictDrive++;
                    connectorEdges += b.UnionEdges.Length;
                }
            Console.WriteLine($"link-audit: {assets.LinkHandles.Count} raw links, " +
                              $"{verdictRail} rail verdicts ({connectorEdges} " +
                              $"drivable edges incl. {verdictDrive} drive), " +
                              $"{network.UnreviewedConnectors.Count} unreviewed " +
                              $"connector edges -> {outPath}");
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("link-audit: FAILED");
            Console.Error.WriteLine(e);
            return 1;
        }
    }

    private static void WriteVec(Utf8JsonWriter w, float[] v)
    {
        w.WriteStartArray();
        foreach (float f in v)
            w.WriteNumberValue(f);
        w.WriteEndArray();
    }
}
