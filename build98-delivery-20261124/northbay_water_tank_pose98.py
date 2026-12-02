"""Keep the authored Northbay water tank yaw in radians through presentation."""

edit("AssetLoader.NorthbayWaterFilling98.cs",
     '''                    MeshId = first + part, Position = new(p.X, p.Z, -p.Y), YawDeg = (float)owner.Rotation,''',
     '''                    MeshId = first + part, Position = new(p.X, p.Z, -p.Y),
                    YawDeg = MathHelper.RadiansToDegrees((float)owner.Rotation),''')

edit("NorthbayWaterFilling98.cs",
     '''            float yaw = MathHelper.DegreesToRadians((float)owner.Rotation);''',
     '''            float yaw = (float)owner.Rotation;''')
