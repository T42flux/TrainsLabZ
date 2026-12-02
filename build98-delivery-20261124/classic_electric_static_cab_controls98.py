"""Bind the source-defined empty control inventory of a Classic electric cab."""

edit("PreparedElectricCabControls98.cs",
    '''        if (!prepared) return null;

        var frames = new List<ClassicStaticIm98.Attachment>();''',
    '''        // A verified default-only table still owns its cab and an empty set of controls.
        var frames = new List<ClassicStaticIm98.Attachment>();''')

edit("PreparedElectricCabControls98.cs",
    '''        if (sourceSlots.Length != slots.GetArrayLength())''',
    '''        if (prepared && sourceSlots.Length != slots.GetArrayLength())''')
