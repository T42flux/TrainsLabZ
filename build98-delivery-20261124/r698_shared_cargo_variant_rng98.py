# Use the live session's existing original R250 for new physical cargo slots.
edit("PreparedVehicleQueues98.cs", '''            if (cargo is { Count: > 1 })
            {
                if (!hasSavedQueue)
                    throw new InvalidDataException("A multi-variant Product requires an exact saved Queue100 frame.");
                using var input''', '''            if (cargo is { Count: > 1 } && hasSavedQueue)
            {
                using var input''')

edit("PreparedVehicleQueues98.cs", '''            else if (hasSavedQueue)
                throw new InvalidDataException("Saved Queue100 input requires a multi-variant rigid Product.");''', '''            else if (hasSavedQueue)
                throw new InvalidDataException("Saved Queue100 input requires a multi-variant rigid Product.");
            else if (cargo is { Count: > 1 } && count != 0)
                throw new InvalidDataException("A multi-variant Product with authored initial units requires an exact saved Queue100 frame.");''')

edit("PreparedVehicleQueues98.cs", '''                if (savedVariants.Any(variant => variant == 0 || variant > cargo.Count))''',
     '''                if (savedVariants.Any(variant => !NativeProductInventory.QueueState.ValidInstanceVariant98(variant, cargo.Count)))''')

edit("NativeProductInventory.cs", '''                    if (next > variants.Count && InstanceVariantCount.HasValue)
                        throw new InvalidDataException("Loading a saved multi-variant Product requires the session's original cargo random placement receiver.");
                    if (next < variants.Count) variants.RemoveRange(next, variants.Count - next);
                    while (variants.Count < next) variants.Add(1);''', '''                    if (next > variants.Count)
                    {
                        int added = next - variants.Count;
                        if (InstanceRandom98 is { HasOriginalCargoRandom98: true } random)
                            variants.AddRange(random.DrawCargoVariants98(InstanceVariantCount ?? 1, added));
                        else if (InstanceVariantCount.HasValue)
                            throw new InvalidDataException("Loading a multi-variant Product requires the session's original cargo random placement receiver.");
                        else
                            variants.AddRange(Enumerable.Repeat((byte)1, added));
                    }
                    else if (next < variants.Count)
                        variants.RemoveRange(next, variants.Count - next);''')

edit("NativeProductInventory.cs", '''        internal byte? InstanceVariantCount { get; init; }''', '''        internal byte? InstanceVariantCount { get; init; }
        internal NativeSessionRandom? InstanceRandom98 { get; set; }''')

edit("NativeProductInventory.cs", '''                    variant > 0 && variant <= (q.InstanceVariantCount ?? 1))))&&''',
     '''                    QueueState.ValidInstanceVariant98(variant, q.InstanceVariantCount ?? 1))))&&''')

edit("NativeProductInventory.cs", '''        internal static bool ValidAttachmentPoints''',
     '''        // Inventory.Add caps the range maximum at 254 and stores the inclusive draw plus one.
        internal static bool ValidInstanceVariant98(byte value, int meshCount) =>
            value > 0 && value <= Math.Min(meshCount, 254) + 1;

        internal static bool ValidAttachmentPoints''')

edit("NativeNormalSession.cs", '''        var productCatalog=new NativeProductCatalog(assets.AssetsDir);
        productCatalog.BindQueueFreeWagons98(assets.PreparedVehicles98);''', '''        var random = new NativeSessionRandom();
        if (restored)
        {
            if (request.Restored!.World.OriginalRandom is { } originalRandom)
                random.RestoreOriginal(originalRandom);
            else
                random.RestoreState(request.Restored!.World.RandomState);
        }
        var productCatalog=new NativeProductCatalog(assets.AssetsDir);
        productCatalog.BindInstanceCargoRandom98(random, restored);
        productCatalog.BindQueueFreeWagons98(assets.PreparedVehicles98);''')

edit("NativeNormalSession.cs", '''        var random = new NativeSessionRandom();
        var soundSpecifications=new NativeSoundSpecification(assets.AssetsDir);''', '''        var soundSpecifications=new NativeSoundSpecification(assets.AssetsDir);''')

edit("NativeNormalSession.cs", '''            if(request.Restored!.World.OriginalRandom is { } originalRandom)
                session._random.RestoreOriginal(originalRandom);
            else session._random.RestoreState(request.Restored!.World.RandomState);
            var savedSignals = request.Restored!.Signals.ToDictionary(s => s.Identity);''', '''            var savedSignals = request.Restored!.Signals.ToDictionary(s => s.Identity);''')

