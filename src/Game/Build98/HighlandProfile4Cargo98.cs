using System.Buffers.Binary;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal static class HighlandProfile4Cargo98
{
    internal const string TemplatesSha = "61f96b408b578fb2774e3fbc28d8699316817e3c96a280fcfc53ea27541d0df9";
    internal const string TemplatesFile = "product-templates.json";

    internal static IReadOnlyDictionary<uint, NativeProductInventory.Snapshot> Read(string directory, byte[] raw,
        byte[] entry, HighlandProfile4Placement98 placement)
    {
        if (PreparedLocalVehicleStore98.Hash(raw) != HighlandProfile4Placement98.ProfileSha ||
            PreparedLocalVehicleStore98.Hash(entry) != HighlandProfile4Placement98.EntrySha)
            throw new InvalidDataException("This cargo reader requires the exact Steaming Chips source.");
        using var templates = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(directory, TemplatesFile),
            16 * 1024, TemplatesSha));
        using var sourceEntry = JsonDocument.Parse(entry);
        var definitions = templates.RootElement.GetProperty("modelQueues");
        var products = templates.RootElement.GetProperty("originalProducts");
        var offsets = sourceEntry.RootElement.GetProperty("vehicles").EnumerateArray().ToDictionary(
            row => row.GetProperty("actorId").GetUInt32(), row => row.GetProperty("stateOffset").GetInt32());
        var result = new Dictionary<uint, NativeProductInventory.Snapshot>();
        foreach (var train in placement.Trains)
        {
            int lower = ChumpEnd(raw, offsets[train.Vehicles[^1].Actor]);
            foreach (var car in train.Vehicles)
            {
                int movement = car.MovementOffset;
                int plugin = raw.AsSpan(lower, movement - lower).LastIndexOf("ACS$"u8);
                if (plugin < 0) throw new InvalidDataException("A Highland vehicle has no authored physics plugin.");
                plugin += lower;
                int end = ChumpEnd(raw, plugin);
                if (end >= movement || new SurveyorNativeConfig(raw.AsSpan(plugin, end - plugin).ToArray()).ReadKuid("plugin-kuid") !=
                    new SurveyorNativeKuid(1085, 401543))
                    throw new InvalidDataException("Foreign Highland vehicle physics plugin.");
                string key = FormattableString.Invariant($"{car.Resource.User}:{car.Resource.Content}:{car.Resource.Version}");
                result.Add(car.Actor, ReadQueues(raw, end, movement, definitions.GetProperty(key), products, key));
                lower = movement + 28;
            }
        }
        if (result.Count != 45 || result.Values.Sum(s => s.Queues.Count) != 75)
            throw new InvalidDataException("Incomplete Steaming Chips cargo ownership.");
        return result;
    }

    private static NativeProductInventory.Snapshot ReadQueues(byte[] raw, int offset, int end,
        JsonElement names, JsonElement products, string traincar)
    {
        uint Word()
        {
            if (offset > end - 4) throw new InvalidDataException("Truncated original cargo payload.");
            uint value = BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(offset, 4));
            offset += 4;
            return value;
        }
        SurveyorNativeKuid Kuid() => new(Word(), Word());
        SurveyorNativeKuid[] ReadFilters()
        {
            uint count = Word();
            if (count > 32) throw new InvalidDataException("Unrecognized source product filters.");
            var values = new SurveyorNativeKuid[checked((int)count)];
            for (int i = 0; i < values.Length; i++) values[i] = Kuid();
            return values;
        }
        var state = new NativeProductInventory.Snapshot();
        if (Word() != names.GetArrayLength()) throw new InvalidDataException("Source queue names and states disagree.");
        foreach (var row in names.EnumerateArray())
        {
            if (Word() != 100 || Word() != 0) throw new InvalidDataException("Invalid original cargo queue version.");
            uint capacity = Word(), amount = Word(), stacks = Word();
            if (capacity != row.GetProperty("capacity").GetUInt32() || capacity == 0 || amount > capacity ||
                stacks != (amount == 0 ? 0u : 1u))
                throw new InvalidDataException("The saved Highland cargo exceeds its source queue.");
            string? product = null;
            float mass = 0;
            if (stacks == 1)
            {
                var resource = Kuid();
                if (Word() != amount || Word() != uint.MaxValue)
                    throw new InvalidDataException("Original stack does not match its saved cargo owner.");
                string exact = FormattableString.Invariant($"{resource.User}:{resource.Content}:{resource.Version}");
                mass = PreparedLocalVehicleStore98.Number(products.GetProperty(exact).GetProperty("mass"));
                product = FormattableString.Invariant($"{resource.User}:{resource.Content}");
            }
            if (Word() != 0 || Word() != 0) throw new InvalidDataException("Unrecognized original queue selection data.");
            _ = Kuid(); // Retained in the original product frame and independent receipt.
            if (Word() != 0) throw new InvalidDataException("Unrecognized original queue filter version.");
            var accepted = ReadFilters();
            var rejected = ReadFilters();
            string name = PreparedLocalVehicleStore98.Text(row, "name");
            string? exactAccepted = (traincar, name) switch
            {
                ("-25:30:127", "load0") => "-3:10002:127",
                ("-25:64:127" or "44179:60006:1", "load0") => "44179:60013:10",
                _ => null,
            };
            if (exactAccepted is not null)
            {
                if (accepted.Length != 1 || rejected.Length != 1 ||
                    FormattableString.Invariant($"{accepted[0].User}:{accepted[0].Content}:{accepted[0].Version}") != exactAccepted ||
                    FormattableString.Invariant($"{rejected[0].User}:{rejected[0].Content}:{rejected[0].Version}") != "-3:10040:127")
                    throw new InvalidDataException("The original Highland freight product filters changed: " + traincar);
                // The port inventory's ProductKuid names the single configured
                // product even when its quantity is zero. The saved wire frame
                // above still authenticates a separate empty stack list.
                if (stacks == 0)
                {
                    product = FormattableString.Invariant($"{accepted[0].User}:{accepted[0].Content}");
                    // Woodchips config Base.ja c90333ef... stores binary32 0x3ecccccd.
                    mass = exactAccepted == "-3:10002:127" ? BitConverter.UInt32BitsToSingle(0x3ecccccd) :
                        PreparedLocalVehicleStore98.Number(products.GetProperty(exactAccepted).GetProperty("mass"));
                }
            }
            state.Queues.Add(new() { Name = name, ProductKuid = product, Capacity = capacity,
                Quantity = amount, MassPerUnit = mass });
        }
        if (Word() != 0 || offset != end || !state.Valid())
            throw new InvalidDataException("Unconsumed original Highland vehicle product fields.");
        return state;
    }

    private static int ChumpEnd(byte[] bytes, int at) =>
        checked(at + 16 + (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at + 12, 4)));
}
