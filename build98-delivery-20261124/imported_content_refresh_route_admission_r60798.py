"""Refresh an open Imported Content page when pending route publication commits."""

edit('TrainzLabWindow.ImportedContent98.cs', r'''    private Task<ImportedContentInventory98>? _importedRead98;
    private Task<string>? _importedRemoval98;''',
    r'''    private Task<ImportedContentInventory98>? _importedRead98;
    private bool _importedReadStale98;
    private Task<string>? _importedRemoval98;''')

edit('TrainzLabWindow.ImportedContent98.cs', r'''        if (_importedRead98 is not null) return;
        string assets = _options.AssetsDir;''',
    r'''        if (_importedRead98 is not null)
        {
            _importedReadStale98 = true;
            return;
        }
        string assets = _options.AssetsDir;''')

edit('TrainzLabWindow.ImportedContent98.cs', r'''            _importedRead98 = null;
            try
            {
                _importedInventory98 = completed.GetAwaiter().GetResult();
                FilterImportedContent98(resetScroll: false);
            }''',
    r'''            _importedRead98 = null;
            bool repeat = _importedReadStale98;
            _importedReadStale98 = false;
            try
            {
                var inventory = completed.GetAwaiter().GetResult();
                if (!repeat)
                {
                    _importedInventory98 = inventory;
                    FilterImportedContent98(resetScroll: false);
                }
            }''')

edit('TrainzLabWindow.ImportedContent98.cs', r'''                _importedStatus98 = "Could not read imported content. " + error.Message;
            }
        }
        string? path''',
    r'''                _importedStatus98 = "Could not read imported content. " + error.Message;
            }
            if (repeat) RefreshImportedContent98();
        }
        string? path''')

edit('TrainzLabWindow.NewRoute97f1.cs', r'''                if (_shellState is ShellStateKind.Routes or ShellStateKind.MainMenu)
                {
                    if (discovered.Imports.Refused > 0)''',
    r'''                if (discovered.Imports.Installed > 0 && ImportedPageActive98)
                    RefreshImportedContent98();
                if (_shellState is ShellStateKind.Routes or ShellStateKind.MainMenu)
                {
                    if (discovered.Imports.Refused > 0)''')
