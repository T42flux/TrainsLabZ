#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.ManagedS1;

namespace TrainzLab.Engine;

internal static class FreshDwarfSignals98
{
    // ANG1 MOSignalSpec virtual +0x18 (0x367d04) selects this handler for the
    // three archive configs without a script or class. The donor Trackside
    // rows provided geometry and attachment data, but not this logical class.
    internal static bool Supports(NativeObsActor93 actor) =>
        actor.Tag == SurveyorTrackside97.Signal && Supports(NativeDomainBytes93.Kuid(actor.Resource));

    internal static bool Supports(string kuid) => kuid is "-1:110011" or "-12:300" or "-12:301";

    internal static byte[] Promote(byte[] encoded, IReadOnlySet<NativeDomainKey93> fresh,
        IReadOnlyDictionary<NativeDomainKey93, NativeObsProjected93> projected, HashSet<string> aliases)
    {
        if (fresh.Count == 0) return encoded;
        var document = JsonNode.Parse(encoded)!.AsObject();
        var effective = new JsonArray();
        var admitted = new HashSet<NativeDomainKey93>();
        foreach (var item in document["objects"]!.AsArray())
        {
            var row = item!.AsObject();
            if (row["native_source_member"] is not { } member || row["native_source_id"] is not { } identity ||
                !fresh.Contains(new(member.GetValue<string>(), identity.GetValue<uint>())))
            {
                effective.Add(row.DeepClone());
                continue;
            }

            var key = new NativeDomainKey93(member.GetValue<string>(), identity.GetValue<uint>());
            var actor = projected[key];
            if (row["kind"]?.GetValue<string>() != "trackside" ||
                row["class"]?.GetValue<string>() != "Trackside" ||
                row["script"]?["library"]?.GetValue<string>() != "trackside.gsl" ||
                row["asset"]?["asset_kind"]?.GetValue<string>() != "mosignal" ||
                row["asset"]?["kuid"]?.GetValue<string>() != NativeDomainBytes93.Kuid(actor.Actor.Resource) ||
                actor.ResolvedCoordinate is not { Edge: >= 0 } || actor.DormantTrackside98)
                throw new InvalidDataException("Fresh dwarf has no live source signal attachment: " + key);

            // Portable USA donors have two rows for the same OBS occurrence.
            // The original constructor creates one physical signal per actor.
            if (!admitted.Add(key)) continue;
            var signal = row.DeepClone().AsObject();
            string bank = key.Member == "session/profile.obs" ? "session" : "route";
            string alias = $"signal:native:{bank}:{key.Id}";
            signal["id"] = alias;
            signal["kind"] = "signal";
            signal["class"] = "Signal";
            signal["fresh_mosignal98"] = true;
            signal["script"] = new JsonObject
            {
                ["library"] = "signal.gsl",
                ["libId"] = "50538d7025ecad98",
                ["compiledSha256"] = "240361e544666d222e7696e5157d0ce457c8349e5ae2115b14e827896090d166"
            };
            signal.Remove("native_slots");
            signal.Remove("sourceRecordId");
            signal.Remove("sourceRecordOffset");
            signal.Remove("placementIndex");
            if (!aliases.Add(alias)) throw new InvalidDataException("Duplicate fresh dwarf alias: " + alias);
            effective.Add(signal);
        }
        if (!admitted.SetEquals(fresh))
            throw new InvalidDataException("A fresh dwarf has no effective native script row.");
        document["objects"] = effective;
        return JsonSerializer.SerializeToUtf8Bytes(document);
    }
}
#endif
