using System.Buffers.Binary;
using System.Text.RegularExpressions;

using RawVehicle = TrainzLab.Assets.ClassicSourceGroundTextures98.RawOrdinaryVehicle;

namespace TrainzLab.Assets;

public static partial class ClassicSourceImports98
{
    private static Batch PrepareDocument(ReadOnlySpan<byte> header, byte[] body, CancellationToken cancellation)
    {
        ReadOnlySpan<byte> assets = default;
        bool foundAssets = false;
        ReadOnlySpan<byte> remaining = body;
        while (!remaining.IsEmpty)
        {
            cancellation.ThrowIfCancellationRequested();
            var frame = ClassicSourceConsists98.Next(remaining);
            remaining = remaining[frame.Encoded.Length..];
            if (frame.Name != "assets") continue;
            if (foundAssets || frame.Kind != 0 || frame.Body.IsEmpty)
                throw new InvalidDataException("Invalid, empty or repeated Classic CDP assets container.");
            foundAssets = true;
            assets = frame.Body;
        }

        var batch = new Batch();
        if (!foundAssets)
        {
            if (body.Length > MaximumConfigBytes - header.Length)
                throw new InvalidDataException("Classic config.chump exceeds 1 MiB.");
            var config = new byte[header.Length + body.Length];
            header.CopyTo(config);
            body.CopyTo(config, header.Length);
            string kind = ReadKind("config.chump", config);
            if (kind != "consist")
                throw new InvalidDataException($"Select the Classic {kind} folder or CDP with its companion files.");
            batch.AddConsist(ClassicSourceConsists98.ConvertConfig(config, "config.chump"));
            return batch;
        }

        // Claude, 2 Dec 2026: the envelope's obsolete-table may only repeat its assets' own tables.
        var obsolete98 = new HashSet<TrainzLab.Engine.Surveyor.Native.SurveyorNativeKuid>();
        var ownerObsolete98 = new HashSet<TrainzLab.Engine.Surveyor.Native.SurveyorNativeKuid>();
        var (contents, references) = ClassicSourceConsists98.ReadPackageEnvelope(body, cancellation, obsolete98);
        // Count and check owner frames before allocating any asset payload.
        int count = 0;
        remaining = assets;
        while (!remaining.IsEmpty)
        {
            cancellation.ThrowIfCancellationRequested();
            var frame = ClassicSourceConsists98.Next(remaining);
            if (frame.Kind != 0 || ++count > MaximumAssets)
                throw new InvalidDataException("Invalid Classic CDP asset container or count.");
            if (obsolete98.Count != 0) ClassicSourceConsists98.ReadOwnerObsolescence98(frame.Body, ownerObsolete98);
            remaining = remaining[frame.Encoded.Length..];
        }
        // An asset's own obsolete-table is passive metadata to every Classic reader and the host importer. An envelope
        // entry that no included asset declares asks for obsolescence that has no receiver.
        if (!obsolete98.IsSubsetOf(ownerObsolete98))
            throw new InvalidDataException("The Classic CDP requests unsupported asset obsolescence.");
        var budget = new SourceBudget();
        while (!assets.IsEmpty)
        {
            cancellation.ThrowIfCancellationRequested();
            var owner = ClassicSourceConsists98.Next(assets);
            PrepareArchiveOwner(owner.Name, owner.Body, batch, budget, cancellation);
            assets = assets[owner.Encoded.Length..];
        }
        batch.CheckArchiveEnvelope(contents, references);
        return batch;
    }

