# Keep an authored initial amount on the vehicle template until ordinary live inventory admission.
edit("PreparedVehicleQueues98.cs", '''        IReadOnlyList<InstanceMesh>? Cargo, byte[]? SavedVariants);''', '''        IReadOnlyList<InstanceMesh>? Cargo, byte[]? SavedVariants)
    {
        internal uint PendingInitialCount => Cargo is { Count: > 1 } && SavedVariants is null ? InitialCount : 0;
        internal uint PrototypeCount => PendingInitialCount == 0 ? InitialCount : 0;
    }''')

edit("PreparedVehicleQueues98.cs", '''            else if (cargo is { Count: > 1 } && count != 0)
                throw new InvalidDataException("A multi-variant Product with authored initial units requires an exact saved Queue100 frame.");
''', '')

edit("PreparedVehicleQueues98.cs", '''            snapshot.Queues.Add(new() { Name = queue.Name, Capacity = queue.Capacity, Quantity = queue.InitialCount,''', '''            snapshot.Queues.Add(new() { Name = queue.Name, Capacity = queue.Capacity, Quantity = queue.PrototypeCount,''')

edit("PreparedVehicleQueues98.cs", '''            Enumerable.Repeat((byte)1, checked((int)queue.InitialCount)).ToArray());''', '''            Enumerable.Repeat((byte)1, checked((int)queue.PrototypeCount)).ToArray());''')

edit("PreparedVehicleQueues98.cs", '''        writer.Write(queue.InitialCount);
        writer.Write(queue.InitialCount == 0 ? 0u : 1u);
        if (queue.InitialCount != 0)
        {
            writer.Write(queue.Product.Content);
            writer.Write(queue.Product.PackedUser);
            writer.Write(queue.InitialCount);''', '''        uint count = queue.PrototypeCount;
        writer.Write(count);
        writer.Write(count == 0 ? 0u : 1u);
        if (count != 0)
        {
            writer.Write(queue.Product.Content);
            writer.Write(queue.Product.PackedUser);
            writer.Write(count);''')

edit("PreparedVehicleQueues98.cs", '''        writer.Write(queue.ActiveCategory?.Content ?? uint.MaxValue);
        writer.Write(queue.ActiveCategory?.PackedUser ?? uint.MaxValue);''', '''        var activeCategory = count == 0 ? null : queue.ActiveCategory;
        writer.Write(activeCategory?.Content ?? uint.MaxValue);
        writer.Write(activeCategory?.PackedUser ?? uint.MaxValue);''')

edit("PreparedLocalVehicles98.cs", '''    internal NativeProductInventory.Snapshot? PreparedProducts98 { get; init; }''', '''    internal NativeProductInventory.Snapshot? PreparedProducts98 { get; init; }
    internal IReadOnlyDictionary<string,uint>? FreshInstanceCargo98 { get; init; }
    internal string? InitialCargoText98 => FreshInstanceCargo98 is { Count: > 0 } cargo
        ? "Initial cargo on placement includes " + string.Join(", ", cargo.Select(queue =>
            $"{queue.Value} {(queue.Value == 1 ? "unit" : "units")} in {queue.Key}"))
        : null;''')

edit("PreparedLocalVehicles98.cs", '''            PreparedProducts98 = inventory,
            AttachmentLod98''', '''            PreparedProducts98 = inventory,
            FreshInstanceCargo98 = queues.Any(queue => queue.PendingInitialCount != 0)
                ? new System.Collections.ObjectModel.ReadOnlyDictionary<string,uint>(
                    queues.Where(queue => queue.PendingInitialCount != 0)
                        .ToDictionary(queue => queue.Name, queue => queue.PendingInitialCount, StringComparer.Ordinal))
                : null,
            AttachmentLod98''')

edit("NativeProductCatalog.cs", '''    private NativeSessionRandom? _instanceRandom98;''', '''    private readonly Dictionary<string,IReadOnlyDictionary<string,uint>> _freshInstanceCargo98 = new(StringComparer.Ordinal);
    private NativeSessionRandom? _instanceRandom98;''')

edit("NativeProductCatalog.cs", '''        foreach (var vehicle in vehicles)
            if (vehicle.Template.Spec.PreparedSteam98 is null)
                templates.Add(vehicle.Template.Kuid, vehicle.PreparedProducts98 ?? new NativeProductInventory.Snapshot());''', '''        foreach (var vehicle in vehicles.Where(vehicle => vehicle.Template.Spec.PreparedSteam98 is null))
        {
            templates.Add(vehicle.Template.Kuid, vehicle.PreparedProducts98 ?? new NativeProductInventory.Snapshot());
            if (vehicle.FreshInstanceCargo98 is { } amounts)
                _freshInstanceCargo98.Add(vehicle.Template.Kuid, amounts);
        }''')

