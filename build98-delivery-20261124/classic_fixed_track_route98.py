"""Join original Classic MOFixedTrack owners to their exact saved stretches."""

edit("SurveyorObsLayerAuthority25.cs",
     '''            // JBOm,bOnj,bOgs,bOmc,rCbo,2Ost,DNIm,bOtt and the legacy unbound MOBuildable.
            if(row.Tag is not (0x6d4f424a or 0x6a6e4f62 or 0x73674f62 or 0x636d4f62 or 0x6f624372 or 0x74734f32 or 0x6d494e44 or 0x74744f62 or 0x6d425549))''',
     '''            // JBOm,bOnj,bOgs,bOmc,rCbo,2Ost,DNIm,bOtt,TXFm and the legacy unbound MOBuildable.
            if(row.Tag is not (0x6d4f424a or 0x6a6e4f62 or 0x73674f62 or 0x636d4f62 or 0x6f624372 or 0x74734f32 or 0x6d494e44 or 0x74744f62 or 0x6d465854 or 0x6d425549))''')
edit("NativeEditorHydrationContract93.cs",
     '''    private static bool IntrinsicReadonly(uint tag)=>tag is 0x73674f62 or 0x74734f32 or 0x636d4f62 or 0x6f624372 or 0x6d494e44 or 0x74744f62; // build97: sbom editable''',
     '''    private static bool IntrinsicReadonly(uint tag)=>tag is 0x73674f62 or 0x74734f32 or 0x636d4f62 or 0x6f624372 or 0x6d494e44 or 0x74744f62 or 0x6d465854; // build97: sbom editable''')
edit("NativeMapNameSource.External98.cs",
     '''                "sbom" or "JBOm" or "bOmc" or "DNIm" or "IUBm" or "rCbo" => NativeMapNameFamily.Generic,''',
     '''                "sbom" or "JBOm" or "bOmc" or "DNIm" or "IUBm" or "rCbo" or "TXFm" => NativeMapNameFamily.Generic,''')
edit("NativeRouteResourceAcquisition.cs",
     '''using TrainzLab.Assets;
using System.Text.Json;''',
     '''using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using System.Text.Json;''')
edit("NativeRouteResourceAcquisition.cs",
     '''            .Where(r => (r.GetProperty("tag").GetString() is "rCbo" or "bOtt") &&''',
     '''            .Where(r => (r.GetProperty("tag").GetString() is "rCbo" or "bOtt" or "TXFm") &&''')
edit("NativeRouteResourceAcquisition.cs",
     '''                    table.GetProperty("outlets").EnumerateArray().Select(r => r.GetProperty("handle").GetUInt32()).ToArray());
        }
        if (result.Count != records.Count)''',
     '''                    table.GetProperty("outlets").EnumerateArray().Select(r => r.GetProperty("handle").GetUInt32()).ToArray());
            var fixedTracks = special.RootElement.EnumerateArray()
                .Where(r => r.GetProperty("classification").GetString() == "fixedtrack").ToArray();
            if (fixedTracks.Length > 0)
            {
                const string member = "route/mapfile.obs";
                var authored = assets.AuthoredRoute ??
                    throw new InvalidDataException("Fixed track has no saved TRK authority.");
                var actors = assets.NativeRemainingPlan93 is { } current
                    ? current.Source.Obs.Actors
                    : NativeObsPopulation93.ReadBank93(member,
                        File.ReadAllBytes(Path.Combine(dir, "native-source", "route", "mapfile.obs")))
                        .ToDictionary(actor => actor.Key);
                foreach (var track in fixedTracks)
                {
                    var key = new NativeDomainKey93(member, track.GetProperty("recordId").GetUInt32());
                    if (Bank(track) != "route" || !actors.TryGetValue(key, out var actor))
                        throw new InvalidDataException("Fixed track has no matching original route actor: " + key);
                    var handles = ValidateFixedTrackOwner98(actor, track, authored.Links);
                    Add("route", "TXFm", actor.IdOffset + 4, NativeDomainBytes93.Kuid(actor.Resource), handles);
                }
            }
        }
        if (result.Count != records.Count)''')
