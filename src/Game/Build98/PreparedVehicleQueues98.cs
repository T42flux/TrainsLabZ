using System.Buffers.Binary;
using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static class PreparedVehicleQueues98
{
    internal sealed record Queue(string Name, uint Capacity, uint InitialCount,
        SurveyorNativeKuid Product, float UnitMass, SurveyorNativeKuid? ActiveCategory, string[]? AttachmentPoints,
        IReadOnlyList<InstanceMesh>? Cargo, byte[]? SavedVariants)
    {
        internal uint PendingInitialCount => Cargo is { Count: > 1 } && SavedVariants is null ? InitialCount : 0;
        internal uint PrototypeCount => PendingInitialCount == 0 ? InitialCount : 0;
    }
    internal sealed record InstanceMesh(string Source, string Sha256, JsonElement Parts);

    internal static Queue[] Read(string directory, JsonElement row, SurveyorNativeConfig body)
    {
        var expected = body.Fields.SingleOrDefault(field => field.Name == "queues");
        if (!row.TryGetProperty("productQueues", out var prepared))
        {
            if (expected is not null) throw new InvalidDataException("Prepared TrainCar omits its original queues.");
            return [];
        }
        if (expected is null) throw new InvalidDataException("Prepared TrainCar invents a product queue.");
        var authored = Container(expected).Fields;
        if (authored.Count != prepared.GetArrayLength())
            throw new InvalidDataException("Prepared TrainCar queue count differs from its original config.");
        var result = new List<Queue>();
        HashSet<string>? originalBodyPoints = null;
        foreach (var (source, item) in authored.Zip(prepared.EnumerateArray()))
        {
            var config = Container(source);
            uint count = ReadQuantity(config, "initial-count", optional: true);
            uint capacity = ReadQuantity(config, "size");
            uint preparedCount = item.TryGetProperty("initialCount", out var initial) ? initial.GetUInt32() : 0;
            var defaultField = config.Fields.SingleOrDefault(field => field.Name == "product-kuid");
            SurveyorNativeKuid? defaultProduct = defaultField is null ? null : config.ReadKuid("product-kuid");
            var filter = config.Fields.SingleOrDefault(field => field.Name == "allowed-products");
            var points = config.Fields.SingleOrDefault(field => field.Name == "attachment-points");
            var requested = PreparedLocalVehicleStore98.Kuid(item.GetProperty("requested"));
            var physical = PreparedLocalVehicleStore98.Kuid(item.GetProperty("provider"));
            string role = "product-" + result.Count;
            if (source.Name != item.GetProperty("name").GetString() ||
                (defaultProduct.HasValue ? defaultProduct != requested : filter is null || count != 0) ||
                config.Fields.Any(field => field.Name is not ("size" or "initial-count" or "product-kuid" or
                    "allowed-products" or "attachment-points")) ||
                count != preparedCount || count > capacity || capacity == 0 ||
                capacity != item.GetProperty("capacity").GetUInt32())
                throw new InvalidDataException("Prepared passive queue differs from its authored source.");

            var productMembers = row.GetProperty("sources").GetProperty(role).GetProperty("members");
            if (!productMembers.TryGetProperty("config.chump", out _) && productMembers.TryGetProperty("config.txt", out _))
            {
                // A queue with no attachment points has no authored positions for these instance meshes.
                if (defaultProduct is null || count != 0 || filter is not null || points is not null ||
                    item.TryGetProperty("attachmentPoints", out _) || item.TryGetProperty("instanceMesh", out _) ||
                    item.TryGetProperty("instanceMeshes", out _) || item.TryGetProperty("savedQueueSha256", out _) ||
                    item.TryGetProperty("activeCategory", out _))
                    throw new InvalidDataException("Prepared text Product requires an empty unattached queue with one default Product.");
                var text = PreparedElectricVehicle98.ReadMember(directory, row, role, "config.txt", 1024 * 1024);
                var (owner, unitMass) = ClassicSourceGroundTextures98.RawOrdinaryVehicle.ReadTextQueueProduct(text, physical);
                if (requested != physical && !ClassicSourceGroundTextures98.RawOrdinaryVehicle.DeclaresObsolete(owner, requested))
                    throw new InvalidDataException("Prepared queue Product omits its original obsolete binding.");
                result.Add(new(source.Name, capacity, 0, physical, unitMass, null, null, null, null));
                continue;
            }

            var product = PreparedElectricVehicle98.ReadConfig(directory, row, role);
            if (product.ReadText("kind") != "product" || product.ReadKuid("kuid") != physical)
                throw new InvalidDataException("Prepared passive queue differs from its authored source.");
            if (filter is not null)
            {
                var allowed = Container(filter);
                if (allowed.Fields.Count != 1 || allowed.ReadKuid("0") != requested)
                    throw new InvalidDataException("Requires an alternate filter receiver for the original allowed Products.");
            }
            string[]? attachments = null;
            if (points is not null)
            {
                var names = Container(points);
                if (names.Fields.Count == 0 || names.Fields.Count > capacity)
                    throw new InvalidDataException("Original ProductQueue attachment count exceeds its supported range.");
                attachments = Enumerable.Range(0, names.Fields.Count)
                    .Select(index => names.ReadText(index.ToString(System.Globalization.CultureInfo.InvariantCulture))).ToArray();
                if (!NativeProductInventory.QueueState.ValidAttachmentPoints(attachments, capacity) ||
                    !attachments.SequenceEqual(item.GetProperty("attachmentPoints").EnumerateArray().Select(point => point.GetString())))
                    throw new InvalidDataException("Prepared attachment order differs from the original ProductQueue.");
                if (originalBodyPoints is null)
                {
                    var bodyLevel = row.GetProperty("bodyLevels").EnumerateArray().Last();
                    originalBodyPoints = PreparedLocalVehicleStore98.ReadAttachmentFrames(directory,
                        PreparedLocalVehicleStore98.Text(bodyLevel, "source"),
                        PreparedLocalVehicleStore98.Text(bodyLevel, "sourceMeshSha256"))
                        .Select(frame => frame.Name).ToHashSet(StringComparer.Ordinal);
                }
                if (attachments.Any(name => !originalBodyPoints.Contains(name)))
                    throw new InvalidDataException("The original TrainCar model lacks a ProductQueue attachment point.");
            }
            else if (item.TryGetProperty("attachmentPoints", out _))
                throw new InvalidDataException("Prepared TrainCar invents ProductQueue attachment points.");
            IReadOnlyList<InstanceMesh>? cargo = null;
            bool preparedSingle = item.TryGetProperty("instanceMesh", out var instance);
            bool preparedMultiple = item.TryGetProperty("instanceMeshes", out var instances);
            bool preparedCargo = preparedSingle || preparedMultiple;
            bool hasSavedQueue = item.TryGetProperty("savedQueueSha256", out var savedDigest);
            if (filter is not null || points is not null)
            {
                var meshTable = product.Fields.SingleOrDefault(field => field.Name == "mesh-table");
                var kind = product.ReadText("instance-type");
                bool texture = product.Fields.Any(field => field.Name == "product-texture");
                if (kind == "instance" && !texture)
                {
                    if (attachments is null || attachments.Length != capacity || capacity > 256 ||
                        meshTable is null || product.Fields.Any(field => field.Name is "script" or "class"))
                        throw new InvalidDataException("Requires a rigid instance Product and one original point per unit.");
                    var variants = Container(meshTable).Fields;
                    if (variants.Count == 1 && variants[0].Name == "default" && preparedSingle && !preparedMultiple)
                        cargo = [ReadMesh(directory, row, role, variants[0], instance)];
                    else if (variants.Count is >= 2 and <= byte.MaxValue && !preparedSingle && preparedMultiple &&
                        instances.ValueKind == JsonValueKind.Array && variants.Count == instances.GetArrayLength() &&
                        variants.Select(field => field.Name).Distinct(StringComparer.Ordinal).Count() == variants.Count)
                    {
                        cargo = variants.Zip(instances.EnumerateArray(), (slot, mesh) =>
                        {
                            if (slot.Name != PreparedLocalVehicleStore98.Text(mesh, "slot"))
                                throw new InvalidDataException("Prepared instance Product differs from its authored mesh-table order.");
                            return ReadMesh(directory, row, role, slot, mesh);
                        }).ToArray();
                    }
                    else
                        throw new InvalidDataException("Prepared instance Product differs from the authored rigid mesh table.");
                }
                else if (kind != "resource" || texture || (meshTable is not null && Container(meshTable).Fields.Count != 0))
                    throw new InvalidDataException("Requires an item-mesh or product-texture receiver for this Product.");
            }
            if (preparedCargo && cargo is null)
                throw new InvalidDataException("Prepared TrainCar invents instance Product geometry.");
            if (requested != physical)
            {
                var obsolete = product.Fields.SingleOrDefault(field => field.Name == "obsolete-table");
                var aliases = obsolete is null ? null : Container(obsolete);
                bool authoredReplacement = aliases is not null && aliases.Fields
                    .Any(field => field.Kind == 13 && aliases.ReadKuid(field.Name) == requested);
                if (!authoredReplacement)
                    throw new InvalidDataException("Prepared queue Product omits its original obsolete binding.");
            }
            float mass = PreparedElectricVehicle98.Number(product, "mass");
            if (mass < 0 || !float.IsFinite(mass)) throw new InvalidDataException("Invalid original Product unit mass.");
            SurveyorNativeKuid? category = null;
            byte[]? savedFrame = null;
            byte[]? savedVariants = null;
            if (cargo is { Count: > 1 } && hasSavedQueue)
            {
                using var input = File.OpenRead(Path.Combine(directory, "original", "queue-state", $"{result.Count}.bin"));
                if (input.Length < 56 || input.Length > 72 + capacity)
                    throw new InvalidDataException("Saved Queue100 frame has an invalid byte extent.");
                savedFrame = new byte[checked((int)input.Length)];
                input.ReadExactly(savedFrame);
                if (savedDigest.GetString() != PreparedLocalVehicleStore98.Hash(savedFrame))
                    throw new InvalidDataException("Saved Queue100 frame differs from its declared digest.");
                count = BinaryPrimitives.ReadUInt32LittleEndian(savedFrame.AsSpan(12));
                const int OccupiedChoicesOffset = 40;
                if (count > capacity || count > savedFrame.Length - OccupiedChoicesOffset)
                    throw new InvalidDataException("Saved Queue100 quantity exceeds its authored attachment capacity.");
                savedVariants = count == 0 ? [] : savedFrame.AsSpan(OccupiedChoicesOffset, (int)count).ToArray();
                if (savedVariants.Any(variant => !NativeProductInventory.QueueState.ValidInstanceVariant98(variant, cargo.Count)))
                    throw new InvalidDataException("Saved Queue100 has a variant outside its authored item-mesh table.");
            }
            else if (hasSavedQueue)
                throw new InvalidDataException("Saved Queue100 input requires a multi-variant rigid Product.");
            if (count != 0)
            {
                var declaredCategory = product.ReadKuid("product-category");
                var categoryConfig = PreparedElectricVehicle98.ReadConfig(directory, row, "product-category-" + result.Count);
                if (declaredCategory != PreparedLocalVehicleStore98.Kuid(item.GetProperty("activeCategory")) ||
                    categoryConfig.ReadText("kind") != "product-category" || categoryConfig.ReadKuid("kuid") != declaredCategory)
                    throw new InvalidDataException("The initial Product category differs from its authored source.");
                category = declaredCategory;
            }
            else if (item.TryGetProperty("activeCategory", out _))
                throw new InvalidDataException("An empty queue cannot declare an active Product category.");
            var queue = new Queue(source.Name, capacity, count, physical, mass, category, attachments, cargo, savedVariants);
            if (savedFrame is not null)
            {
                using var wire = new MemoryStream();
                using var writer = new BinaryWriter(wire);
                WriteQueue(writer, queue);
                if (!wire.ToArray().AsSpan().SequenceEqual(savedFrame))
                    throw new InvalidDataException("Saved Queue100 differs from the authored Product, category, attachment offsets or filters.");
            }
            result.Add(queue);
        }
        return result.ToArray();
    }

    internal static NativeProductInventory.Snapshot? Inventory(Queue[] queues)
    {
        if (queues.Length == 0) return null;
        var snapshot = new NativeProductInventory.Snapshot();
        foreach (var queue in queues)
            snapshot.Queues.Add(new() { Name = queue.Name, Capacity = queue.Capacity, Quantity = queue.PrototypeCount,
                ProductKuid = $"{queue.Product.User}:{queue.Product.Content}", MassPerUnit = queue.UnitMass,
                AttachmentPoints = queue.AttachmentPoints, InstanceVariants = InitialVariants(queue),
                InstanceVariantCount = queue.Cargo is { Count: > 1 } cargo ? checked((byte)cargo.Count) : null });
        if (!snapshot.Valid()) throw new InvalidDataException("Invalid prepared product inventory.");
        return snapshot;
    }

    private static byte[]? InitialVariants(Queue queue)
        => queue.SavedVariants ?? (queue.Cargo is null ? null :
            Enumerable.Repeat((byte)1, checked((int)queue.PrototypeCount)).ToArray());

    internal static void Write(BinaryWriter writer, Queue[] queues)
    {
        writer.Write(checked((uint)queues.Length));
        foreach (var queue in queues) WriteQueue(writer, queue);
    }

    private static void WriteQueue(BinaryWriter writer, Queue queue)
    {
        writer.Write(100u);
        writer.Write(0u);
        writer.Write(queue.Capacity);
        uint count = queue.PrototypeCount;
        writer.Write(count);
        writer.Write(count == 0 ? 0u : 1u);
        if (count != 0)
        {
            writer.Write(queue.Product.Content);
            writer.Write(queue.Product.PackedUser);
            writer.Write(count);
            writer.Write(queue.Cargo is null ? -1 : 0);
        }
        var variants = InitialVariants(queue);
        writer.Write((uint)(variants?.Length ?? 0));
        if (variants is not null) writer.Write(variants);
        writer.Write(0u); // Selection word.
        // The original ProductQueue writer serializes the loaded Product's category.
        var activeCategory = count == 0 ? null : queue.ActiveCategory;
        writer.Write(activeCategory?.Content ?? uint.MaxValue);
        writer.Write(activeCategory?.PackedUser ?? uint.MaxValue);
        writer.Write(0u); // ProductFilter version.
        writer.Write(1u);
        writer.Write(queue.Product.Content);
        writer.Write(queue.Product.PackedUser);
        writer.Write(0u); // Category filter count.
    }

    private static InstanceMesh ReadMesh(string directory, JsonElement row, string role,
        SurveyorNativeConfigField authored, JsonElement prepared)
    {
        var slot = Container(authored);
        string sourceMesh = slot.ReadText("mesh").Replace('\\', '/').ToLowerInvariant();
        if (!sourceMesh.EndsWith(".im", StringComparison.Ordinal) ||
            slot.Fields.Any(field => field.Name is not ("mesh" or "auto-create")) ||
            ReadQuantity(slot, "auto-create") != 1 ||
            sourceMesh != PreparedLocalVehicleStore98.Text(prepared, "source"))
            throw new InvalidDataException("Prepared instance Product differs from the authored rigid mesh.");
        string sha = PreparedLocalVehicleStore98.Text(prepared, "sourceMeshSha256");
        if (PreparedLocalVehicleStore98.Hash(PreparedElectricVehicle98.ReadMember(directory, row,
            role, sourceMesh, 64 * 1024 * 1024)) != sha)
            throw new InvalidDataException("Prepared instance Product differs from its original mesh digest.");
        var parts = prepared.GetProperty("parts");
        if (parts.GetArrayLength() == 0 || parts.EnumerateArray().Any(part =>
            part.GetProperty("parent").ValueKind != JsonValueKind.Null))
            throw new InvalidDataException("Prepared instance Product requires rigid geometry.");
        return new(sourceMesh, sha, parts);
    }

    internal static uint ReadQuantity(SurveyorNativeConfig config, string name, bool optional = false)
    {
        var field = config.Fields.SingleOrDefault(field => field.Name == name);
        if (field is null && optional) return 0;
        if (field is { Kind: 1, Value.Length: 4 } && BinaryPrimitives.ReadInt32LittleEndian(field.Value) is >= 0 and var integer)
            return (uint)integer;
        if (optional && PreparedElectricVehicle98.Number(config, name) == 0) return 0;
        throw new InvalidDataException("Expected a nonnegative original ProductQueue integer: " + name);
    }

    private static SurveyorNativeConfig Container(SurveyorNativeConfigField field)
    {
        if (field.Kind != 0) throw new InvalidDataException("The original train queue directory is not a CHUMP container.");
        var bytes = new byte[16 + field.Value.Length];
        "ACS$"u8.CopyTo(bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12), checked((uint)field.Value.Length));
        field.Value.CopyTo(bytes, 16);
        return new(bytes);
    }
}
