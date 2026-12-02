using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed record NorthbayFirstSaveRuleCheckpoint98(NorthbayFirstSaveSetup98 CompletedSetup,
    JsonElement SetupProperties, IReadOnlyList<NorthbayFirstSaveCommand98> Commands, double CleanupDelay,
    int MiscToolsOwner, uint DriverModuleIdentity, IReadOnlyList<string> PendingRules, IReadOnlyList<string> PendingLibraries);

public sealed partial class GslHost
{
    private const string NorthbayFirstSaveRuntimeKey98 = "original-first-save:" + NorthbayFirstSaveState98.Identity;
    private const string NorthbayFirstSaveCleanupKey98 = NorthbayFirstSaveRuntimeKey98 + ":2";
    private NorthbayFirstSaveRuleCheckpoint98? northbayFirstSaveRules98;
    private bool ownsNorthbayFirstSaveDriverModule98;

    /// <summary>Rehydrate the proved rule and library operations on a detached first-load world.</summary>
    internal NorthbayFirstSaveRuleCheckpoint98 RestoreNorthbayFirstSaveRules98(
        NorthbayFirstSaveState98 source, SceneAssets assets)
    {
        if (assets.MapId != NorthbayFreeDrive98.MapId || InProcessRegistry83?.MapId != assets.MapId ||
            assets.AuthoredSession is not { } selected || selected.Kuid != NorthbayFirstSaveState98.Identity ||
            selected.SourceSha256 != NorthbayFirstSaveState98.ProfileSha)
            throw new InvalidDataException("The original first-save rule owner requires the exact Northbay session.");
        var world = NativeServiceWorld ?? throw new InvalidOperationException("Bind the detached native candidate first.");
        if (northbayFirstSaveRules98 is { } previous) return previous;
        if (CurrentSession is not null || directDriverSetups83.Count != 0 || directCleanupDelays83.Count != 0 || directCleanupPending83.Count != 0 ||
            world.NativeWorld is not { } native || native.Managers.Any() || world.Trains.Any() ||
            world.ActiveCloneManagers.Any() || DriversInProcess83.Drivers.Any())
            throw new InvalidDataException("The captured Northbay setup requires its original trainless, unstarted candidate.");

        var capturedSetup = source.Rules[0];
        var savedCommands = source.Rules[1];
        var savedCleanup = source.Rules[2];
        var unresolved = source.Rules[3];
        var libraries = source.Libraries;
        var miscTools = libraries[3];
        if (capturedSetup is not { Id: 0, Kuid: "-25:1580:127" } ||
            source.Setup is not { Rule: 0, Kuid: "-25:1580:127", Stage: 3, AutomaticDrivers: true, ConfigureCamera: true } ||
            !NorthbaySavedWord98(capturedSetup.Properties, "scenariobehavior.stateflags", 6) ||
            !NorthbaySavedWord98(capturedSetup.Properties, "conditionalscenariobehavior.isflagged", 1) ||
            !NorthbaySavedWord98(capturedSetup.Properties, "conditionalscenariobehavior.doeshavechildrulesrunning", 0) ||
            !NorthbaySavedWord98(capturedSetup.Properties, "execution-stage", 3) ||
            capturedSetup.Properties.GetProperty("drivers").EnumerateObject().Any() ||
            savedCommands is not { Id: 1, Kuid: "-25:1585:127" } ||
            savedCleanup is not { Id: 2, Kuid: "60850:89003:1" } ||
            unresolved is not { Id: 3, Kuid: "401543:3203:1" } ||
            !libraries.Select(row => row.Kuid).SequenceEqual(new[] { "401543:3200:0", "401543:1212:4", "-16:10240:127", "447264:1103:0" }) ||
            miscTools.Id != 12 || !miscTools.State.IsEmpty)
            throw new InvalidDataException("The original Northbay saved rule phase or library owners differ.");

        double cleanupDelay = CompiledSessionProperties83.Number(savedCleanup.Properties, "cleanupderailedtrainsrule.delay", double.NaN);
        if (cleanupDelay != 60) throw new InvalidDataException("The original Northbay cleanup delay differs.");
        var keys = PrepareNorthbayFirstSaveCommandKeys98(source.Commands, savedCommands.Properties, world.DriverCommandAssets);
        PrepareNorthbayFirstSavePortal98(source, world);
        var cleanup = new CompiledSessionEffectRequest83(NorthbayFirstSaveRuntimeKey98, savedCleanup.Id,
            "CleanUpDerailedTrains", "$void@CleanUpDerailedTrains::Pause(bool)", savedCleanup.Properties,
            CompiledSessionEffectKind83.Cleanup);
        var savedModule = libraries[2];
        PrepareFirstSaveDriverModule98(checked((uint)savedModule.Id), savedModule.Kuid, savedModule.State, world);
        EnsureInProcessMiscTools83();
        uint module = BindFirstSaveDriverModule98(out ownsNorthbayFirstSaveDriverModule98);
        var checkpoint = new NorthbayFirstSaveRuleCheckpoint98(source.Setup, capturedSetup.Properties,
            source.Commands, cleanupDelay, miscTools.Id, module, Array.AsReadOnly(new[] { unresolved.Kuid }),
            Array.AsReadOnly(libraries.Take(2).Select(row => row.Kuid).ToArray()));
        BindNorthbayFirstSavePortal98();
        world.DriverCommandAssets.Restore(keys);
        ApplyCompiledSessionNativeEffect83(cleanup);
        northbayFirstSaveRules98 = checkpoint;
        return checkpoint;
    }