edit("NativeNormalSession.cs", '''        world.CompleteSignalQueryPublicationsRestore83();
        world.CompleteSignalQueryRegistryRestore83();''', '''        productCatalog.CompleteInstanceCargoRestore98();
        world.CompleteSignalQueryPublicationsRestore83();
        world.CompleteSignalQueryRegistryRestore83();''')

edit("NativeNormalSession.cs", '''    public NativeOriginalRandom.Snapshot? CaptureOriginal() => _original?.Capture();''', '''    internal bool HasOriginalCargoRandom98 => _original is not null;

    internal byte[] DrawCargoVariants98(int variants, int count)
    {
        var original = _original ?? throw new InvalidDataException("The session has no original R250 state for cargo.");
        int maximum = Math.Min(variants, 254);
        var chosen = new byte[count];
        for (int slot = 0; slot < count; slot++)
            chosen[slot] = checked((byte)(original.Variant(maximum) + 1));
        return chosen;
    }

    public NativeOriginalRandom.Snapshot? CaptureOriginal() => _original?.Capture();''')

edit("NativeProductCatalog.cs", '''    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<VehiclePhysicsState, NativeProductInventory.Snapshot> profileOwners98 = new();''', '''    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<VehiclePhysicsState, NativeProductInventory.Snapshot> profileOwners98 = new();
    private NativeSessionRandom? _instanceRandom98;
    private bool _restoringInstanceCargo98;

    internal void BindInstanceCargoRandom98(NativeSessionRandom random, bool restoring)
    {
        _instanceRandom98 = random;
        _restoringInstanceCargo98 = restoring;
    }

    internal void CompleteInstanceCargoRestore98() => _restoringInstanceCargo98 = false;

    internal Action? PrepareInstanceCargoRollback98(IReadOnlyList<TrainVehicle> cars)
    {
        if (_instanceRandom98 is not { } random) return null;
        var owners = cars.Where(car => templates.TryGetValue(car.Spec.Traincar, out var template) &&
            template.Queues.Any(queue => queue.InstanceVariants is not null))
            .Select(car => car.Dynamics ?? throw new InvalidDataException("An instance Product has no physical inventory owner."))
            .Select(state => (State: state, Previous: state.Products)).ToArray();
        if (owners.Length == 0) return null;
        var previousRandom = random.CaptureOriginal();
        return () =>
        {
            foreach (var (state, previous) in owners) state.Products = previous;
            if (previousRandom is not null) random.RestoreOriginal(previousRandom);
        };
    }''')

edit("NativeProductCatalog.cs", '''        return Bind(state,traincar,template);
    }

    internal NativeProductInventory Bind(VehiclePhysicsState state, VehiclePhysicsSpec spec)''', '''        bool fresh = state.Products is null;
        var inventory = Bind(state,traincar,template);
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
        return inventory;
    }

    internal NativeProductInventory Bind(VehiclePhysicsState state, VehiclePhysicsSpec spec)''')

edit("TrainSim.QuickDriveComposition.cs", '''        var restore=CaptureQuickDriveCompositionMaps();
        var registration=PrepareQuickDriveWorldRegistration(plan);''', '''        var restore=CaptureQuickDriveCompositionMaps();
        var restoreInstanceCargo = _secondPostInputs?.ProductCatalog?.PrepareInstanceCargoRollback98(cars);
        var registration=PrepareQuickDriveWorldRegistration(plan);''')

edit("TrainSim.QuickDriveComposition.cs", '''            // AddNativeTrainManager publishes persistent driver/contact slots''', '''            restoreInstanceCargo?.Invoke();
            // AddNativeTrainManager publishes persistent driver/contact slots''')

edit("NativeVehicleAnimationModel.Cargo.cs", '''            void Update(NativeProductInventory.Queue changed)
            {
                var choices = changed.InstanceVariants!;''', '''            var lastSelected = new byte[source.Transforms.Count];
            void Update(NativeProductInventory.Queue changed)
            {
                var choices = changed.InstanceVariants!;''')

edit("NativeVehicleAnimationModel.Cargo.cs", '''                    int selected = choices[slot] - 1;
                    (placements[selected] ??= []).Add(source.Transforms[slot]);''', '''                    byte choice = choices[slot];
                    if (choice <= source.VariantParts.Count)
                        lastSelected[slot] = choice;
                    // The native selector does no switch at the inclusive upper endpoint.
                    // A reused live slot retains its previous root selection. A root
                    // mask for a newly constructed out-of-range slot is unverified.
                    if (lastSelected[slot] is > 0 and var selected)
                        (placements[selected - 1] ??= []).Add(source.Transforms[slot]);''')
