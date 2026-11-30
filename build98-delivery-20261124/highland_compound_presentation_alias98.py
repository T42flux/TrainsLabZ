"""Use the exact installed Highland source KIN and sound catalogues."""

edit("HighlandCompoundDriver98.cs",
    'f826d1939c42bfe44925692eb4147d91458478c9960091ce3073da8383f3ebc6',
    '827172e6977c7b4c43e3e12f311fffaea1c7a28d509dd6c220e875189925c639')
edit("HighlandCompoundDriver98.cs",
    'c5d37a1c08c34cc1a3c209fd4869cf1f7e2f8212e844d79ffc3bb28e03660897',
    '54fd3bb93d7c0cb4061a6bebb9dcdf74e9e1509d09501f1a5a56ee3a9c7a6655')

edit("NativeIndustrySource83.cs",
    '''        internal string? HighlandRuntimeUnavailable98 {get;init;}''',
    '''        internal string? HighlandRuntimeUnavailable98 {get;init;}
        internal string? HighlandPresentationKuid98 {get;init;}''')
edit("NativeIndustrySource83.cs",
    '''                HighlandRuntimeUnavailable98=mapId==HighlandCompoundDriver98.Map?row.GetProperty("runtimeUnavailable98").GetString():null''',
    '''                HighlandRuntimeUnavailable98=mapId==HighlandCompoundDriver98.Map?row.GetProperty("runtimeUnavailable98").GetString():null,
                HighlandPresentationKuid98=mapId==HighlandCompoundDriver98.Map?row.GetProperty("presentationKuid98").GetString():null''')

edit("IndustryAnimationClock922.cs",
    '''Animations=new(assetsDirectory,source.Kuid);''',
    '''Animations=new(assetsDirectory,source.HighlandPresentationKuid98??source.Kuid);''')
edit("TrainzLabWindow.Industries922.cs",
    '''        var bindings=soundCatalogue.GetProperty(source.Kuid).GetProperty("bindings");''',
    '''        var bindings=soundCatalogue.GetProperty(source.HighlandPresentationKuid98??source.Kuid).GetProperty("bindings");''')
