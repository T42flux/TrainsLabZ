using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed record OlderHighlandFirstSaveRuleCheckpoint98(OlderHighlandSetup98 CompletedSetup,
    IReadOnlyList<OlderHighlandCommand98> Commands, double CleanupDelay, uint MiscToolsOwner, uint DriverModuleIdentity,
    IReadOnlyList<string> PendingRules, IReadOnlyList<string> PendingLibraries);

public sealed partial class GslHost
{
    private const string OlderHighlandLegacyMap98 = "highland-valley-industries-legacy";
    private const string OlderHighlandFirstSaveRuntimeKey98 = "original-first-save:" + OlderHighlandFirstSave98.Identity;
    private const string OlderHighlandFirstSaveCleanupKey98 = OlderHighlandFirstSaveRuntimeKey98 + ":2";
    private OlderHighlandFirstSaveRuleCheckpoint98? olderHighlandFirstSaveRules98;
    private bool ownsOlderHighlandDriverModule98;

    /// <summary>Restore the proved effects to the detached exact candidate. The caller must keep Driver gated.</summary>
    internal OlderHighlandFirstSaveRuleCheckpoint98 RestoreOlderHighlandFirstSaveRules98(
        OlderHighlandFirstSave98 source, SceneAssets assets)
    {
        if (assets.MapId != OlderHighlandLegacyMap98 || InProcessRegistry83?.MapId != assets.MapId ||
            assets.AuthoredRoute?.Sha256 != OlderHighlandFirstSave98.TrackSha ||
            assets.AuthoredSession is not { } selected || selected.Kuid != OlderHighlandFirstSave98.Identity ||
            selected.SourceSha256 != OlderHighlandFirstSave98.DatSha ||
            Convert.ToHexString(SHA256.HashData(source.Dat.Span)).ToLowerInvariant() != OlderHighlandFirstSave98.DatSha)
            throw new InvalidDataException("The first-save receivers require the exact older Highland route and profile.");
        var world = NativeServiceWorld ?? throw new InvalidOperationException("Bind the detached older Highland candidate first.");
        if (olderHighlandFirstSaveRules98 is { } previous) return previous;
        if (CurrentSession is not null || directRuleActors83.Count != 0 || directDriverSetups83.Count != 0 ||
            directCleanupDelays83.Count != 0 || directCleanupPending83.Count != 0 || DriversInProcess83.Drivers.Any())
            throw new InvalidDataException("The older Highland first-save receivers need an unstarted candidate.");

        var setup = source.Setup;
        var setupProperties = PartitionedFirstSaveWire98.RuleProperties(source.Rules[0]);
        if (setup.Stage != 3 || source.Roster.Count != 8 || setup.VehicleActor != source.Roster[0].Actor ||
            PartitionedFirstSaveWire98.Integer(setupProperties, "scenariobehavior.stateflags") != 6 ||
            PartitionedFirstSaveWire98.Integer(setupProperties, "conditionalscenariobehavior.isflagged") != 1 ||
            PartitionedFirstSaveWire98.Integer(setupProperties, "conditionalscenariobehavior.doeshavechildrulesrunning") != 0)
            throw new InvalidDataException("The older Highland Driver Setup did not reach its captured completed phase.");

        var commands = PrepareOlderHighlandFirstSaveCommands98(source, world.DriverCommandAssets);
        var cleanupOwner = source.Rules[2];
        var cleanupProperties = PartitionedFirstSaveWire98.RuleProperties(cleanupOwner);
        double delay = PartitionedFirstSaveWire98.Real(cleanupProperties, "cleanupderailedtrainsrule.delay");
        var misc = source.Libraries[3];
        if (cleanupOwner.Id != 2 || cleanupOwner.Asset.ToString() != "60850:89003:1" || delay != 60 ||
            misc.Id != 12 || misc.Asset.ToString() != "447264:1103:0" || !misc.Body.IsEmpty)
            throw new InvalidDataException("The original older Highland Cleanup or MiscTools owner differs.");

        var cleanup = new CompiledSessionEffectRequest83(OlderHighlandFirstSaveRuntimeKey98, 2,
            "CleanUpDerailedTrains", "$void@CleanUpDerailedTrains::Pause(bool)",
            JsonSerializer.SerializeToElement(new Dictionary<string, double> { ["cleanupderailedtrainsrule.delay"] = delay }),
            CompiledSessionEffectKind83.Cleanup);
        var savedModule = source.Libraries[2];
        PrepareFirstSaveDriverModule98(savedModule.Id, savedModule.Asset.ToString(), savedModule.Body, world);
        EnsureInProcessMiscTools83();
        uint module = BindFirstSaveDriverModule98(out ownsOlderHighlandDriverModule98);
        if (!ApplyCompiledSessionDomain83(commands).Applied || !ApplyCompiledSessionNativeEffect83(cleanup).Applied)
            throw new InvalidDataException("An older Highland first-save receiver refused the captured effect.");

        return olderHighlandFirstSaveRules98 = new(setup, source.Commands, delay, misc.Id, module,
            Array.AsReadOnly(new[] { source.Rules[3].Asset.ToString() }),
            Array.AsReadOnly(source.Libraries.Take(2).Select(row => row.Asset.ToString()).ToArray()));
    }

