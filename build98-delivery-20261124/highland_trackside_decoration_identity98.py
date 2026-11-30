"""Bind the saved 2Ost decoration to its original MOTrackside class."""

edit("NativeMapObjectIdentityMap.cs",
    '''        "trackside" => "MOTrackside",''',
    '''        "trackside" or "decoration" => "MOTrackside",''')