edit("NativeRouteResourceAcquisition.cs",
     '''    public static NativeRouteResourceAcquisitionReport Initialize(
        NativeRouteResourceOwner owner, SceneAssets assets)''',
     '''    // ANG1 MOFixedTrack type slot 0x4dfcb8 writes TXFm. Its version-zero
    // compound body ends immediately after the ordered knot-use table.
    internal static uint[] ValidateFixedTrackOwner98(NativeObsActor93 actor, JsonElement row,
        IReadOnlyDictionary<uint, AuthoredRouteLink> links)
    {
        if (actor.Tag != 0x6d465854 || row.GetProperty("tag").GetString() != "TXFm" ||
            row.GetProperty("offset").GetInt32() != actor.IdOffset + 4 ||
            row.GetProperty("recordId").GetUInt32() != actor.Key.Id ||
            row.GetProperty("sourceKuid").GetString() != actor.Resource.ToString() ||
            row.GetProperty("kuid").GetString() != NativeDomainBytes93.Kuid(actor.Resource))
            throw new InvalidDataException("Fixed track source identity differs: " + actor.Key);

        byte[] frame = actor.Record.Capture();
        int nameLengthAt = checked(actor.LayerRecordOffset93 + 1);
        int nameLength = NativeBytes.Size(NativeBytes.U32(frame, nameLengthAt), frame.Length);
        int subclass = checked(nameLengthAt + 4 + nameLength);
        if (NativeBytes.U32(frame, subclass) != 0)
            throw new InvalidDataException("Unknown fixed track source version: " + actor.Key);
        int cursor = subclass + 4;
        var nodes = ArrayWords(4);
        var handles = ArrayWords(4);
        var knots = ArrayWords(8);
        var outlets = row.GetProperty("outlets");
        var knotStates = row.GetProperty("knotStates");
        if (cursor != frame.Length || handles.Length == 0 || handles.Distinct().Count() != handles.Length ||
            nodes.Length != 2 * handles.Length || outlets.GetArrayLength() != handles.Length ||
            knotStates.GetArrayLength() != knots.Length / 2)
            throw new InvalidDataException("Fixed track compound extent or metadata differs: " + actor.Key);

        var uses = new int[knots.Length / 2];
        var distinct = new HashSet<uint>();
        for (int i = 0; i < uses.Length; i++)
        {
            var state = knotStates[i];
            if (state.GetArrayLength() != 2 || !distinct.Add(knots[2 * i]) ||
                knots[2 * i] != state[0].GetUInt32() || knots[2 * i + 1] != state[1].GetUInt32())
                throw new InvalidDataException("Fixed track knot-use metadata differs: " + actor.Key);
        }
        for (int i = 0; i < handles.Length; i++)
        {
            var outlet = outlets[i];
            var ends = outlet.GetProperty("knots");
            uint a = nodes[2 * i], b = nodes[2 * i + 1];
            uint id = handles[i];
            if (a >= uses.Length || b >= uses.Length || !links.TryGetValue(id, out var link) ||
                link.Kind != "tSkt" || link.Start != knots[2 * a] || link.End != knots[2 * b] ||
                outlet.GetProperty("handle").GetUInt32() != id || ends.GetArrayLength() != 2 ||
                ends[0].GetUInt32() != link.Start || ends[1].GetUInt32() != link.End)
                throw new InvalidDataException("Fixed track outlet differs from the saved TRK: " + actor.Key);
            uses[a]++;
            uses[b]++;
        }
        for (int i = 0; i < uses.Length; i++)
            if (uses[i] == 0 || uses[i] != knots[2 * i + 1])
                throw new InvalidDataException("Fixed track knot-use count differs: " + actor.Key);
        return handles;

        uint[] ArrayWords(int stride)
        {
            int count = NativeBytes.Size(NativeBytes.U32(frame, cursor), (frame.Length - cursor - 4) / stride);
            cursor += 4;
            int words = checked(count * (stride / 4));
            var values = new uint[words];
            for (int i = 0; i < words; i++, cursor += 4)
                values[i] = NativeBytes.U32(frame, cursor);
            return values;
        }
    }

    public static NativeRouteResourceAcquisitionReport Initialize(
        NativeRouteResourceOwner owner, SceneAssets assets)''')
