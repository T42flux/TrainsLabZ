"""Supplier edits added with wq.py."""

edit('ClassicSourcePassiveVehicles98.cs', r'''            "mass", "instance-type", "product-category", "mesh-table",''',
    r'''            "mass", "instance-type", "product-category", "mesh-table", "icon-texture",''')

edit('ClassicSourcePassiveVehicles98.cs', r'''        internal static bool IsKind(string kind) => kind is "traincar" or "bogey" || IsConfigOnlyKind(kind) ||''',
    r'''        internal static bool IsKind(string kind) => kind is "traincar" or "bogey" or "product" || IsConfigOnlyKind(kind) ||''')

edit('ClassicSourcePassiveVehicles98.cs', r'''        internal static bool IsConfigOnlyKind(string kind) => kind is "engine" or "product" or "product-category";''',
    r'''        internal static bool IsConfigOnlyKind(string kind) => kind is "engine" or "product-category";

        internal static void ValidateProductIcon(Source source, CancellationToken cancellation)
        {
            if (source.Owner.Kind != "product" || !source.Owner.Config.TryGetValue("icon-texture", out var field)) return;
            if (field is not string icon || string.IsNullOrWhiteSpace(icon))
                throw new InvalidDataException("Invalid authored Classic Product icon-texture: " + source.Owner.Key);
            string path = ResolveRelative(icon, "");
            if (!source.Members.ContainsKey(path) && path.EndsWith(".texture", StringComparison.OrdinalIgnoreCase))
                path += ".txt";
            if (!source.Members.ContainsKey(path))
                throw new InvalidDataException("Missing authored Classic Product icon-texture: " + icon);
            _ = ReadTexture(source.Members, path, cancellation);
        }''')

edit('ClassicSourceImports98.Cdp.cs', r'''        if (!configOnly && (files.IsEmpty || !compressed))
            throw new InvalidDataException($"Classic CDP {kind} requires an LZSS file bank.");''',
    r'''        if ((!configOnly && kind != "product" && files.IsEmpty) || (!files.IsEmpty && !compressed))
            throw new InvalidDataException($"Classic CDP {kind} requires an LZSS file bank.");''')

edit('ClassicSourceImports98.Cdp.cs', r'''        if (vehicle is not null) batch.AddVehicleSource(new(vehicle, input, downloadStationId));''',
    r'''        if (vehicle is not null) batch.AddVehicleSource(new(vehicle, input, downloadStationId), cancellation);''')

edit('ClassicSourceImports98.cs', r'''            if (vehicle is not null) batch.AddVehicleSource(new(vehicle, source, null));''',
    r'''            if (vehicle is not null) batch.AddVehicleSource(new(vehicle, source, null), cancellation);''')

edit('ClassicSourceImports98.cs', r'''        internal void AddVehicleSource(RawVehicle.Source source)
        {
            var key = source.Owner.Key;''',
    r'''        internal void AddVehicleSource(RawVehicle.Source source, CancellationToken cancellation)
        {
            RawVehicle.ValidateProductIcon(source, cancellation);
            var key = source.Owner.Key;''')
