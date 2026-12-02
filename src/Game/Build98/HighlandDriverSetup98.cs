using System.Globalization;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed record HighlandDriverSetup98(string Name, string Asset, uint Actor, string VehicleId, string VehicleName,
    int Owner, bool RemoveExisting, bool Automatic, bool WaitForCompletion, bool ConfigureCamera, int Stage)
{
    internal const string ProgramSha = "c7d611a526a6af48a6075fb785092b26dcc6d09433c7d866aa79965674eb67e0";
    internal const string RuleAsset = "-25:1534:127";
    internal const string MissingServices = "Steaming Chips needs the original Driver Setup search results and random state.";

    internal static HighlandDriverSetup98 ReadEntry(byte[] entry, uint rosterLead)
    {
        if (PreparedLocalVehicleStore98.Hash(entry) != HighlandProfile4Placement98.EntrySha)
            throw new InvalidDataException("Highland Driver Setup requires the pinned authored profile entry.");
        using var document = JsonDocument.Parse(entry);
        var rule = document.RootElement.GetProperty("rules").EnumerateArray().First();
        if (rule.GetProperty("id").GetInt32() != 0 || rule.GetProperty("kuid").GetString() != RuleAsset ||
            rule.GetProperty("propertiesSha256").GetString() != "6b4e742eb1b7112dfce4a7d6956dfc6ed54fd1fe05b0d546bb752008e9fee0a3")
            throw new InvalidDataException("The authored Highland Driver Setup record differs.");
        var result = ReadProperties(rule.GetProperty("properties"));
        if (result.Actor != rosterLead)
            throw new InvalidDataException("The authored Highland Driver Setup target is absent from its source roster.");
        return result;
    }

    internal static HighlandDriverSetup98 ReadProperties(JsonElement properties)
    {
        static int Word(JsonElement value, string key) => value.GetProperty(key).EnumerateArray().Single().GetInt32();
        var rowProperty = properties.GetProperty("drivers").EnumerateObject().Single();
        var row = rowProperty.Value;
        var vehicleId = row.GetProperty("vehicle-id").GetString()!;
        var vehicleName = row.GetProperty("vehicle-name").GetString()!;
        var fields = vehicleId.Split(',', 6);
        var asset = row.GetProperty("driver");
        string exactAsset = asset.GetProperty("kuid").GetString() + ":" + asset.GetProperty("version").GetInt32().ToString(CultureInfo.InvariantCulture);
        string name = row.GetProperty("name").GetString()!;
        int owner = Word(row, "owner");
        var commands = row.GetProperty("driver-commands");
        if (rowProperty.Name != "0" || fields.Length != 6 || fields[0] != "0" || fields[1] != "3" ||
            !uint.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out uint actor) ||
            actor != 3764 || fields[3] != "2" || fields[4] != "0" ||
            fields[5] != vehicleName || vehicleName != "D&RGW C-41 #1015 1" || name != "Alastair" ||
            exactAsset != "-16:10127:127" || owner != -1 ||
            commands.EnumerateObject().Count() != 1 || Word(commands, "drivercommands.repeat") != 0 ||
            Word(row, "is-default") != 0 || Word(row, "is-currently-waiting-on-schedule") != 0 ||
            Word(properties, "scenariobehavior.stateflags") != 1 ||
            Word(properties, "conditionalscenariobehavior.isflagged") != 0 ||
            Word(properties, "conditionalscenariobehavior.doeshavechildrulesrunning") != 0 ||
            Word(properties, "remove-existing-driver-characters") != 1 ||
            Word(properties, "automatic-drivers") != 1 || Word(properties, "wait-for-completion") != 0 ||
            Word(properties, "should-configure-camera") != 1 || Word(properties, "execution-stage") != 0)
            throw new InvalidDataException("Unsupported Highland Driver Setup instance or phase.");
        return new(name, exactAsset, actor, vehicleId, vehicleName, owner, true, true, false, true, 0);
    }

    // Exact one-pick branch: filter the explicit asset out of the witnessed ordered result,
    // then use the witnessed integer draw as an index. World eligibility belongs to its receiver.
    internal string SelectAutomaticAsset(IReadOnlyList<string> orderedAssets, Func<int, int, int> draw)
    {
        string[] remaining = orderedAssets.Where(asset => asset != Asset).ToArray();
        if (!Automatic || remaining.Length == 0 || remaining.Any(string.IsNullOrEmpty))
            throw new InvalidDataException("Highland Driver Setup requires a witnessed usable ordered asset pool.");
        int index = draw(0, remaining.Length);
        if ((uint)index >= (uint)remaining.Length)
            throw new InvalidDataException("The original Highland Driver Setup random index is outside its asset pool.");
        return remaining[index];
    }
}

public sealed partial class TrainSim
{
    private HighlandProfile4Session98? highlandDriverSetupSource98;

    internal void BindHighlandDriverSetupSource98(HighlandProfile4Session98 source)
    {
        if (highlandDriverSetupSource98 is not null)
            throw new InvalidOperationException("The Highland Driver Setup source was already bound.");
        highlandDriverSetupSource98 = source;
    }

    internal TrainVehicle? ResolveHighlandSetupVehicle98(HighlandDriverSetup98 request)
    {
        var profile = highlandDriverSetupSource98;
        if (profile is null || profile.DriverSetup98 != request || NativeWorld is null)
            throw new InvalidDataException("Highland Driver Setup requires the current typed profile world.");
        var target = profile.Fleet.SelectMany(group => group).Single(row => row.Vehicle.Source.Actor == request.Actor);
        var live = NativeWorld.MovementWorldOrder.SingleOrDefault(car => car.AuthoredSeed == target.Seed);
        return live is not null && TryCurrentQuickDriveVehicle(live.SourceKey, out var current, out _) &&
            ReferenceEquals(live, current) ? live : null;
    }
}

public sealed partial class GslHost
{
    private CompiledSessionEffectResult83 BeginHighlandDriverSetup98(CompiledSessionEffectRequest83 request)
    {
        if (request.SessionId != HighlandProfile4Session98.Id || request.RuleIndex != 0)
            throw new InvalidDataException("The exact Highland Driver Setup program belongs to the Steaming Chips source rule.");
        var authored = HighlandDriverSetup98.ReadProperties(request.Properties);
        var world = NativeServiceWorld ?? throw new InvalidOperationException("Highland Driver Setup needs its actual typed world.");
        _ = world.ResolveHighlandSetupVehicle98(authored) ??
            throw new InvalidDataException("Highland Driver Setup could not recover its authored vehicle actor.");
        return new(false, Error: HighlandDriverSetup98.MissingServices);
    }
}
