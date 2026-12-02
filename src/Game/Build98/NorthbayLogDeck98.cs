using System.Text.Json;

namespace TrainzLab.Engine;

internal static class NorthbayLogDeck98
{
    internal const string ClassName = "multi_log";
    internal const string Process = "log_loading";
    internal const string Trigger = "logload_t";
    internal const string Track = "out_track0";
    internal const string ConfigSha = "cbce9dd22597d49a03096b958da95933e378026d841fce2b337860c292b725e9";
    internal static readonly int[] ActorIds = [13799, 13801, 13804, 13809, 13810, 13811, 13812, 13813];
    internal static readonly string[] Queues =
        ["logload32_q", "logload40_q", "logload16_q", "logstack32_q", "logstack40_q", "logstack16_q"];
    private static readonly int[] Capacities = [18, 18, 18, 4, 4, 6];
    private static readonly string[] Products =
        ["86661:9440302", "86661:9440303", "86661:9440304", "86661:9440305", "86661:9440306", "86661:9440307"];

    internal static bool Bind(int id, string wireKuid, string compatibleKuid, string cls, string script,
        JsonElement asset, JsonElement row, JsonElement config)
    {
        if (compatibleKuid != "86661:144003:1" && !ActorIds.Contains(id)) return false;
        if (!ActorIds.Contains(id) || wireKuid != "86661:144003:0" || compatibleKuid != "86661:144003:1" ||
            cls != ClassName || script != "multi_log_deck" || asset.GetProperty("sourceSha256").GetString() != ConfigSha ||
            row.GetProperty("industryExtensionHex").GetString() != "010000000000803f0200000000000000010100")
            throw new InvalidDataException("Northbay Log Deck source actor or exact compatible revision changed.");
        var queues = config.GetProperty("queues").EnumerateObject().ToArray();
        var processes = config.GetProperty("processes").EnumerateObject().ToArray();
        var triggers = config.GetProperty("attached-trigger").EnumerateObject().ToArray();
        var tracks = config.GetProperty("attached-track").EnumerateObject().ToArray();
        if (!queues.Select(entry => entry.Name).SequenceEqual(Queues) || processes.Length != 1 || processes[0].Name != Process ||
            Number(processes[0].Value, "start-enabled") != 1 || Number(processes[0].Value, "duration") != 10 ||
            !Lines(processes[0].Value, "inputs", [Queues[0]]) || !Lines(processes[0].Value, "outputs", Queues) ||
            triggers.Length != 1 || triggers[0].Name != Trigger || Number(triggers[0].Value, "radius") != 8 ||
            triggers[0].Value.GetProperty("att").GetString() != "a.trig0" ||
            tracks.Length != 1 || tracks[0].Name != Track ||
            config.GetProperty("mesh-table").GetProperty("default").TryGetProperty("anim", out _) ||
            config.TryGetProperty("smoke0", out _) || config.TryGetProperty("soundscript", out _))
            throw new InvalidDataException("Northbay Log Deck loaded a different recipe, trigger or presentation source.");
        for (int index = 0; index < queues.Length; index++)
        {
            var q = queues[index].Value;
            var product = q.GetProperty("product-kuid");
            if (Number(q, "size") != Capacities[index] || Number(q, "initial-count") != 0 ||
                product.GetProperty("kuid").GetString() != Products[index] || product.GetProperty("version").GetInt32() != 0)
                throw new InvalidDataException("Northbay Log Deck source queue changed: " + queues[index].Name);
        }
        return true;
    }

    private static int Number(JsonElement owner, string tag) => owner.GetProperty(tag)[0].GetInt32();
    private static bool Lines(JsonElement process, string tag, string[] keys)
    {
        var lines = process.GetProperty(tag).EnumerateObject().Select(row => row.Value).ToArray();
        return lines.Select(line => line.GetProperty("queue").GetString()).SequenceEqual(keys) &&
            lines.All(line => Number(line, "amount") == 0);
    }

    internal static bool SupportsStopped(IndustryVehicleContext922 context) =>
        context.Command == IndustryCommand922.Load && context.Trigger == Trigger;

    internal static IndustryTransfer922[] Reports(IndustryVehicleContext922 context) => SupportsStopped(context)
        ? Queues.Select(queue => new IndustryTransfer922(queue, true, Track, IndustrySide922.Default)).ToArray() : [];

    internal static bool IsReport(string queue, bool loading, IndustrySide922 side) =>
        loading && side == IndustrySide922.Default && Queues.Contains(queue, StringComparer.Ordinal);
}
