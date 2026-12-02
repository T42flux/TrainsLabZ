"""Allow an imported consist preset to be removed and reinstalled through the existing indexed store."""

edit('AndroidLocalContentRestart98.cs', r'''        if (kind is not ("scenery" or "track" or "groundtexture"))
            throw new InvalidDataException("This asset kind does not use the portable scenery, spline or paint store.");''',
    r'''        if (kind is not ("scenery" or "track" or "groundtexture" or "consist"))
            throw new InvalidDataException("This asset kind does not use the portable add-on store.");''')

edit('TrainzLabWindow.ImportedContent98.cs', r'''            _importedSelected98 is { Kind: "scenery" or "track" or "groundtexture" } portable)''',
    r'''            _importedSelected98 is { Kind: "scenery" or "track" or "groundtexture" or "consist" } portable)''')