    private static CompiledSessionEffectRequest83 PrepareOlderHighlandFirstSaveCommands98(
        OlderHighlandFirstSave98 source, DriverCommandAssetAvailability installed)
    {
        var rule = source.Rules[1];
        var properties = PartitionedFirstSaveWire98.RuleProperties(rule);
        if (rule.Id != 1 || rule.Asset.ToString() != "-25:1585:127" || source.Commands.Count != HighlandRetainedDriverCommands98.Count ||
            PartitionedFirstSaveWire98.Integer(properties, "drivercommandrule.modified") != 0 || !installed.Initialized)
            throw new InvalidDataException("The older Highland Driver Command receiver lacks its exact saved or installed catalogue.");
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var rows = new Dictionary<string, object>(StringComparer.Ordinal);
        for (int ordinal = 0; ordinal < source.Commands.Count; ordinal++)
        {
            var entry = source.Commands[ordinal];
            string key = FormattableString.Invariant($"{entry.Asset.User}:{entry.Asset.Content}");
            if (entry.Ordinal != ordinal || entry.Name.Length == 0 || !keys.Add(key) || !installed.IsInstalled(key) ||
                !HighlandRetainedDriverCommands98.Contains(key, checked((int)entry.Asset.Version)))
                throw new InvalidDataException("The older Highland Driver Command catalogue lacks exact saved command " + entry.Asset);
            rows.Add(ordinal.ToString(CultureInfo.InvariantCulture), new { kuid = new { kuid = key, version = entry.Asset.Version }, name = entry.Name });
        }
        return new(OlderHighlandFirstSaveRuntimeKey98, 1, "DriverCommandRule", "$void@DriverCommandRule::Pause(bool)",
            JsonSerializer.SerializeToElement(new { commands = rows }), CompiledSessionEffectKind83.Commands);
    }

    private void PrepareFirstSaveDriverModule98(uint owner, string kuid, ReadOnlyMemory<byte> body, TrainSim world)
    {
        RequireFirstSaveDriverModule98(owner, kuid, body);
        if (world.IdentityPool is null)
            throw new InvalidOperationException("Bind the first-save native identity pool before its Driver Module.");
        ValidateInProcessServiceActor83(new(CameraLibraryKey98, "DriverModule", CameraLibrarySha98, 1), CommandSourceInProcess83());
    }

    private uint BindFirstSaveDriverModule98(out bool ownsEndpoint)
    {
        bool alreadyAdmitted = inProcessServiceActors83.ContainsKey(CameraLibraryKey98);
        uint identity = AdmitInProcessServiceActor83(CameraLibraryKey98, "DriverModule", CameraLibrarySha98);
        ownsEndpoint = !alreadyAdmitted;
        return identity;
    }

    private void ReleaseFirstSaveDriverModule98(uint identity, ref bool ownsEndpoint)
    {
        if (ownsEndpoint && inProcessServiceActors83.TryGetValue(CameraLibraryKey98, out var actor) && actor.Identity == identity)
            inProcessServiceActors83.Remove(CameraLibraryKey98);
        ownsEndpoint = false;
    }

    internal static void RequireFirstSaveDriverModule98(uint owner, string kuid, ReadOnlyMemory<byte> body)
    {
        var bytes = body.Span;
        if (owner != 10 || kuid != "-16:10240:127" || bytes.Length < 20 || PartitionedFirstSaveWire98.Word(bytes, 0) != 0)
            throw new InvalidDataException("The saved Driver Module envelope differs.");
        var properties = new TrainzLab.Engine.Surveyor.Native.SurveyorNativeConfig(bytes[4..].ToArray());
        if (properties.Fields.Count != 1 || PartitionedFirstSaveWire98.Nested(properties, "preferred-hud-order").Fields.Count != 0)
            throw new InvalidDataException("Only the captured empty Driver Module HUD order is admitted.");
    }

    private void ResetOlderHighlandFirstSaveRules98()
    {
        if (olderHighlandFirstSaveRules98 is not { } previous) return;
        ReleaseFirstSaveDriverModule98(previous.DriverModuleIdentity, ref ownsOlderHighlandDriverModule98);
        olderHighlandFirstSaveRules98 = null;
        if (directCleanupDelays83.Remove(OlderHighlandFirstSaveCleanupKey98) && directCleanupDelays83.Count == 0)
            directCleanupPending83.Clear();
    }
}
