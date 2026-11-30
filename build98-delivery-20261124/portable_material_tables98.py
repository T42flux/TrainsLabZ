"""Read both portable material-table shapes without changing the pinned bank."""

edit("InstalledRosworthScenery98.cs", '''        var local = ParseMaterials(document.RootElement);
''', '''        var materialTable = document.RootElement;
        if (materialTable.ValueKind == JsonValueKind.Object)
            materialTable = materialTable.GetProperty("materials");
        var local = ParseMaterials(materialTable);
''')
