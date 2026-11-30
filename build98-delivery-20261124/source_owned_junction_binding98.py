"""Bind original source-owned junctions by their saved knot and incident edges."""

add("NativeJunctionController.SourceRailTopology98.cs")
edit("NativeJunctionController.cs",
     '''        if(TryMapNativeCompletion93(track))return;''',
     '''        if (TryMapNativeCompletion93(track) || TryMapSourceRailTopology98(track)) return;''')
