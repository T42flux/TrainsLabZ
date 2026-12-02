# One rigid authored Product mesh has deterministic instance index 1.
# Offsets and coverage come from the original ProductQueue and Inventory writers.

edit("PreparedVehicleQueues98.cs", '''        SurveyorNativeKuid Product, float UnitMass, SurveyorNativeKuid? ActiveCategory, string[]? AttachmentPoints);''', '''        SurveyorNativeKuid Product, float UnitMass, SurveyorNativeKuid? ActiveCategory, string[]? AttachmentPoints,
        InstanceMesh? Cargo);
    internal sealed record InstanceMesh(string Source, string Sha256, JsonElement Parts);''')

edit("PreparedVehicleQueues98.cs", '''            if (filter is not null || points is not null)
            {
                var meshTable = product.Fields.SingleOrDefault(field => field.Name == "mesh-table");
                if (product.ReadText("instance-type") != "resource" ||
                    (meshTable is not null && Container(meshTable).Fields.Count != 0) ||
                    product.Fields.Any(field => field.Name == "product-texture"))
                    throw new InvalidDataException("Requires an item-mesh or product-texture receiver for this Product.");
            }
            string[]? attachments = null;''', '''            string[]? attachments = null;''')

edit("PreparedVehicleQueues98.cs", '''            if (requested != physical)
''', '''            InstanceMesh? cargo = null;
            bool preparedCargo = item.TryGetProperty("instanceMesh", out var instance);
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
                    var variants = Container(meshTable);
                    if (variants.Fields.Count != 1 || variants.Fields[0].Name != "default")
                        throw new InvalidDataException("Requires a multi-variant or another item-mesh receiver for this Product.");
                    var slot = Container(variants.Fields[0]);
                    string sourceMesh = slot.ReadText("mesh").Replace('\\\\', '/').ToLowerInvariant();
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
                    cargo = new(sourceMesh, sha, parts);
                }
                else if (kind != "resource" || texture || (meshTable is not null && Container(meshTable).Fields.Count != 0))
                    throw new InvalidDataException("Requires an item-mesh or product-texture receiver for this Product.");
            }
            if (preparedCargo && cargo is null)
                throw new InvalidDataException("Prepared TrainCar invents instance Product geometry.");
            if (requested != physical)
''')

edit("PreparedVehicleQueues98.cs", '''            result.Add(new(source.Name, capacity, count, physical, mass, category, attachments));''', '''            result.Add(new(source.Name, capacity, count, physical, mass, category, attachments, cargo));''')

edit("PreparedVehicleQueues98.cs", '''                AttachmentPoints = queue.AttachmentPoints });''', '''                AttachmentPoints = queue.AttachmentPoints, InstanceVariants = InitialVariants(queue) });''')

edit("PreparedVehicleQueues98.cs", '''    internal static void Write(BinaryWriter writer, Queue[] queues)
''', '''    private static byte[]? InitialVariants(Queue queue)
        => queue.Cargo is null ? null : Enumerable.Repeat((byte)1, checked((int)queue.InitialCount)).ToArray();

    internal static void Write(BinaryWriter writer, Queue[] queues)
''')

edit("PreparedVehicleQueues98.cs", '''                writer.Write(-1); // No attachment-coverage offset.
            }
            writer.Write(0u); // Attachment-coverage bytes.
''', '''                writer.Write(queue.Cargo is null ? -1 : 0);
            }
            var variants = InitialVariants(queue);
            writer.Write((uint)(variants?.Length ?? 0));
            if (variants is not null) writer.Write(variants);
''')

edit("NativeProductInventory.cs", '''                if(_quantity==value)return;
                _quantity=value;QuantityChanged?.Invoke(this);''', '''                if(_quantity==value)return;
                if (MutableInstanceVariants is { } variants)
                {
                    if (value > Capacity) throw new InvalidDataException("Instance Product exceeds its authored attachment capacity.");
                    int next = checked((int)value);
                    if (next < variants.Count) variants.RemoveRange(next, variants.Count - next);
                    while (variants.Count < next) variants.Add(1);
                }
                _quantity=value;QuantityChanged?.Invoke(this);''')

edit("NativeProductInventory.cs", '''        public IReadOnlyList<string>? AttachmentPoints {get;init;}
''', '''        public IReadOnlyList<string>? AttachmentPoints {get;init;}
        internal List<byte>? MutableInstanceVariants {get;init;}
        internal IReadOnlyList<byte>? InstanceVariants => MutableInstanceVariants;
''')

