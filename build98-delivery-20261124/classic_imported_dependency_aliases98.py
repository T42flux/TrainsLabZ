"""Resolve proven Classic Engine and Product obsolete-table bindings in the raw importer."""

edit("ClassicSourcePassiveVehicles98.cs", '''            if ((kind is not ("product" or "product-category") && !ClassicVehicleAudioBanks98.IsRole(kind)) ||
                config.ContainsKey("trainz-build"))''', '''            if ((kind is not ("engine" or "product" or "product-category") && !ClassicVehicleAudioBanks98.IsRole(kind)) ||
                config.ContainsKey("trainz-build"))''')

edit("ClassicSourcePassiveVehicles98.cs", '''        internal static void ValidateSelection(IReadOnlyDictionary<SurveyorNativeKuid, Source> sources)''', '''        private static Source? SelectProvider(IReadOnlyDictionary<SurveyorNativeKuid, Source> sources,
            SurveyorNativeKuid requested, string kind, bool allowObsolete)
        {
            if (sources.TryGetValue(requested, out var exact))
                return exact.Owner.Kind == kind ? exact : null;
            if (!allowObsolete) return null;

            // The physical provider declares the binding. Keep it distinct from the authored dependency in the manifest.
            Source? selected = null;
            foreach (var candidate in sources.Values)
            {
                if (candidate.Owner.Kind != kind ||
                    candidate.Owner.Config.GetValueOrDefault("obsolete-table") is not Dictionary<string, object> aliases ||
                    !aliases.Values.Any(value => value is SurveyorNativeKuid key && key == requested))
                    continue;
                if (selected is not null)
                    throw new InvalidDataException($"Classic {kind} {requested} has ambiguous obsolete providers.");
                selected = candidate;
            }
            return selected;
        }

        internal static void ValidateSelection(IReadOnlyDictionary<SurveyorNativeKuid, Source> sources)''')
edit("ClassicSourcePassiveVehicles98.cs", '''                Require(engine, "engine");''',
    '''                Require(engine, "engine", allowObsolete: !source.Owner.Powered);''')
edit("ClassicSourcePassiveVehicles98.cs", '''                    if (Require(queue.Product, "product") is not { } product) continue;''',
    '''                    if (Require(queue.Product, "product", allowObsolete: true) is not { } product) continue;''')
edit("ClassicSourcePassiveVehicles98.cs", '''                Source? Require(SurveyorNativeKuid key, string kind)
                {
                    if (sources.TryGetValue(key, out var provider) && provider.Owner.Kind == kind)
                    {
                        used.Add(key);''', '''                Source? Require(SurveyorNativeKuid key, string kind, bool allowObsolete = false)
                {
                    if (SelectProvider(sources, key, kind, allowObsolete) is { } provider)
                    {
                        used.Add(provider.Owner.Key);''')
edit("ClassicSourcePassiveVehicles98.cs", '''            var engine = source[engineKey];''', '''            var engine = SelectProvider(source, engineKey, "engine", allowObsolete: !owner.Powered)
                ?? throw new InvalidDataException($"Classic traincar {owner.Key} needs exact engine {engineKey}.");''')
edit("ClassicSourcePassiveVehicles98.cs", '''                var product = source[queue.Product];''',
    '''                var product = SelectProvider(source, queue.Product, "product", allowObsolete: true)
                    ?? throw new InvalidDataException($"Classic traincar {owner.Key} needs exact product {queue.Product}.");''')
edit("ClassicSourcePassiveVehicles98.cs", '''                productQueues.Add(queue.Describe(product.Owner.Category));''',
    '''                productQueues.Add(queue.Describe(product.Owner.Key, product.Owner.Category));''')
edit("ClassicSourceResourceQueues98.cs", '''        internal Dictionary<string, object> Describe(SurveyorNativeKuid? category)''',
    '''        internal Dictionary<string, object> Describe(SurveyorNativeKuid provider, SurveyorNativeKuid? category)''')
edit("ClassicSourceResourceQueues98.cs", '''["requested"] = requested, ["provider"] = requested,''',
    '''["requested"] = requested, ["provider"] = Wire(provider),''')
