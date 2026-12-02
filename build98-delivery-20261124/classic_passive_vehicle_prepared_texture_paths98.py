"""Use the shared prepared material's full portable texture reference."""

edit("ClassicSourcePassiveVehicles98.cs", """                        materialRows.Add(new { id, name = row.Name, texture = "addons/" + row.Texture,""",
    """                        materialRows.Add(new { id, name = row.Name, texture = row.Texture,""")
