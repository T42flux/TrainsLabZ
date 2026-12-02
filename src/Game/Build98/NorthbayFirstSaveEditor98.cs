using System.Globalization;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine
{
    internal static class NorthbayFirstSaveEditor98
    {
        internal const string Descriptor = "surveyor/first-save.json";
        internal const string Ledger = "surveyor/evidence/first-save-state-r5.json";
        internal const string Runtime = "partitioned-profile:" + NorthbayFirstSaveState98.CaptureSha;
        private const string OriginalObs = "4d5aa9dd2606abc394391ba6cb852644ec02beceab4ea76349037fa00b38f7eb";
        internal const string LaunchRefusal = "This original Northbay session needs its remaining saved Driver rule and library bindings.";
        internal static readonly SurveyorNativeKuid NativeProfile = new(100007, 962128);

        internal static bool Matches(ShellSession? session) => session is not null &&
            session.RouteId == SurveyorNorthbayRouteOnly98.Map && session.Id == Runtime &&
            session.Kind == PartitionedNativeProfileImports98.SessionKind &&
            session.SourceIdentity == NorthbayFirstSaveState98.Identity;

        internal static bool Matches(SurveyorAuthoringDocument93? document) => document is not null &&
            document.RouteId == SurveyorNorthbayRouteOnly98.NativeMap.ToString() &&
            document.SessionId == NativeProfile.ToString() && document.SourceSha256 == NorthbayFirstSaveState98.ProfileSha;

        internal static bool ExactDat(ReadOnlySpan<byte> dat) =>
            dat.Length == 27054 && PreparedLocalVehicleStore98.Hash(dat) == NorthbayFirstSaveState98.ProfileSha;

        internal static void RequireDat(ReadOnlySpan<byte> dat)
        {
            if (!ExactDat(dat))
                throw new InvalidDataException("The original Northbay first-save DAT4 must be retained byte for byte.");
        }

        internal static SceneAssets Bind(SceneAssets assets, string stateRoot)
        {
            if (assets.MapId != SurveyorNorthbayRouteOnly98.Map ||
                assets.AuthoredRoute is not { } track || assets.AuthoredSession is not null)
                throw new InvalidDataException("Northbay first-save requires its original route scene.");
            string map = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
            string ledgerPath = Path.Combine(map, Ledger);
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(map, "native-source", "route", "mapfile.obs"),
                8 * 1024 * 1024, OriginalObs);
            var source = ReadSource(stateRoot, ledgerPath);
            foreach (var point in source.Points.Values)
                if (!track.Knots.ContainsKey(point.LegacyKnotId))
                    throw new InvalidDataException("The saved Northbay point has no exact loaded route vertex.");
            uint ceiling = track.Knots.Keys.Concat(track.SerializedLinks98.Keys).Concat(source.Actors.Keys).Max();
            var names = NativeMapNameSource.Load(map);
            if (names.Records.Count != 0) ceiling = Math.Max(ceiling, names.Records.Keys.Max());
            return assets.WithNorthbayFirstSave98(source, new(Runtime, NorthbayFirstSaveState98.Identity,
                NorthbayFirstSaveState98.ProfileSha, ledgerPath, NorthbayFirstSaveState98.StateSha,
                ledgerPath, NorthbayFirstSaveState98.StateSha, ceiling));
        }

        internal static NorthbayFirstSaveState98 ReadSource(string stateRoot, string ledgerPath)
        {
            var raw = PartitionedNativeProfileImports98.OpenInstalled(stateRoot, NorthbayFirstSaveState98.CaptureSha,
                NorthbayFirstSaveState98.Route, NorthbayFirstSaveState98.Identity);
            return NorthbayFirstSaveState98.Read(raw,
                PreparedLocalVehicleStore98.Read(ledgerPath, 1024 * 1024, NorthbayFirstSaveState98.StateSha));
        }

        internal static string RuleTitle(string kuid) => kuid switch
        {
            "-25:1580:127" => "Driver Setup",
            "-25:1585:127" => "Driver Command",
            "60850:89003:1" => "Clean Up Derailed Trains",
            "401543:3203:1" => "Interlocking Tower Path Selection UI",
            _ => "<kuid:" + kuid + ">",
        };

        internal static SurveyorAuthoringDocument93 Authoring(NorthbayFirstSaveState98 source,
            SurveyorNativeRoute native, SurveyorAuthoringDocument93? saved)
        {
            var rules = source.Rules.Select(rule =>
            {
                string script = rule.Kuid switch
                {
                    "-25:1580:127" => "DriverSetupRule",
                    "-25:1585:127" => "DriverCommandRule",
                    "60850:89003:1" => "CleanUpDerailedTrains",
                    _ => string.Empty,
                };
                return new SurveyorRule93(rule.Id.ToString(CultureInfo.InvariantCulture), script, rule.Kuid,
                    rule.Properties, rule.SourceOffset, rule.Id);
            }).ToArray();
            var original = new SurveyorAuthoringDocument93(SurveyorAuthoring93.Schema,
                native.RouteId.ToString(), native.SessionId.ToString(), NorthbayFirstSaveState98.ProfileSha,
                new(native.RouteConfig.ReadText("username"), ""), new(native.SessionConfig.ReadText("username"), ""),
                null, null, rules, []);
            if (saved is null) return original;
            if (!Matches(saved) || saved.RuleGraph is not null || saved.TrainAuthoring93 is not null)
                throw new InvalidDataException("The saved Northbay editor belongs to a different source or needs a native profile writer.");
            source.Vertices.Validate(saved.ProfileJunctions98 ?? []);
            SurveyorAuthoring93.ValidateSourceRules(saved, original);
            if (!System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(saved.Rules, SurveyorAuthoring93.Json)
                .AsSpan().SequenceEqual(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(original.Rules, SurveyorAuthoring93.Json)))
                throw new InvalidDataException("The saved Northbay rule rows differ from its preserved original DAT4.");
            return saved;
        }
    }
}

namespace TrainzLab.Assets
{
    public sealed partial class SceneAssets
    {
        internal NorthbayFirstSaveState98? NorthbayFirstSave98 { get; private set; }

        internal SceneAssets WithNorthbayFirstSave98(NorthbayFirstSaveState98 source, AuthoredSessionSelection selection)
        {
            var scene = (SceneAssets)MemberwiseClone();
            scene._exportedConsists = ExportedConsists;
            scene.AuthoredSession = selection;
            scene.NorthbayFirstSave98 = source;
            scene.RouteQuickDrive115 = null;
            scene._consists = [];
            scene._nativeVehicleInitialInputs = null;
            scene._counts = _counts with { Consists = 0, ConsistVehicles = 0, ConsistParts = 0 };
            return scene;
        }
    }
}