edit("NativeProductInventory.cs", '''            (q.AttachmentPoints is null || q.ProductKuid is not null && QueueState.ValidAttachmentPoints(q.AttachmentPoints,q.Capacity)))&&''', '''            (q.AttachmentPoints is null || q.ProductKuid is not null && QueueState.ValidAttachmentPoints(q.AttachmentPoints,q.Capacity)) &&
            (q.InstanceVariants is null || q.AttachmentPoints?.Length == q.Capacity && q.Capacity <= 256 &&
                q.InstanceVariants.Length == q.Quantity && q.InstanceVariants.All(variant => variant == 1)))&&''')

edit("NativeProductInventory.cs", '''        public string[]? AttachmentPoints {get;set;}

        internal static bool''', '''        public string[]? AttachmentPoints {get;set;}
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public byte[]? InstanceVariants {get;set;}

        internal static bool''')

edit("NativeProductInventory.cs", '''        AttachmentPoints=q.AttachmentPoints?.ToArray()}).ToList()};''', '''        AttachmentPoints=q.AttachmentPoints?.ToArray(),InstanceVariants=q.InstanceVariants?.ToArray()}).ToList()};''')

edit("NativeProductInventory.cs", '''            AttachmentPoints=q.AttachmentPoints is null ? null : Array.AsReadOnly(q.AttachmentPoints.ToArray())});return result;''', '''            AttachmentPoints=q.AttachmentPoints is null ? null : Array.AsReadOnly(q.AttachmentPoints.ToArray()),
            MutableInstanceVariants=q.InstanceVariants?.ToList()});return result;''')

edit("NativeProductCatalog.cs", '''                    (q.AttachmentPoints is null ? t.AttachmentPoints is not null :''', '''                    (q.InstanceVariants is null) != (t.InstanceVariants is null) ||
                    (q.AttachmentPoints is null ? t.AttachmentPoints is not null :''')

edit("PreparedLocalVehicles98.cs", '''        var inventory = row.TryGetProperty("productQueues", out _)
            ? PreparedVehicleQueues98.Inventory(PreparedVehicleQueues98.Read(directory, row, config)) : null;''', '''        var queues = row.TryGetProperty("productQueues", out _)
            ? PreparedVehicleQueues98.Read(directory, row, config) : [];
        var inventory = PreparedVehicleQueues98.Inventory(queues);''')

edit("PreparedLocalVehicles98.cs", '''        var shape = Bounds();
        var template = new QuickDriveVehicleTemplate(key, name, spec, parts, spans) { PreparedResource98 = resource };
        return new(resource, manifestSha256, template, donor, new(key, occurrences, bogies),''', '''        var shape = Bounds();
        var cargo = new List<VehicleAnimationCatalogue.InstanceCargo98>();
        foreach (var queue in queues)
        {
            if (queue.Cargo is not { } mesh) continue;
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
            }
            var transforms = queue.AttachmentPoints!.Select(point =>
            {
                var frame = bodyFrames.Single(frame => frame.Name == point);
                return VehicleBoneCatalogue.ToRenderMatrix(frame.Position, frame.Orientation);
            }).ToArray();
            cargo.Add(new(queue.Name, Array.AsReadOnly(queue.AttachmentPoints), Array.AsReadOnly(transforms),
                partOrdinals.AsReadOnly()));
        }
        var template = new QuickDriveVehicleTemplate(key, name, spec, parts, spans) { PreparedResource98 = resource };
        return new(resource, manifestSha256, template, donor, new(key, occurrences, bogies) { InstanceCargo = cargo.AsReadOnly() },''')

edit("VehicleAnimationCatalogue.cs", '''    public sealed record Vehicle(string Kuid,IReadOnlyList<Part> Parts,IReadOnlyList<Bogie> Bogies);''', '''    public sealed record Vehicle(string Kuid,IReadOnlyList<Part> Parts,IReadOnlyList<Bogie> Bogies)
    {
        internal IReadOnlyList<InstanceCargo98> InstanceCargo { get; init; } = [];
    }
    internal sealed record InstanceCargo98(string Queue, IReadOnlyList<string> AttachmentPoints,
        IReadOnlyList<Matrix4> Transforms, IReadOnlyList<int> Parts);''')

edit("SceneData.cs", '''    internal Matrix4? PreviewMount98 { get; init; }''', '''    internal Matrix4? PreviewMount98 { get; init; }
    internal bool QueueInstanceCargo98 { get; init; }''')

