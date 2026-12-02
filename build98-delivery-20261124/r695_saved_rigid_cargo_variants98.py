# Bind independently authored rigid cargo to the one-based choices in its original Queue100.
edit("PreparedVehicleQueues98.cs", '''        InstanceMesh? Cargo);''', '''        IReadOnlyList<InstanceMesh>? Cargo, byte[]? SavedVariants);''')

edit("PreparedVehicleQueues98.cs", '''            InstanceMesh? cargo = null;
            bool preparedCargo = item.TryGetProperty("instanceMesh", out var instance);''', '''            IReadOnlyList<InstanceMesh>? cargo = null;
            bool preparedSingle = item.TryGetProperty("instanceMesh", out var instance);
            bool preparedMultiple = item.TryGetProperty("instanceMeshes", out var instances);
            bool preparedCargo = preparedSingle || preparedMultiple;
            bool hasSavedQueue = item.TryGetProperty("savedQueueSha256", out var savedDigest);''')

edit("PreparedVehicleQueues98.cs", r'''                    var variants = Container(meshTable);
                    if (variants.Fields.Count != 1 || variants.Fields[0].Name != "default")
                        throw new InvalidDataException("Requires a multi-variant or another item-mesh receiver for this Product.");
                    var slot = Container(variants.Fields[0]);
                    string sourceMesh = slot.ReadText("mesh").Replace('\\', '/').ToLowerInvariant();
                    if (!sourceMesh.EndsWith(".im", StringComparison.Ordinal) ||
                        slot.Fields.Any(field => field.Name is not ("mesh" or "auto-create")) ||
                        ReadQuantity(slot, "auto-create") != 1 || !preparedCargo ||
                        sourceMesh != PreparedLocalVehicleStore98.Text(instance, "source"))
                        throw new InvalidDataException("Prepared instance Product differs from the authored rigid mesh.");
                    string sha = PreparedLocalVehicleStore98.Text(instance, "sourceMeshSha256");
                    if (PreparedLocalVehicleStore98.Hash(PreparedElectricVehicle98.ReadMember(directory, row,
                        role, sourceMesh, 64 * 1024 * 1024)) != sha)
                        throw new InvalidDataException("Prepared instance Product differs from its original mesh digest.");
                    var parts = instance.GetProperty("parts");
                    if (parts.GetArrayLength() == 0 || parts.EnumerateArray().Any(part =>
                        part.GetProperty("parent").ValueKind != JsonValueKind.Null))
                        throw new InvalidDataException("Prepared instance Product requires rigid geometry.");
                    cargo = new(sourceMesh, sha, parts);''', '''                    var variants = Container(meshTable).Fields;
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
                        throw new InvalidDataException("Prepared instance Product differs from the authored rigid mesh table.");''')

edit("PreparedVehicleQueues98.cs", '''            SurveyorNativeKuid? category = null;
            if (count != 0)''', '''            SurveyorNativeKuid? category = null;
            byte[]? savedFrame = null;
            byte[]? savedVariants = null;
            if (cargo is { Count: > 1 })
            {
                if (!hasSavedQueue)
                    throw new InvalidDataException("A multi-variant Product requires an exact saved Queue100 frame.");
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
                if (savedVariants.Any(variant => variant == 0 || variant > cargo.Count))
                    throw new InvalidDataException("Saved Queue100 has a variant outside its authored item-mesh table.");
            }
            else if (hasSavedQueue)
                throw new InvalidDataException("Saved Queue100 input requires a multi-variant rigid Product.");
            if (count != 0)''')

edit("PreparedVehicleQueues98.cs", '''            result.Add(new(source.Name, capacity, count, physical, mass, category, attachments, cargo));''', '''            var queue = new Queue(source.Name, capacity, count, physical, mass, category, attachments, cargo, savedVariants);
            if (savedFrame is not null)
            {
                using var wire = new MemoryStream();
                using var writer = new BinaryWriter(wire);
                WriteQueue(writer, queue);
                if (!wire.ToArray().AsSpan().SequenceEqual(savedFrame))
                    throw new InvalidDataException("Saved Queue100 differs from the authored Product, category, attachment offsets or filters.");
            }
            result.Add(queue);''')

edit("PreparedVehicleQueues98.cs", '''                AttachmentPoints = queue.AttachmentPoints, InstanceVariants = InitialVariants(queue) });''', '''                AttachmentPoints = queue.AttachmentPoints, InstanceVariants = InitialVariants(queue),
                InstanceVariantCount = queue.Cargo is { Count: > 1 } cargo ? checked((byte)cargo.Count) : null });''')

edit("PreparedVehicleQueues98.cs", '''        => queue.Cargo is null ? null : Enumerable.Repeat((byte)1, checked((int)queue.InitialCount)).ToArray();''', '''        => queue.SavedVariants ?? (queue.Cargo is null ? null :
            Enumerable.Repeat((byte)1, checked((int)queue.InitialCount)).ToArray());''')

