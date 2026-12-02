"""Prepare independent Classic resource Products and categories through the existing passive queue receiver."""

add("ClassicSourceResourceQueues98.cs")

edit("PreparedVehicleQueues98.cs", """    private static uint ReadQuantity(SurveyorNativeConfig config, string name, bool optional = false)""",
    """    internal static uint ReadQuantity(SurveyorNativeConfig config, string name, bool optional = false)""")

edit("ClassicSourcePassiveVehicles98.cs", """            "engine", "real-engine", "mass", "enginespec", "bogeys", "bogey", "bogey-1", "asset-filename", "mesh-table",""",
    """            "engine", "real-engine", "mass", "enginespec", "bogeys", "bogey", "bogey-1", "asset-filename", "mesh-table", "queues",""")

edit("ClassicSourcePassiveVehicles98.cs", """        internal sealed record Owner(string Kind, SurveyorNativeKuid Key, string Name, Dictionary<string, object> Config,
            SurveyorNativeKuid? Engine, SurveyorNativeKuid[] Bogeys, bool Powered = false);""",
    """        private static readonly HashSet<string> ProductFields = new(StringComparer.Ordinal)
        {
            "mass", "instance-type", "product-category", "mesh-table",
        };
        private static readonly HashSet<string> CategoryFields = new(StringComparer.Ordinal);

        internal sealed record Owner(string Kind, SurveyorNativeKuid Key, string Name, Dictionary<string, object> Config,
            SurveyorNativeKuid? Engine, SurveyorNativeKuid[] Bogeys, bool Powered = false,
            ClassicSourceResourceQueues98.Queue[]? Queues = null, SurveyorNativeKuid? Category = null)
        {
            internal IEnumerable<SurveyorNativeKuid> Dependencies()
            {
                if (Engine is { } engine) yield return engine;
                foreach (var bogey in Bogeys) yield return bogey;
                foreach (var queue in Queues ?? []) yield return queue.Product;
                if (Category is { } category) yield return category;
            }
        }""")

edit("ClassicSourcePassiveVehicles98.cs", """        internal static bool IsKind(string kind) => kind is "traincar" or "bogey" or "engine";""",
    """        internal static bool IsKind(string kind) => kind is "traincar" or "bogey" || IsConfigOnlyKind(kind);

        internal static bool IsConfigOnlyKind(string kind) => kind is "engine" or "product" or "product-category";""")

edit("ClassicSourcePassiveVehicles98.cs", """                "engine" => EngineFields,
                _ => throw new InvalidDataException("Unsupported raw Classic vehicle kind: " + kind),""",
    """                "engine" => EngineFields,
                "product" => ProductFields,
                "product-category" => CategoryFields,
                _ => throw new InvalidDataException("Unsupported raw Classic vehicle kind: " + kind),""")

edit("ClassicSourcePassiveVehicles98.cs", """            float build = PreparedElectricVehicle98.Number(native, "trainz-build");
            if (build <= 0 || build > 3.8f)
                throw new InvalidDataException("Raw Classic vehicle needs a source build through Trainz 12: " + key);""",
    """            if (kind is not ("product" or "product-category") || config.ContainsKey("trainz-build"))
            {
                float build = PreparedElectricVehicle98.Number(native, "trainz-build");
                if (build <= 0 || build > 3.8f)
                    throw new InvalidDataException("Raw Classic vehicle source exceeds its supported build through Trainz 12: " + key);
            }""")

edit("ClassicSourcePassiveVehicles98.cs", """            if (kind == "engine")
            {
                _ = PreparedPassiveEngine98.ReadOriginal(bytes, key, key);""",
    """            if (kind is "product" or "product-category")
                return ReadResource(kind, config, native, key, name);
            if (kind == "engine")
            {
                _ = PreparedPassiveEngine98.ReadOriginal(bytes, key, key);""")

edit("ClassicSourcePassiveVehicles98.cs", """            var engine = native.ReadKuid("enginespec");
            var bogeys = ReadBogeys(config, key);
            var declared = Dependencies(config, "kuid-table");
            var expectedDeps = bogeys.Append(engine).Select(value => value.ToString()).ToHashSet(StringComparer.Ordinal);
            if (declared.Concat(Dependencies(config, "optional-kuid-table")).Any(dependency => !expectedDeps.Contains(dependency)))
                throw new InvalidDataException("Raw Classic traincar has dependencies outside its exact engine and bogeys: " + key);
            return new(kind, key, name, config, engine, bogeys, powered);
        }

        private static SurveyorNativeKuid[] ReadBogeys""",
    """            var engine = native.ReadKuid("enginespec");
            var bogeys = ReadBogeys(config, key);
            var queues = ClassicSourceResourceQueues98.ReadTraincar(native, key);
            if (powered && queues.Length != 0)
                throw new InvalidDataException("Raw Classic resource queues require a passive original TrainCar: " + key);
            var owner = new Owner(kind, key, name, config, engine, bogeys, powered, queues);
            RequireDeclaredDependencies(owner);
            return owner;
        }

        private static Owner ReadResource(string kind, Dictionary<string, object> config,
            SurveyorNativeConfig native, SurveyorNativeKuid key, string name)
        {
            if (config.GetValueOrDefault("kuid") is not SurveyorNativeKuid exact || exact != key)
                throw new InvalidDataException("Raw Classic resource requires its full original KUID in config: " + key);
            SurveyorNativeKuid? category = null;
            if (kind == "product")
            {
                if (Text(config, "instance-type") != "resource" || config.TryGetValue("mesh-table", out var table) &&
                    table is not Dictionary<string, object> { Count: 0 })
                    throw new InvalidDataException("Raw Classic Product requires a resource-only source without item-mesh geometry: " + key);
                if (PreparedElectricVehicle98.Number(native, "mass") < 0)
                    throw new InvalidDataException("Raw Classic Product has a negative authored unit mass: " + key);
                if (config.ContainsKey("product-category"))
                {
                    category = native.ReadKuid("product-category");
                    if (category.Value.IsNullResource97f11)
                        throw new InvalidDataException("Raw Classic Product has an empty original category reference: " + key);
                }
            }
            var owner = new Owner(kind, key, name, config, null, [], Category: category);
            RequireDeclaredDependencies(owner);
            return owner;
        }

        private static void RequireDeclaredDependencies(Owner owner)
        {
            var declared = Dependencies(owner.Config, "kuid-table").Concat(Dependencies(owner.Config, "optional-kuid-table"));
            var exact = owner.Dependencies().Select(key => key.ToString()).ToHashSet(StringComparer.Ordinal);
            if (declared.Any(dependency => !exact.Contains(dependency)))
                throw new InvalidDataException("Raw Classic vehicle source declares an unsupported dependency: " + owner.Key);
        }

        private static SurveyorNativeKuid[] ReadBogeys""")

