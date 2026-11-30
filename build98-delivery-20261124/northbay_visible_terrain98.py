"""Keep the exact Northbay terrain underneath everything visible after a camera move."""

edit("Renderer.TerrainBoards97f1.cs",
    '''        var (nearest, nextNearest) = FindTerrainUploadCandidates98(boards, frustum);
        TerrainBoards97f1.Board? first = null, second = null;''',
    '''        // Northbay's shoreline spans several baseboards in one view. Retain the
        // existing off-screen warm-up budget and upload the visible blocks' owners
        // before drawing them so an exposed baseboard never becomes sky.
        bool requireVisibleCoverage = scene.Assets.MapId == NorthbayFreeDrive98.MapId;
        var (nearest, nextNearest) = requireVisibleCoverage ? default : FindTerrainUploadCandidates98(boards, frustum);
        TerrainBoards97f1.Board? first = null, second = null;''')

edit("Renderer.TerrainBoards97f1.cs",
    '''                        if (!ReferenceEquals(board,nearest) && !ReferenceEquals(board,nextNearest))''',
    '''                        if (!requireVisibleCoverage && !ReferenceEquals(board, nearest) && !ReferenceEquals(board, nextNearest))''')