    private static void PrepareArchiveOwner(string owner, ReadOnlySpan<byte> source, Batch batch,
        SourceBudget budget, CancellationToken cancellation)
    {
        var transport = new HashSet<string>(StringComparer.Ordinal);
        string? downloadStationId = null;
        bool compressed = false;
        ReadOnlySpan<byte> files = default;
        using var config = new MemoryStream();
        while (!source.IsEmpty)
        {
            cancellation.ThrowIfCancellationRequested();
            var field = ClassicSourceConsists98.Next(source);
            source = source[field.Encoded.Length..];
            if (field.Name is not ("files" or "compression" or "dsid"))
            {
                long extent = 16 + config.Length + field.Encoded.Length;
                if (extent > MaximumConfigBytes || extent > budget.RemainingBytes)
                    throw new InvalidDataException("The embedded Classic config exceeds its source limits.");
                config.Write(field.Encoded);
                continue;
            }
            if (!transport.Add(field.Name)) throw new InvalidDataException("Repeated Classic CDP transport metadata.");
            switch (field.Name)
            {
                case "files" when field.Kind == 0:
                    files = field.Body;
                    break;
                case "compression" when field.Kind == 3 &&
                    (field.Body.SequenceEqual("LZSS\0"u8) || field.Body.SequenceEqual("LZSS\0\0"u8)):
                    compressed = true;
                    break;
                case "dsid" when field.Kind == 3 && field.Body.Length <= 24:
                    downloadStationId = ClassicSourceConsists98.ReadNativeText(field.Body);
                    if (Regex.IsMatch(downloadStationId, @"^[0-9]{1,10}:-?[0-9]{1,10}$", RegexOptions.CultureInvariant)) break;
                    throw new InvalidDataException("Invalid Classic CDP download-station identity.");
                default:
                    throw new InvalidDataException("Unsupported Classic CDP transport metadata: " + field.Name);
            }
        }
        budget.Reserve(16 + (int)config.Length);
        byte[] bytes = ClassicSourceGroundTextures98.Envelope(config.GetBuffer().AsSpan(0, (int)config.Length));
        const string name = "config.chump";
        string kind = ReadKind(name, bytes);
        if (kind == "consist")
        {
            if (!files.IsEmpty) throw new InvalidDataException("A Classic CDP consist must have only its binary config.chump.");
            var converted = ClassicSourceConsists98.ConvertConfig(bytes, owner);
            ClassicSourceConsists98.RequireArchiveIdentity(owner, converted.Consist.Key);
            batch.AddConsist(converted);
            return;
        }

        var expected = ClassicSourceConsists98.ArchiveOwnerKey(owner);
        var vehicle = RawVehicle.IsKind(kind) ? RawVehicle.ReadOwner(kind, name, bytes, expected) : null;
        var scenery = kind == "scenery" ? ClassicSourceGroundTextures98.RawScenery.ReadOwner(name, bytes, expected) : null;
        var key = vehicle?.Key ?? scenery?.Key ?? (IsRouteOwner(kind)
            ? ClassicSourceGroundTextures98.ReadRawRouteOwnerKey98(kind, name, bytes, expected)
            : ValidateCompanionOwner(kind, name, bytes, expected));
        ClassicSourceConsists98.RequireArchiveIdentity(owner, key);
        bool configOnly = RawVehicle.IsConfigOnlyKind(kind);
        if (configOnly && !files.IsEmpty)
            throw new InvalidDataException($"A raw Classic {kind} must contain only its original config.chump.");
        if ((!configOnly && kind is not ("engine" or "product") && files.IsEmpty && scenery?.MeshLibrary98 is null) ||
            (!files.IsEmpty && !compressed))
            throw new InvalidDataException($"Classic CDP {kind} requires an LZSS file bank.");
        var input = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase) { [name] = bytes };
        ReadFiles(files, "", input, kind, budget, cancellation);
        CheckFileDirectoryCollisions(input);
        if (vehicle is not null) batch.AddVehicleSource(new(vehicle, input, downloadStationId), cancellation);
        else if (IsRouteOwner(kind)) batch.AddRouteSource(kind, key, input);
        else batch.AddCompanion(kind, scenery, key, input, downloadStationId, cancellation);
    }

    private static void ReadFiles(ReadOnlySpan<byte> remaining, string prefix, Dictionary<string, byte[]> input,
        string kind, SourceBudget budget, CancellationToken cancellation)
    {
        while (!remaining.IsEmpty)
        {
            cancellation.ThrowIfCancellationRequested();
            var file = ClassicSourceConsists98.Next(remaining);
            remaining = remaining[file.Encoded.Length..];
            string name = SourcePath(prefix + file.Name);
            if (file.Kind == 0)
            {
                ReadFiles(file.Body, name + "/", input, kind, budget, cancellation);
                continue;
            }
            if (file.Kind != 4 || file.Body.Length < 5 || input.ContainsKey(name) ||
                name.Equals("config.json", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Invalid or repeated Classic CDP file member: " + name);
            uint extent = BinaryPrimitives.ReadUInt32LittleEndian(file.Body);
            int maximum = IsConfig(name) ? MaximumConfigBytes : RawVehicle.MemberLimit(kind, name);
            if (extent > maximum) throw new InvalidDataException("Classic CDP file exceeds its member limit: " + name);
            budget.Reserve((int)extent);
            input.Add(name, ClassicSourceGroundTextures98.DecodeFile(file.Body[4..], (int)extent, name, cancellation));
        }
    }
}