    private static string[] PrepareNorthbayFirstSaveCommandKeys98(IReadOnlyList<NorthbayFirstSaveCommand98> commands,
        JsonElement properties, DriverCommandAssetAvailability installed)
    {
        var rows = properties.GetProperty("commands");
        if (commands.Count != 12 || rows.EnumerateObject().Count() != commands.Count ||
            !NorthbaySavedWord98(properties, "scenariobehavior.stateflags", 0) || !NorthbaySavedWord98(properties, "drivercommandrule.modified", 0))
            throw new InvalidDataException("The original Northbay saved command list differs.");
        var keys = new string[commands.Count];
        for (int i = 0; i < keys.Length; i++)
        {
            var entry = commands[i];
            var row = rows.GetProperty(i.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var kuid = row.GetProperty("kuid");
            string key = CompiledSessionProperties83.Scalar(kuid);
            int version = kuid.GetProperty("version").GetInt32();
            string identity = FormattableString.Invariant($"{key}:{version}");
            if (entry.Ordinal != i || entry.Kuid != identity || string.IsNullOrEmpty(entry.Name) ||
                entry.Name != row.GetProperty("name").GetString() || version != (key == HaltTrain98.Asset ? 0 : 127))
                throw new InvalidDataException("The original Northbay command identity or saved name differs.");
            keys[i] = key;
        }
        if (keys[^1] != HaltTrain98.Asset || keys.Distinct(StringComparer.Ordinal).Count() != keys.Length ||
            !installed.Initialized || keys.Any(key => !installed.IsInstalled(key)))
            throw new InvalidDataException("The Northbay first save requires every original command, including Halt Train.");
        return keys;
    }

    private static bool NorthbaySavedWord98(JsonElement properties, string key, int value) =>
        properties.TryGetProperty(key, out var array) && array.ValueKind == JsonValueKind.Array && array.GetArrayLength() == 1 &&
        array[0].TryGetInt32(out int word) && word == value;

    private void ResetNorthbayFirstSaveRules98()
    {
        if (northbayFirstSaveRules98 is not { } previous) return;
        ReleaseFirstSaveDriverModule98(previous.DriverModuleIdentity, ref ownsNorthbayFirstSaveDriverModule98);
        northbayFirstSaveRules98 = null;
        directCleanupDelays83.Remove(NorthbayFirstSaveCleanupKey98);
        directCleanupPending83.Clear();
    }
}
