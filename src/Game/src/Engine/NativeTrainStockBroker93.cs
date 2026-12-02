namespace TrainzLab.Engine.Surveyor.TrainAuthoring;

public sealed record NativeTrainStockSource93(string InstalledMember,bool Session,byte[] NativeBytes)
{
    internal string? InstalledPath98 { get; init; }
    internal (uint Train, int Ordinal, TrainzLab.Engine.Surveyor.Native.SurveyorNativeKuid Resource)? LocalSelection98 { get; init; }
    internal bool FreshPlacement98 { get; init; }
}
public sealed record NativeTrainStockPin93(string InstalledMember,bool Session,string Sha256);
public readonly record struct NativeTrainStockKey93(string SourceSha256,bool Session,uint TrainId,int VehicleOrdinal=0);
public sealed record NativeTrainStock93(NativeTrainStockKey93 Key,NativeEditorVehicle93 Vehicle,string InstalledMember,string FrameSha256);
public sealed record NativeTrainComposition93(NativeTrainStockKey93[] Members,uint SelectedOrdinal);

/// <summary>Admits complete native vehicle bodies and their original second-pass state.
/// Single cars use the owning record extent. Multi-car sources use the framed
/// component-free prefix to admit the ATSF Baggage Car.</summary>
public sealed class NativeTrainStockBroker93
{
    public static IReadOnlyList<NativeTrainStockSource93> LoadInstalledContexts93(string actualAssetRoot,string? map97f1=null)
        => LoadInstalledSnapshot98(actualAssetRoot, null);

    internal static IReadOnlyList<NativeTrainStockSource93> LoadInstalledSnapshot98(string actualAssetRoot,
        IReadOnlySet<string>? requested)
    {
        if (requested is { Count: 0 }) return Array.Empty<NativeTrainStockSource93>();
        return CaptureInstalledBanks98(Path.GetFullPath(actualAssetRoot), requested).Select(bank => bank.Source).ToArray();
    }

    internal const string OriginalDonorMember98 = "catalog/surveyor-stock98/447264-100030.dat";
    internal const string OriginalDonorSha98 = "1e51b24ff668943d968d19091d7e3f1125bd0136b350eae0a6b2170cbbe22758";

    internal const string LegacyStockMember98 = "maps/usa-city-and-country/surveyor/bundles/447264-100007/session/profile.dat";
    internal const string LegacyStockSha98 = "49d48726e43ed059a31aa422b63e2961dbd51cadd24abca6d1b9bbb717cbcab6";

    internal const string CreatedStockMember98 = "catalog/surveyor-stock98/ang1-created-stock.dat";
    internal const string CreatedStockSha98 = "b1b9bd6ae971549766e38edfc3572de88369e228040cee888e153d50e17a4298";

    internal static string? PackagedDonorHash98(string member) => member switch
    {
        OriginalDonorMember98 => OriginalDonorSha98,
        LegacyStockMember98 => LegacyStockSha98,
        CreatedStockMember98 => CreatedStockSha98,
        _ => null,
    };

    private static List<(NativeTrainStockSource93 Source, string Sha256)> CaptureInstalledBanks98(string root,
        IReadOnlySet<string>? requested)
    {
        var banks = new List<(NativeTrainStockSource93 Source, string Sha256)>();
        foreach (string scan in new[] { Path.Combine(root, "surveyor-contexts"), Path.Combine(root, "maps") })
        {
            if (!Directory.Exists(scan)) continue;
            foreach (string name in new[] { "mapfile.trc", "profile.dat" })
            foreach (string file in Directory.EnumerateFiles(scan, name, SearchOption.AllDirectories)
                         .OrderBy(path => path, StringComparer.Ordinal))
            {
                string member = Path.GetRelativePath(root, file).Replace('\\', '/');
                if (member.Contains(".tzarc", StringComparison.OrdinalIgnoreCase) ||
                    member.StartsWith("maps/new-route/", StringComparison.Ordinal) ||
                    !member.Contains("/surveyor/bundles/", StringComparison.Ordinal) ||
                    !(member.EndsWith("/route/mapfile.trc", StringComparison.Ordinal) ||
                      member.EndsWith("/session/profile.dat", StringComparison.Ordinal))) continue;
                // Capture identity and bytes in one open. A saved construction
                // independently verifies its packaged descriptor or local pin.
                byte[] bytes = File.ReadAllBytes(file);
                // Profile4 owners bind to their own route, queues and placement
                // tables in HighlandTrainAuthoring98. This shared donor broker
                // takes the distinct profile3 train blocks and route TRCs.
                if (name == "profile.dat" && bytes.Length >= sizeof(uint) &&
                    System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes) == 4)
                    continue;
                string sha = NativeTrainAuthoringBank93.Hash(bytes);
                if (requested is null || requested.Contains(sha))
                    banks.Add((new(member, name == "profile.dat", bytes) { InstalledPath98 = file }, sha));
            }
        }

