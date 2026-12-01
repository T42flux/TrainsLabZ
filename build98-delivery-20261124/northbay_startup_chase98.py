"""Clear close scenery once when Northbay Free Drive first selects Chase."""

add("NorthbayStartupChase98.cs")
edit("NorthbayFreeDrive98.cs",
     '''                TeleportToConsist();
                SelectDriverCamera("Chase view");''',
     '''                TeleportToConsist();
                SelectDriverCamera("Chase view");
                FrameNorthbayStartupChase98();''')