edit("ClassicSourcePassiveVehicles98.cs", """                foreach (var request in source.Owner.Bogeys) Require(request, "bogey");

                void Require(SurveyorNativeKuid key, string kind)
                {
                    if (sources.TryGetValue(key, out var provider) && provider.Owner.Kind == kind) used.Add(key);
                    else missing.Add($"{source.Owner.Key} needs exact {kind} {key}");
                }""",
    """                foreach (var request in source.Owner.Bogeys) Require(request, "bogey");
                foreach (var queue in source.Owner.Queues ?? [])
                {
                    if (Require(queue.Product, "product") is not { } product) continue;
                    if (product.Owner.Category is { } category)
                    {
                        if (queue.InitialCount != 0 || sources.ContainsKey(category)) Require(category, "product-category");
                    }
                    else if (queue.InitialCount != 0)
                        missing.Add($"{source.Owner.Key}/{queue.Name} initial Product {queue.Product} needs an authored category");
                }

                Source? Require(SurveyorNativeKuid key, string kind)
                {
                    if (sources.TryGetValue(key, out var provider) && provider.Owner.Kind == kind)
                    {
                        used.Add(key);
                        return provider;
                    }
                    missing.Add($"{source.Owner.Key} needs exact {kind} {key}");
                    return null;
                }""")

edit("ClassicSourcePassiveVehicles98.cs", """            var firstSeat = Frame(bodyModel, "a.bog0");
            var secondSeat = Frame(bodyModel, "a.bog1");""",
    """            var productQueues = new List<Dictionary<string, object>>();
            foreach (var queue in owner.Queues ?? [])
            {
                if (queue.AttachmentPoints?.Any(name => !bodyModel.Frames.ContainsKey(name)) == true)
                    throw new InvalidDataException($"Raw Classic traincar {key} lacks an original attachment point for {queue.Name}.");
                var product = source[queue.Product];
                int ordinal = productQueues.Count;
                Retain("product-" + ordinal, product);
                if (product.Owner.Category is { } category && source.TryGetValue(category, out var categorySource))
                    Retain("product-category-" + ordinal, categorySource);
                productQueues.Add(queue.Describe(product.Owner.Category));
            }
            var firstSeat = Frame(bodyModel, "a.bog0");
            var secondSeat = Frame(bodyModel, "a.bog1");""")

edit("ClassicSourcePassiveVehicles98.cs", """            else manifest.Add("engineProvider", Wire(engine.Owner.Key));
            if (bumpBank.Length != 0)""",
    """            else manifest.Add("engineProvider", Wire(engine.Owner.Key));
            if (productQueues.Count != 0) manifest.Add("productQueues", productQueues);
            if (bumpBank.Length != 0)""")

edit("ClassicSourceImports98.cs", """            if (kind == "engine" && filesByName.Count != 1)
                throw new InvalidDataException("A raw passive Classic Engine must contain only its original config.chump.");""",
    """            if (RawVehicle.IsConfigOnlyKind(kind) && filesByName.Count != 1)
                throw new InvalidDataException($"A raw Classic {kind} must contain only its original config.chump.");""")

edit("ClassicSourceImports98.cs", """            foreach (var source in vehicleSources.Values)
            {
                if (source.Owner.Engine is not { } engine) continue;
                available.Add(engine);
                available.UnionWith(source.Owner.Bogeys);
            }""",
    """            foreach (var source in vehicleSources.Values) available.UnionWith(source.Owner.Dependencies());""")

edit("ClassicSourceImports98.Cdp.cs", '''        if (kind == "engine" && !files.IsEmpty)
            throw new InvalidDataException("A raw passive Classic Engine must contain only its original config.chump.");
        if (kind != "engine" && (files.IsEmpty || !compressed))''',
    '''        bool configOnly = RawVehicle.IsConfigOnlyKind(kind);
        if (configOnly && !files.IsEmpty)
            throw new InvalidDataException($"A raw Classic {kind} must contain only its original config.chump.");
        if (!configOnly && (files.IsEmpty || !compressed))''')