edit("PreparedVehicleQueues98.cs", '''        foreach (var queue in queues)
        {
            writer.Write(100u);
            writer.Write(0u);
            writer.Write(queue.Capacity);
            writer.Write(queue.InitialCount);
            writer.Write(queue.InitialCount == 0 ? 0u : 1u);
            if (queue.InitialCount != 0)
            {
                writer.Write(queue.Product.Content);
                writer.Write(queue.Product.PackedUser);
                writer.Write(queue.InitialCount);
                writer.Write(queue.Cargo is null ? -1 : 0);
            }
            var variants = InitialVariants(queue);
            writer.Write((uint)(variants?.Length ?? 0));
            if (variants is not null) writer.Write(variants);
            writer.Write(0u); // Selection word.
            // The original ProductQueue writer serializes the loaded Product's category.
            writer.Write(queue.ActiveCategory?.Content ?? uint.MaxValue);
            writer.Write(queue.ActiveCategory?.PackedUser ?? uint.MaxValue);
            writer.Write(0u); // ProductFilter version.
            writer.Write(1u);
            writer.Write(queue.Product.Content);
            writer.Write(queue.Product.PackedUser);
            writer.Write(0u); // Category filter count.
        }
    }''', r'''        foreach (var queue in queues) WriteQueue(writer, queue);
    }

    private static void WriteQueue(BinaryWriter writer, Queue queue)
    {
        writer.Write(100u);
        writer.Write(0u);
        writer.Write(queue.Capacity);
        writer.Write(queue.InitialCount);
        writer.Write(queue.InitialCount == 0 ? 0u : 1u);
        if (queue.InitialCount != 0)
        {
            writer.Write(queue.Product.Content);
            writer.Write(queue.Product.PackedUser);
            writer.Write(queue.InitialCount);
            writer.Write(queue.Cargo is null ? -1 : 0);
        }
        var variants = InitialVariants(queue);
        writer.Write((uint)(variants?.Length ?? 0));
        if (variants is not null) writer.Write(variants);
        writer.Write(0u); // Selection word.
        // The original ProductQueue writer serializes the loaded Product's category.
        writer.Write(queue.ActiveCategory?.Content ?? uint.MaxValue);
        writer.Write(queue.ActiveCategory?.PackedUser ?? uint.MaxValue);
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
    }''')

edit("NativeProductInventory.cs", '''                    int next = checked((int)value);
                    if (next < variants.Count)''', '''                    int next = checked((int)value);
                    if (next > variants.Count && InstanceVariantCount.HasValue)
                        throw new InvalidDataException("Loading a saved multi-variant Product requires the session's original cargo random placement receiver.");
                    if (next < variants.Count)''')

edit("NativeProductInventory.cs", '''        internal IReadOnlyList<byte>? InstanceVariants => MutableInstanceVariants;''', '''        internal IReadOnlyList<byte>? InstanceVariants => MutableInstanceVariants;
        internal byte? InstanceVariantCount { get; init; }''')

edit("NativeProductInventory.cs", '''            (q.InstanceVariants is null || q.AttachmentPoints?.Length == q.Capacity && q.Capacity <= 256 &&
                q.InstanceVariants.Length == q.Quantity && q.InstanceVariants.All(variant => variant == 1)))&&''', '''            (q.InstanceVariantCount is null or >= 2) &&
            (q.InstanceVariants is null ? q.InstanceVariantCount is null :
                q.AttachmentPoints?.Length == q.Capacity && q.Capacity <= 256 &&
                q.InstanceVariants.Length == q.Quantity && q.InstanceVariants.All(variant =>
                    variant > 0 && variant <= (q.InstanceVariantCount ?? 1))))&&''')

edit("NativeProductInventory.cs", '''        public byte[]? InstanceVariants {get;set;}
''', '''        public byte[]? InstanceVariants {get;set;}
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public byte? InstanceVariantCount { get; set; }
''')

edit("NativeProductInventory.cs", '''        AttachmentPoints=q.AttachmentPoints?.ToArray(),InstanceVariants=q.InstanceVariants?.ToArray()}).ToList()};''', '''        AttachmentPoints=q.AttachmentPoints?.ToArray(),InstanceVariants=q.InstanceVariants?.ToArray(),
        InstanceVariantCount=q.InstanceVariantCount}).ToList()};''')

edit("NativeProductInventory.cs", '''            MutableInstanceVariants=q.InstanceVariants?.ToList()});return result;''', '''            MutableInstanceVariants=q.InstanceVariants?.ToList(),InstanceVariantCount=q.InstanceVariantCount});return result;''')

