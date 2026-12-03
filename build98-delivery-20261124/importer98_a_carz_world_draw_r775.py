"""Submit the shared moving Carz pose and linked art through the live world renderer."""

add("ClassicCarzWorldDraw98.cs")

edit("TrainzLabWindow.cs", '''        NativeNormalReadback.SetViewProjection97f10(camera929.ViewMatrix * camera929.ProjectionMatrix(aspect)); // build97-fix10: off-view cars
        void DrawScene929()
''', '''        NativeNormalReadback.SetViewProjection97f10(camera929.ViewMatrix * camera929.ProjectionMatrix(aspect)); // build97-fix10: off-view cars
        // Road traffic is published on this thread after the overlapped world step.
        renderer929.PrepareClassicCarzDraws98(_nativeSession is { Suspended: false } traffic
            ? traffic.RoadTrafficFrame98 : null, _environment.TimeOfDayHours, _clock);
        void DrawScene929()
''')

edit("Renderer.cs", '''            DrawScenery(scene, frustum, debugFlat, blended: false);
            DrawScenery(scene, frustum, debugFlat, blended: true);
''', '''            DrawScenery(scene, frustum, debugFlat, blended: false);
            DrawScenery(scene, frustum, debugFlat, blended: true);
            DrawClassicCarz98(scene, camera, frustum, debugFlat);
''')

edit("Scene.cs", '''        foreach (Mesh mesh in _consistMeshes.Values)
            mesh.Dispose();
''', '''        foreach (Mesh mesh in _consistMeshes.Values)
            mesh.Dispose();
        DisposeClassicCarzSurfaces98();
''')
