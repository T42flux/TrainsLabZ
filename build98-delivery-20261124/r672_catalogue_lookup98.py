"""Use the active catalogue selection when resolving files by kind."""

edit("RouteCatalogues98.cs",
    "if (!declared.TryGetValue(map, out var declaration) || !declaration.Catalogues.TryGetValue(kind, out var entry))",
    "if (Find(map) is not { } declaration || !declaration.Catalogues.TryGetValue(kind, out var entry))")