edit("NativeProductCatalog.cs", '''                    (q.InstanceVariants is null) != (t.InstanceVariants is null) ||''', '''                    (q.InstanceVariants is null) != (t.InstanceVariants is null) || q.InstanceVariantCount != t.InstanceVariantCount ||''')

edit("VehicleAnimationCatalogue.cs", '''        IReadOnlyList<Matrix4> Transforms, IReadOnlyList<int> Parts);''', '''        IReadOnlyList<Matrix4> Transforms, IReadOnlyList<IReadOnlyList<int>> VariantParts);''')

edit("PreparedLocalVehicles98.cs", '''            if (queue.Cargo is not { } mesh) continue;
            string model = "local:" + key + "/product-queue/" + queue.Name;
            skeletons.Add(model, new(mesh.Source, mesh.Sha256, [], []));
            var partOrdinals = new List<int>();
            foreach (var part in mesh.Parts.EnumerateArray())
            {
                int id = MeshId(part);
                partOrdinals.Add(parts.Count);
                var item = new ConsistPartData { MeshId = meshBase + id, Name = model + "/" + partOrdinals.Count,
                    QueueInstanceCargo98 = true };
                AddPart(item, part, id, -1, model);
            }''', '''            if (queue.Cargo is not { } choices) continue;
            string modelRoot = "local:" + key + "/product-queue/" + queue.Name;
            var variantParts = new List<IReadOnlyList<int>>(choices.Count);
            foreach (var mesh in choices)
            {
                string model = choices.Count == 1 ? modelRoot : $"{modelRoot}/variant-{variantParts.Count + 1}";
                skeletons.Add(model, new(mesh.Source, mesh.Sha256, [], []));
                var partOrdinals = new List<int>();
                foreach (var part in mesh.Parts.EnumerateArray())
                {
                    int id = MeshId(part);
                    partOrdinals.Add(parts.Count);
                    var item = new ConsistPartData { MeshId = meshBase + id, Name = model + "/" + partOrdinals.Count,
                        QueueInstanceCargo98 = true };
                    AddPart(item, part, id, -1, model);
                }
                variantParts.Add(partOrdinals.AsReadOnly());
            }''')

edit("PreparedLocalVehicles98.cs", '''            cargo.Add(new(queue.Name, Array.AsReadOnly(points), Array.AsReadOnly(transforms),
                partOrdinals.AsReadOnly()));''', '''            cargo.Add(new(queue.Name, Array.AsReadOnly(points), Array.AsReadOnly(transforms),
                variantParts.AsReadOnly()));''')

edit("NativeVehicleAnimationModel.Cargo.cs", '''            foreach (int ordinal in source.Parts) _cargoInstancePoses[ordinal] = Array.Empty<Matrix4>();
            if (products is null) continue;
            var queue = products.Queues.SingleOrDefault(row => row.Name == source.Queue);
            if (queue?.InstanceVariants is null || queue.AttachmentPoints is null ||
                !queue.AttachmentPoints.SequenceEqual(source.AttachmentPoints))
                throw new InvalidDataException("The physical ProductQueue differs from its authored instance attachments.");
            void Update(NativeProductInventory.Queue changed)
            {
                var poses = Array.AsReadOnly(source.Transforms.Take(changed.InstanceVariants!.Count).ToArray());
                foreach (int ordinal in source.Parts) _cargoInstancePoses[ordinal] = poses;
            }''', '''            foreach (int ordinal in source.VariantParts.SelectMany(parts => parts)) _cargoInstancePoses[ordinal] = Array.Empty<Matrix4>();
            if (products is null) continue;
            var queue = products.Queues.SingleOrDefault(row => row.Name == source.Queue);
            if (queue?.InstanceVariants is null || queue.AttachmentPoints is null ||
                !queue.AttachmentPoints.SequenceEqual(source.AttachmentPoints) ||
                (queue.InstanceVariantCount ?? 1) != source.VariantParts.Count)
                throw new InvalidDataException("The physical ProductQueue differs from its authored instance attachments or mesh-table count.");
            void Update(NativeProductInventory.Queue changed)
            {
                var choices = changed.InstanceVariants!;
                var placements = new List<Matrix4>?[source.VariantParts.Count];
                for (int slot = 0; slot < choices.Count; ++slot)
                {
                    int selected = choices[slot] - 1;
                    (placements[selected] ??= []).Add(source.Transforms[slot]);
                }
                for (int variant = 0; variant < placements.Length; ++variant)
                {
                    IReadOnlyList<Matrix4> poses = placements[variant]?.AsReadOnly() ?? (IReadOnlyList<Matrix4>)Array.Empty<Matrix4>();
                    foreach (int ordinal in source.VariantParts[variant]) _cargoInstancePoses[ordinal] = poses;
                }
            }''')