edit("NativeProductCatalog.cs", '''        var inventory = Bind(state,traincar,template);
        if (_instanceRandom98 is not { } random) return inventory;
        try
        {
            if (fresh && !_restoringInstanceCargo98 && random.HasOriginalCargoRandom98)
            {
                // Saved multi-variant frames arrive with their chosen coverage. A fresh
                // single-mesh native queue consumes one shared draw for each authored unit.
                foreach (var queue in inventory.Queues)
                {
                    if (queue.MutableInstanceVariants is not { Count: > 0 } choices || queue.InstanceVariantCount is not null)
                        continue;
                    var generated = random.DrawCargoVariants98(1, choices.Count);
                    for (int slot = 0; slot < generated.Length; slot++) choices[slot] = generated[slot];
                }
            }
        }
        catch
        {
            if (fresh) state.Products = null;
            throw;
        }
        foreach (var queue in inventory.Queues)
            if (queue.InstanceVariants is not null)
                queue.InstanceRandom98 = random;
        return inventory;''', '''        var initial = fresh && !_restoringInstanceCargo98 ? _freshInstanceCargo98.GetValueOrDefault(traincar) : null;
        if (initial is not null && _instanceRandom98 is not { HasOriginalCargoRandom98: true })
            throw new InvalidDataException("Fresh authored cargo requires the live session's original R250 state.");
        var inventory = Bind(state,traincar,template);
        if (_instanceRandom98 is not { } random) return inventory;
        try
        {
            foreach (var queue in inventory.Queues)
            {
                if (queue.MutableInstanceVariants is not { } choices) continue;
                queue.InstanceRandom98 = random;
                if (!fresh || _restoringInstanceCargo98 || !random.HasOriginalCargoRandom98) continue;
                if (initial?.TryGetValue(queue.Name, out uint count) == true)
                    queue.Quantity = count;
                else if (queue.InstanceVariantCount is null && choices.Count > 0)
                {
                    // The one-mesh prototype already carries the ordinary choice.
                    // Actual construction still draws once for every original unit.
                    var generated = random.DrawCargoVariants98(1, choices.Count);
                    for (int slot = 0; slot < generated.Length; slot++) choices[slot] = generated[slot];
                }
            }
        }
        catch
        {
            if (fresh) state.Products = null;
            throw;
        }
        return inventory;''')

edit("RailyardCatalog.cs", '''    string Description,QuickDriveVehicleTemplate Template);''', r'''    string Description,QuickDriveVehicleTemplate Template)
{
    internal string? InitialCargoText98 { get; init; }
    internal string InformationText98 => InitialCargoText98 is not { } initial ? Description :
        string.IsNullOrWhiteSpace(Description) ? initial : Description + "\n\n" + initial;
}''')

edit("RailyardCatalog.cs", '''                vehicle.Company, vehicle.Description, vehicle.Template));''', '''                vehicle.Company, vehicle.Description, vehicle.Template) { InitialCargoText98 = vehicle.InitialCargoText98 });''')

edit("TrainzLabWindow.Railyard.cs", '''            var lines=PrepareRailyardInfoLines98(info.Description,RailyardCppWrapDensity93);''', '''            var lines=PrepareRailyardInfoLines98(info.InformationText98,RailyardCppWrapDensity93);''')

edit("SurveyorEditorSession.Trains93.cs", '''    public IReadOnlyList<NativeTrainStock93> NativeStockPalette93 => _installedStockPalette98;''', '''    public IReadOnlyList<NativeTrainStock93> NativeStockPalette93 => _installedStockPalette98;

    internal string? NativeStockInitialCargoText98(Native.SurveyorNativeKuid resource) =>
        _actualScene18.Assets.PreparedVehicles98.SingleOrDefault(vehicle => vehicle.Resource == resource)?.InitialCargoText98;''')

edit("SurveyorPaletteHistory98.cs", '''            LastTrainContent = asset.Content, LastTrainPackedUser = asset.PackedUser
        });
    }''', '''            LastTrainContent = asset.Content, LastTrainPackedUser = asset.PackedUser
        });
        if (_editor.NativeStockInitialCargoText98(asset) is { } initialCargo)
            Status = initialCargo;
    }''')
