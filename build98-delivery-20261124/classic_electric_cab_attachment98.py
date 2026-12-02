"""Retain the original cab control attachment translation in renderer axes."""

edit("PreparedElectricCabControls98.cs",
    '''                local = VehicleBoneCatalogue.ToRenderMatrix(new Vector3(frame.Position[0], frame.Position[1],
                    frame.Position[2]), frame.Orientation);''',
    '''                // ClassicStaticIm98 supplies the attachment position in renderer axes.
                local = VehicleBoneCatalogue.ToRenderMatrix(Vector3.Zero, frame.Orientation);
                local.Row3 = new Vector4(frame.Position[0], frame.Position[1], frame.Position[2], 1f);''')