edit("Scene.cs", '''    internal int StockMeshId98 { get; init; } = -1;
''', '''    internal int StockMeshId98 { get; init; } = -1;
    internal bool QueueInstanceCargo98 { get; init; }
''')

edit("Scene.cs", '''                        StockMeshId98 = part.MeshId,
''', '''                        StockMeshId98 = part.MeshId,
                        QueueInstanceCargo98 = part.QueueInstanceCargo98,
''')

edit("Scene.VehicleAnimation.cs", '''        =>_slotInstancePublications.GetValueOrDefault(draw)?.Render;''', '''        =>_slotInstancePublications.GetValueOrDefault(draw)?.Render ??
            (draw.QueueInstanceCargo98 ? Array.Empty<NativeVehicleRenderInstance>() : null);''')

edit("NativeVehicleAnimationModel.MeshSlots.cs", '''    public IReadOnlyList<Matrix4>? PartInstancePoses(int ordinal)=>Ready?_slotPartInstances.GetValueOrDefault(ordinal):null;''', '''    public IReadOnlyList<Matrix4>? PartInstancePoses(int ordinal) => Ready
        ? _cargoInstancePoses.GetValueOrDefault(ordinal) ?? _slotPartInstances.GetValueOrDefault(ordinal) : null;''')

edit("NativeVehicleAnimationModel.cs", '''    public Matrix4? PartPose(int ordinal)=>Ready?_parts[ordinal]:null;''', '''    public Matrix4? PartPose(int ordinal) => !Ready ? null :
        _cargoInstancePoses.TryGetValue(ordinal, out var cargo) ?
            cargo.Count == 0 ? Matrix4.Identity : cargo[0] : _parts[ordinal];''')

edit("NativeVehicleAnimationModel.Cargo.cs", '''namespace TrainzLab.Engine;''', '''using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;''')

edit("NativeVehicleAnimationModel.Cargo.cs", '''    private NativeProductInventory? _products;
''', '''    private NativeProductInventory? _products;
    private readonly Dictionary<int,IReadOnlyList<Matrix4>> _cargoInstancePoses = [];
    private readonly List<(NativeProductInventory.Queue Queue, Action<NativeProductInventory.Queue> Refresh)> _instanceCargoListeners = [];

    private void BindCargoInstances(NativeProductInventory? products)
    {
        foreach (var (queue, refresh) in _instanceCargoListeners) queue.QuantityChanged -= refresh;
        _instanceCargoListeners.Clear();
        foreach (var source in Definition.InstanceCargo)
        {
            foreach (int ordinal in source.Parts) _cargoInstancePoses[ordinal] = Array.Empty<Matrix4>();
            if (products is null) continue;
            var queue = products.Queues.SingleOrDefault(row => row.Name == source.Queue);
            if (queue?.InstanceVariants is null || queue.AttachmentPoints is null ||
                !queue.AttachmentPoints.SequenceEqual(source.AttachmentPoints))
                throw new InvalidDataException("The physical ProductQueue differs from its authored instance attachments.");
            void Update(NativeProductInventory.Queue changed)
            {
                var poses = Array.AsReadOnly(source.Transforms.Take(changed.InstanceVariants!.Count).ToArray());
                foreach (int ordinal in source.Parts) _cargoInstancePoses[ordinal] = poses;
            }
            queue.QuantityChanged += Update;
            _instanceCargoListeners.Add((queue, Update));
            Update(queue);
        }
    }
''')

edit("NativeVehicleAnimationModel.Cargo.cs", '''        _products=products;if(products is null)return;''', '''        _products=products;
        BindCargoInstances(products);
        if(products is null)return;''')

edit("RailyardPreview.cs", '''            animation=new(catalogue,definition);
            // The preview owns''', '''            animation=new(catalogue,definition);
            if (definition.InstanceCargo.Count != 0)
            {
                var source = Catalog.PreparedVehicles98.Single(vehicle => vehicle.Template.Kuid == entry.Kuid);
                animation.BindProducts(NativeProductInventory.Restore(source.PreparedProducts98!));
            }
            // The preview owns''')

edit("Renderer.TrainRelevance97f13.cs", '''        foreach (var draw in consist.Parts)
        {
            Include(draw, ref min, ref max);''', '''        foreach (var draw in consist.Parts)
        {
            if (draw.QueueInstanceCargo98 && (draw.SourceInstanceModels?.Count ?? 0) == 0) continue;
            Include(draw, ref min, ref max);''')
