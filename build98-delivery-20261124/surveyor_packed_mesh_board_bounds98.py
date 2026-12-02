"""Preserve existing baseboard coverage checks for losslessly packed spline meshes."""

edit("SurveyorEditorSession.cs",
    """    foreach (var mesh in track.Meshes)
    {
        if (mesh.Vertices.Length == 0) continue;""",
    """    foreach (var mesh in track.Meshes)
    {
        if (mesh.Packed97f11 is { } packed)
        {
            var minimum = packed.WorldMin922;
            var maximum = packed.WorldMax922;
            if (west <= maximum.X && east >= minimum.X && south <= -minimum.Z && north >= -maximum.Z) return true;
            continue;
        }
        if (mesh.Vertices.Length == 0) continue;""")