        string originalDonor = Path.Combine(root, OriginalDonorMember98);
        if ((requested is null || requested.Contains(OriginalDonorSha98) || requested.Contains(LegacyStockSha98)) &&
            File.Exists(originalDonor))
            foreach (var donor in LoadInstalled93(root, new[] { new NativeTrainStockPin93(OriginalDonorMember98, true, OriginalDonorSha98) }))
                banks.Add((donor, OriginalDonorSha98));

        if ((requested is null || requested.Contains(CreatedStockSha98)) && File.Exists(Path.Combine(root, CreatedStockMember98)))
            foreach (var donor in LoadInstalled93(root, new[] { new NativeTrainStockPin93(CreatedStockMember98, true, CreatedStockSha98) }))
                banks.Add((donor, CreatedStockSha98));

        // A separate Surveyor scene still offers rolling stock from the main
        // package. The selected context occupies the same precedence as before.
        string? parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(root));
        if (parent is not null && string.Equals(Path.GetFileName(parent), "surveyor-contexts", StringComparison.OrdinalIgnoreCase) &&
            Path.GetDirectoryName(parent) is { } main && Directory.Exists(Path.Combine(main, "maps")))
        {
            var seen = banks.Select(bank => bank.Sha256).ToHashSet(StringComparer.Ordinal);
            banks.AddRange(CaptureInstalledBanks98(main, requested).Where(bank => seen.Add(bank.Sha256)));
        }
        return banks;
    }
    public static IReadOnlyList<NativeTrainStockSource93> LoadInstalled93(string actualAssetRoot,IEnumerable<NativeTrainStockPin93> admittedMembers)
    {
        string root=Path.GetFullPath(actualAssetRoot).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;var sources=new List<NativeTrainStockSource93>();
        foreach(var pin in admittedMembers)
        {
            if(Path.IsPathRooted(pin.InstalledMember)||pin.InstalledMember.Contains(".tzarc",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Native stock authority must be a compatible installed logical member.");
            string path=Path.GetFullPath(Path.Combine(root,pin.InstalledMember));if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Native stock member escaped its installed root.");
            byte[] bytes=File.ReadAllBytes(path);if(NativeTrainAuthoringBank93.Hash(bytes)!=pin.Sha256)throw new InvalidDataException("Installed native stock member differs from its admitted content hash.");sources.Add(new(pin.InstalledMember,pin.Session,bytes) { InstalledPath98 = path });
        }
        return sources.AsReadOnly();
    }
    internal sealed record Frame(NativeTrainStock93 Stock,byte[] PrefixAndBody,byte[] State);
    private readonly Dictionary<NativeTrainStockKey93,Frame> frames=new();
    private readonly HashSet<NativeTrainStockKey93> compositionOnly98 = new();
    public IReadOnlyList<NativeTrainStock93> Stock=>frames.Values.Where(f=>!compositionOnly98.Contains(f.Stock.Key)).Select(f=>f.Stock).ToArray();
    internal IEnumerable<NativeTrainStock93> PaletteFrames98() =>
        Stock.Concat(frames.Values.Where(frame => compositionOnly98.Contains(frame.Stock.Key)).Select(frame => frame.Stock));

    internal bool HasFrame98(NativeTrainStockKey93 key) => frames.ContainsKey(key);
    public void Admit(NativeTrainStockSource93 source, bool admitTemplateMembers98 = false)
    {
        if(string.IsNullOrWhiteSpace(source.InstalledMember))throw new InvalidDataException("Native stock requires its installed source member identity.");
        var bank=new NativeTrainAuthoringBank93(source.NativeBytes,source.Session);string hash=NativeTrainAuthoringBank93.Hash(source.NativeBytes);
        var staged=new List<(Frame Frame,bool CompositionOnly)>();
        bool localSilverRoof = LocalClass47Stock98.IsSilverRoofSource(source, hash);
        bool legacyStock = source.Session && source.InstalledMember == LegacyStockMember98 && hash == LegacyStockSha98;
        bool IsPinnedLocalMember(NativeEditorTrain93 train, NativeEditorVehicle93 car)
            => localSilverRoof && LocalClass47Stock98.IsSilverRoofMember(train, car) ||
                source.LocalSelection98 is { } pick && pick.Train == train.Key.Id &&
                pick.Ordinal == car.Ordinal && pick.Resource == car.Resource;
        foreach(var train in bank.Read())
        {
            var cars = train.Vehicles;
            if (cars.Count == 0 || train.Sha256 == Backend20.SurveyorTrainLayers20.RetainedVehicle13Sha98) continue;
            if (source.LocalSelection98 is not null && !cars.Any(car => IsPinnedLocalMember(train, car))) continue;
            if (legacyStock)
            {
                if (train.Key.Id == 43)
                {
                    byte[] originalRecord = bank.Record(train.Key.Id);
                    var memberState = LegacyVehicleState98(train, originalRecord);
                    AdmitFrame(train, cars[1], originalRecord, memberState);
                }
                continue;
            }
            if (cars.Count > 1 && !admitTemplateMembers98 &&
                !cars.Any(car => IsPinnedLocalMember(train, car) || IsBaggageCar(car))) continue;
            byte[] record = bank.Record(train.Key.Id);
            if (NativeTrainAuthoringBank93.U(record,24) != 9 || cars[0].PrefixOffset != 48) continue;
            var tail = new NativeTrainTrailer93(record.AsSpan(train.TailOffset).ToArray(), cars.Count);
            byte[] state = tail.VehicleStatePass();
            if (cars.Count == 1)
            {
                if (state.Length < 4 || NativeTrainAuthoringBank93.U(state,0) != 0x66)
                    throw new InvalidDataException("Single-car native Vehicle writer is not the exported version102.");
                AdmitFrame(train, cars[0], record, state);
                continue;
            }

            int offset = 0;
            int firstFrame = staged.Count;
            foreach (var car in cars)
            {
                int size = VehicleStateSize98(state.AsSpan(offset));
                if (size == 0) break;
                if (IsPinnedLocalMember(train, car) ||
                    source.LocalSelection98 is null && (admitTemplateMembers98 || IsBaggageCar(car)))
                    AdmitFrame(train, car, record, state.AsSpan(offset,size));
                offset += size;
            }
            if (offset != state.Length)
            {
                // Keep existing baggage palette admissions from the verified prefix.
                for (int i = staged.Count - 1; i >= firstFrame; i--)
                    if (localSilverRoof || source.LocalSelection98 is not null || staged[i].CompositionOnly) staged.RemoveAt(i);
            }
        }

        void AdmitFrame(NativeEditorTrain93 train, NativeEditorVehicle93 car, byte[] record, ReadOnlySpan<byte> state)
        {
            var key = new NativeTrainStockKey93(hash, source.Session, train.Key.Id, car.Ordinal);
            byte[] body = record.AsSpan(car.PrefixOffset, car.BodyOffset + car.BodyLength - car.PrefixOffset).ToArray();
            using var bytes = new MemoryStream();
            bytes.Write(body);
            bytes.Write(state);
            var frame = new Frame(new(key,car,source.InstalledMember,NativeTrainAuthoringBank93.Hash(bytes.ToArray())),body,state.ToArray());
            staged.Add((frame, train.Vehicles.Count > 1 &&
                !legacyStock && !IsBaggageCar(car) && !IsPinnedLocalMember(train, car)));
        }
        if (source.LocalSelection98 is not null && staged.Count != 1)
            throw new InvalidDataException("The complete original vehicle frame is required for local stock.");
        foreach(var (frame,compositionOnly) in staged)
        {
            if(frames.TryGetValue(frame.Stock.Key,out var prior)&&prior.Stock.FrameSha256!=frame.Stock.FrameSha256)throw new InvalidDataException("Installed native stock identity changed under the same source hash.");
            frames.TryAdd(frame.Stock.Key,frame);
            if (compositionOnly) compositionOnly98.Add(frame.Stock.Key);
        }
    }
    private static ReadOnlySpan<byte> LegacyVehicleState98(NativeEditorTrain93 train, byte[] record)
    {
        var tail = record.AsSpan(train.TailOffset);
        if (ReadWord(record.AsSpan(24)) != 7 || train.Vehicles.Count != 2 ||
            train.Vehicles[1].Resource != new TrainzLab.Engine.Surveyor.Native.SurveyorNativeKuid(100144, uint.MaxValue) ||
            tail.Length != 183 || ReadWord(tail[110..]) != 0xfeedceeb || ReadWord(tail[114..]) != 0xdecafbad ||
            VehicleStateSize98(tail[118..]) != 30 || VehicleStateSize98(tail[148..]) != 30 ||
            ReadWord(tail[178..]) != 2 || tail[182] != 0x80)
            throw new InvalidDataException("The pinned version 7 stock member differs from its captured spans.");
        return tail.Slice(148, 30);
    }

    private static bool IsBaggageCar(NativeEditorVehicle93 car) => car.Resource.User == -1 && car.Resource.Content == 100159;

    internal static int VehicleStateSize98(ReadOnlySpan<byte> state)
    {
        // ANG1 Vehicle writer 0x4dcb44 -> virtual 0x7554f8 -> string writer
        // 0x86918c. The optional ACS$ state precedes the component count.
        if (state.Length < 13 || ReadWord(state) != 102) return 0;
        uint nameSize = ReadWord(state[4..]);
        if (nameSize >= 65536 || nameSize > state.Length - 13) return 0;
        int next = 8 + (int)nameSize;
        if (nameSize != 0 && state[next-1] != 0) return 0;
        byte hasScriptState = state[next++];
        if (hasScriptState == 1)
        {
            if (state.Length - next < 20 || !state.Slice(next,4).SequenceEqual("ACS$"u8) ||
                ReadWord(state[(next+4)..]) != 1 || ReadWord(state[(next+8)..]) != 0 ||
                ReadWord(state[(next+12)..]) != 0) return 0;
            next += 16;
        }
        else if (hasScriptState != 0) return 0;
        uint queues = ReadWord(state[next..]);
        next += 4;
        for (uint queue = 0; queue < queues; queue++)
        {
            int size = ProductQueueStateSize98(state[next..]);
            if (size == 0) return 0;
            next += size;
        }
        return next;
    }

    // An admitted Vehicle102 frame contains name, optional ACS state, and
    // a ProductQueue count. This proof is only evaluated on the broker's
    // exact framed second-pass bytes.
    internal static bool HasEmptyProductPass98(byte[] state)
    {
        int next = checked(8 + (int)NativeTrainAuthoringBank93.U(state, 4));
        if (state[next++] == 1)
            next += 16;
        return NativeTrainAuthoringBank93.U(state, next) == 0;
    }

    private static int ProductQueueStateSize98(ReadOnlySpan<byte> state)
    {
        // ANG1 GSOProductQueue writer 0x30b780 writes version100, then
        // ProductQueue 0x4bea24 and GSOProductFilter 0x2fe4bc.
        if (state.Length < 48 || ReadWord(state) != 100 || ReadWord(state[4..]) != 0) return 0;
        int next = 20;
        if (!AdvanceState98(state, ref next, ReadWord(state[16..]), 16) || state.Length - next < 4) return 0;
        uint bufferBytes = ReadWord(state[next..]);
        next += 4;
        if (!AdvanceState98(state, ref next, bufferBytes, 1) || state.Length - next < 20) return 0;
        next += 12; // selection word and active product KUID
        if (ReadWord(state[next..]) != 0) return 0; // GSOProductFilter writer version
        uint accepted = ReadWord(state[(next + 4)..]);
        next += 8;
        if (!AdvanceState98(state, ref next, accepted, 8) || state.Length - next < 4) return 0;
        uint rejected = ReadWord(state[next..]);
        next += 4;
        return AdvanceState98(state, ref next, rejected, 8) ? next : 0;
    }

    private static bool AdvanceState98(ReadOnlySpan<byte> state, ref int cursor, uint count, int stride)
    {
        if (count > (uint)((state.Length - cursor) / stride)) return false;
        cursor += (int)count * stride;
        return true;
    }

    private static uint ReadWord(ReadOnlySpan<byte> bytes) => System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes);

    internal Frame Require(NativeTrainStockKey93 key)=>frames.TryGetValue(key,out var frame)?frame:throw new InvalidDataException("Construction references a native stock frame not admitted from installed source bytes.");
    internal byte[] Compose(byte[] managerRecord,NativeEditorTrain93 manager,NativeTrainComposition93 composition)
    {
        if(composition.Members.Length==0)throw new InvalidDataException("Remove the final vehicle by deleting its owning native train.");
        if(composition.SelectedOrdinal!=uint.MaxValue&&composition.SelectedOrdinal>=composition.Members.Length)throw new InvalidDataException("Selected native member ordinal exceeds the recomposed train.");
        var tail=new NativeTrainTrailer93(managerRecord.AsSpan(manager.TailOffset).ToArray(),manager.Vehicles.Count);
        var members=composition.Members.Select(Require).ToArray();
        using var output=new MemoryStream();output.Write(managerRecord,0,48);
        foreach(var member in members)output.Write(member.PrefixAndBody);
        output.Write(tail.ManagerState());output.Write(managerRecord,manager.TailOffset+NativeTrainTrailer93.ManagerStateBytes,NativeTrainTrailer93.MarkerBytes);
        foreach(var member in members)output.Write(member.State);
        byte[] final=tail.FinalManagerState();NativeTrainAuthoringBank93.W(final,5,composition.SelectedOrdinal);output.Write(final);
        byte[] result=output.ToArray();NativeTrainAuthoringBank93.W(result,28,checked((uint)members.Length));NativeTrainAuthoringBank93.W(result,16,checked((uint)result.Length-20));return result;
    }
}
