using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Assets
{
    public sealed partial class SceneAssets
    {
        internal NativeTrainStockSource93? LocalClass47Donor98 { get; init; }
        internal NativeTrainStockSource93? LocalClass47SilverRoofDonor98 { get; init; }
        internal IReadOnlyList<NativeTrainStockSource93> LocalNativeStockDonors98 { get; init; } = Array.Empty<NativeTrainStockSource93>();
    }
}

namespace TrainzLab.Engine.Surveyor.TrainAuthoring
{
    internal static class LocalClass47Stock98
    {
        // Byte-for-byte profile4 train-bank framing and TrainControls9 record
        // taken from TS2012 ts12c.ja / native profile 61119:65006:1, train 109.
        // install_class47_stock98.py verifies the full original member and CRC.
        private const string Member = "addons/class47-stock/79563-1185-1.trc";
        private const string Sha256 = "b38b488f52088542e8bebf183a76c83de509de86991dcecaf97117665b77d86b";
        private const int Size = 659;

        // The complete original TrainControls9 record contains six cars.
        // Only ordinal zero is the prepared revision-one Silver Roof engine.
        private const string SilverRoofMember = "addons/class47-stock/79563-1226-1.trc";
        private const string SilverRoofSha256 = "6160c3abe84da7012d1ce1aab1605149d5da6a1bb290b29be6ccb0aea49925a8";
        private const int SilverRoofSize = 2839;

        internal static NativeTrainStockSource93? Load(string? state)
            => Load(state, Member, Size, Sha256);

        internal static NativeTrainStockSource93? LoadSilverRoof(string? state)
            => Load(state, SilverRoofMember, SilverRoofSize, SilverRoofSha256);

        internal static bool AuthenticatesInstalledDonor(string? state, NativeTrainStockSource93 candidate)
        {
            if (state is null || candidate.Session) return false;
            if (candidate.LocalSelection98 is not null) return LocalNativeStock98.Authenticates(state, candidate) ||
                PreparedLocalVehicleStore98.Authenticates(state, candidate);
            // Load requires the variant's independently pinned full bank hash
            // and reads only its fixed path beneath the actual game state.
            var installed = candidate.InstalledMember switch
            {
                Member => Load(state),
                SilverRoofMember => LoadSilverRoof(state),
                _ => null,
            };
            return installed is not null &&
                installed.NativeBytes.AsSpan().SequenceEqual(candidate.NativeBytes);
        }

        internal static bool IsSilverRoofSource(NativeTrainStockSource93 source, string hash)
            => !source.Session && source.InstalledMember == SilverRoofMember && hash == SilverRoofSha256;

        internal static bool IsSilverRoofMember(NativeEditorTrain93 train, NativeEditorVehicle93 car)
            => train.Key.Id == 3 && train.Vehicles.Count == 6 && car.Ordinal == 0 &&
                car.Resource.Content == 1226 && car.Resource.PackedUser == ((1u << 25) | 79563u);

        private static NativeTrainStockSource93? Load(string? state, string member, int size, string sha256)
        {
            if (state is null) return null;
            string path = PlayerDataLayout98.StatePath(state, member);
            if (!File.Exists(path)) return null;
            try
            {
                UserSessionRegistry93.NoLinks(path);
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (stream.Length != size)
                    throw new InvalidDataException("Unexpected Class 47 stock-bank extent.");
                var bytes = new byte[size];
                stream.ReadExactly(bytes);
                if (NativeTrainAuthoringBank93.Hash(bytes) != sha256)
                    throw new InvalidDataException("Local Class 47 stock lacks its exact original frame.");
                // The extracted file is a standalone train bank, without the
                // enclosing PC profile envelope. Its original members stay raw.
                return new(member, false, bytes);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                Console.Error.WriteLine($"Local Class 47 donor: {error.Message}");
                return null;
            }
        }

        internal static IReadOnlyList<NativeTrainStockSource93> Installed(SceneAssets assets)
            => Append(Append(NativeTrainStockBroker93.LoadInstalledContexts93(assets.AssetsDir, assets.MapId),
                assets.LocalClass47Donor98), assets.LocalClass47SilverRoofDonor98)
                .Concat(assets.LocalNativeStockDonors98).Concat(assets.PreparedVehicles98.Select(vehicle => vehicle.Donor).OfType<NativeTrainStockSource93>()).ToArray();

        internal static IReadOnlyList<NativeTrainStockSource93> Installed(string assets, string map, string? state,
            IReadOnlySet<string>? requested = null)
        {
            if (requested is { Count: 0 }) return Array.Empty<NativeTrainStockSource93>();
            var packaged = NativeTrainStockBroker93.LoadInstalledSnapshot98(assets, requested);
            var local = Append(Append(Array.Empty<NativeTrainStockSource93>(), Load(state)), LoadSilverRoof(state))
                .Concat(LocalNativeStock98.Load(assets, state)).Concat(PreparedLocalVehicleStore98.Donors(state));
            return packaged.Concat(requested is null ? local : local.Where(source =>
                requested.Contains(NativeTrainAuthoringBank93.Hash(source.NativeBytes)))).ToArray();
        }

        private static IReadOnlyList<NativeTrainStockSource93> Append(
            IReadOnlyList<NativeTrainStockSource93> sources, NativeTrainStockSource93? donor)
            => donor is null ? sources : sources.Append(donor).ToArray();
    }
}
