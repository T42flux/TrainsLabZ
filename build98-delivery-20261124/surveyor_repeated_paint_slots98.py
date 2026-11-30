"""Keep ordered, separately rotated references to the same ground texture."""

edit("SurveyorNativeGround.cs",
    '''        if(layers.Length>3||layers.Select(l=>l.Slot).Distinct().Count()!=layers.Length||layers.Sum(l=>(int)l.Weight)!=255)throw new ArgumentException("Provide up to three unique materials with total weight255.");''',
    '''        if(layers.Length>3||layers.Sum(l=>(int)l.Weight)!=255)throw new ArgumentException("Provide up to three material layers with total weight255.");''')

edit("SurveyorGroundOperations18.cs",
    '''        if(layers.Length is < 1 or > 3||layers.Select(l=>l.Slot).Distinct().Count()!=layers.Length)throw new InvalidDataException("Invalid actual GND material slots.");''',
    '''        if(layers.Length is < 1 or > 3)throw new InvalidDataException("Invalid actual GND material layer count.");''')

edit("SurveyorGroundOperations18.cs",
    '''                    int slot;
                    if (exactBlend)
                    {
                        slot=-1;''',
    '''                    int slot=-1;
                    if (exactBlend)
                    {''')

edit("SurveyorGroundOperations18.cs",
    '''                    }
                    else slot=Array.FindIndex(board.Palette,k=>k is {} key&&key==material.Resource);
                    if(slot<0)''',
    '''                    }
                    if(slot<0)slot=Array.FindIndex(board.Palette,k=>k is {} key&&key==material.Resource);
                    if(slot<0)''')
