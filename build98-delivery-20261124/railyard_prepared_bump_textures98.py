"""Supplier edits added with wq.py."""

edit('RailyardPreview.cs', r'''_stockBump98 = StockBumpMaterials98.Load(catalog.AssetsDir, catalog.Visuals.Meshes);''',
    r'''_stockBump98 = StockBumpMaterials98.Load(catalog.AssetsDir, catalog.Visuals.Meshes, catalog.PreparedVehicles98);''')
