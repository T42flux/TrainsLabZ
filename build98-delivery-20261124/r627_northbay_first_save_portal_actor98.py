"""Bind the captured Northbay Portal Basic actor on the existing native receiver."""

add("GslHost.NorthbayFirstSavePortal98.cs")
owner = "GslHost.NorthbayFirstSaveRules98.cs"
edit(owner,
     "        var keys = PrepareNorthbayFirstSaveCommandKeys98(source.Commands, savedCommands.Properties, world.DriverCommandAssets);",
     "        var keys = PrepareNorthbayFirstSaveCommandKeys98(source.Commands, savedCommands.Properties, world.DriverCommandAssets);\n"
     "        PrepareNorthbayFirstSavePortal98(source, world);")
edit(owner,
     "        world.DriverCommandAssets.Restore(keys);",
     "        BindNorthbayFirstSavePortal98();\n        world.DriverCommandAssets.Restore(keys);")
