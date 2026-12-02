using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private static readonly string[] ImportedSections98 =
        ["All", "Locomotives", "Trains", "Objects", "Splines", "Routes", "Sessions", "Assets"];
    private const float ImportedNameIndent98 = 53;
    private const float ImportedDetailsWidth98 = 36;
    private const string ImportedDetailsPrefix98 = "details-";
    private readonly NativeSettingsEditor _importedSearch98 = new(false, 256);
    private Task<ImportedContentInventory98>? _importedRead98;
    private bool _importedReadStale98;
    private Task<string>? _importedRemoval98;
    private Task<string?>? _importedWindowsImport98;
    private ImportedContentInventory98? _importedInventory98;
    private IReadOnlyList<ImportedContentRow98> _importedRows98 = [];
    private ImportedContentRow98? _importedSelected98;
    private string _importedSection98 = "All";
    private ImportedContentRow98? _importedRailyardRequest98;
    private string? _importedStatus98;
    private enum ImportedSort98 { Name, Author, Date }
    private ImportedSort98 _importedSort98 = ImportedSort98.Date;
    private bool _importedSearchFocus98, _importedDescending98 = true;
    private int _importedScroll98, _importedDependencyScroll98;
    private int _importedDragPane98, _importedDragStart98;
    private bool _importedDragMoved98;
    private Vector2 _importedDragPoint98;
    private UiImage? _importedPreview98;
    private string? _importedPreviewPath98;
    private bool ImportedPageActive98 => _shellState == ShellStateKind.MainMenu &&
        _browserExtraContent78 && !_localPlayerPage93;
    private bool ImportedContentOwnsText98 => ImportedPageActive98 && _importedSearchFocus98 &&
        !_browserPopup && !_shellSettingsOpen && !_sourceHelpOpen78;

    private void RefreshImportedContent98()
    {
        if (_importedRead98 is not null)
        {
            _importedReadStale98 = true;
            return;
        }
        string assets = _options.AssetsDir;
        string? state = _options.StateDir;
        _importedStatus98 = null;
        _importedRead98 = Task.Run(() => ImportedContentInventory98.Read(assets, state));
    }

    private void UpdateImportedContent98()
    {
        if (_importedWindowsImport98 is { IsCompleted: true } import)
        {
            _importedWindowsImport98 = null;
            try
            {
                _importedStatus98 = import.GetAwaiter().GetResult() is null
                    ? null : "Queued. Restart TrainzLab to install.";
            }
            catch (Exception error)
            {
                DebugLog.Add(DebugSeverity.Error, "local-asset-import", error.ToString());
                _importedStatus98 = error.Message;
            }
        }
        if (!ImportedPageActive98) return;
        if (_importedRemoval98 is { IsCompleted: true } removal)
        {
            _importedRemoval98 = null;
            _importedStatus98 = removal.GetAwaiter().GetResult();
        }
        if (_importedRead98 is { IsCompleted: true } completed)
        {
            _importedRead98 = null;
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
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or
                InvalidDataException or System.Text.Json.JsonException)
            {
                DebugLog.Add(DebugSeverity.Warning, "imported-content", error.Message);
                _importedStatus98 = "Could not read imported content. " + error.Message;
            }
            if (repeat) RefreshImportedContent98();
        }
        string? path = _importedSelected98?.ThumbnailPath;
        if (path == _importedPreviewPath98) return;
        ReleaseImportedPreview98();
        _importedPreviewPath98 = path;
        if (path is null) return;
        try { _importedPreview98 = _ui!.LoadImportedPreview98(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException)
        { DebugLog.Add(DebugSeverity.Warning, "imported-content-preview", error.Message); }
    }

    private void FilterImportedContent98(bool resetScroll = true)
    {
        string? key = _importedSelected98?.Kuid;
        var rows = _importedInventory98?.Find(_importedSearch98.Text,
            _importedSection98 == "All" ? null : _importedSection98) ?? [];
        var comparer = StringComparer.OrdinalIgnoreCase;
        var ordered = (_importedSort98, _importedDescending98) switch
        {
            (ImportedSort98.Author, false) => rows.OrderBy(row => row.Author, comparer),
            (ImportedSort98.Author, true) => rows.OrderByDescending(row => row.Author, comparer),
            (ImportedSort98.Date, false) => rows.OrderBy(row => row.InstalledUtc),
            (ImportedSort98.Date, true) => rows.OrderByDescending(row => row.InstalledUtc),
            (_, false) => rows.OrderBy(row => row.Name, comparer),
            _ => rows.OrderByDescending(row => row.Name, comparer)
        };
        _importedRows98 = ordered.ThenBy(row => row.Name, comparer).ThenBy(row => row.Kuid, StringComparer.Ordinal).ToArray();
        _importedSelected98 = _importedRows98.FirstOrDefault(row => row.Kuid == key);
        _importedDependencyScroll98 = 0;
        if (resetScroll) _importedScroll98 = 0;
    }

    private void ReleaseImportedPreview98()
    {
        _importedPreview98?.Dispose();
        _importedPreview98 = null;
        _importedPreviewPath98 = null;
    }

    private bool HandleImportedContentText98(string value)
    {
        if (!ImportedContentOwnsText98) return false;
        if (_importedSearch98.InsertText(value)) FilterImportedContent98();
        return true;
    }

    private bool HandleImportedContentKey98(Keys key, bool control, bool shift)
    {
        if (!ImportedContentOwnsText98) return false;
        var mapped = SettingsEditorDesktopKey(key, control, shift);
        if (!mapped.Mapped) return false;
        string previous = _importedSearch98.Text;
        _importedSearch98.ApplySourceKey(mapped.Code, mapped.Flags);
        if (key is Keys.Enter or Keys.KeyPadEnter) _importedSearchFocus98 = false;
        if (_importedSearch98.Text != previous) FilterImportedContent98();
        return true;
    }

    private readonly record struct ImportedRect98(float X, float Y, float W, float H)
    {
        public bool Contains(Vector2 point) => point.X >= X && point.X < X + W &&
            point.Y >= Y && point.Y < Y + H;
    }

    private (float D, float Row, ImportedRect98 Tabs, ImportedRect98 Frame, ImportedRect98 List,
        ImportedRect98 Details, ImportedRect98 Search, ImportedRect98 Footer) ImportedContentGeometry98(float w, float h)
    {
        float d = MathF.Min(2.4f * MobileUiMetricWidth87(w) / 3020f, h / 470f);
        // Give the tabs and footer more space when the display has room for them.
        float room = Math.Clamp((h / d - 470) / 130, 0, 1);
        float frameTop = (102 + 20 * room) * d;
        float frameBottom = h - (69 + 17 * room) * d;
        var frame = new ImportedRect98(18 * d, frameTop, w - 36 * d, frameBottom - frameTop);
        float tabHeight = (32 + 6 * room) * d;
        var tabs = new ImportedRect98(frame.X, frame.Y - tabHeight, frame.W, tabHeight);
        float left = frame.X + 12 * d, right = w - left;
        float split = _importedSelected98 is null ? right : w * .56f;
        float top = frame.Y + 48 * d, height = frameBottom - 5 * d - top;
        var list = new ImportedRect98(left, top, split - left - (_importedSelected98 is null ? 0 : 10 * d), height);
        var details = new ImportedRect98(split + d, top, MathF.Max(0, right - split - d), height);
        float actionWidth = (WindowsLocalKuidPicker98 ? 590 : (LocalKuidImportAvailable98 ? 3 : 2) * 87) * d;
        var search = new ImportedRect98(left, frame.Y + 11 * d, right - left - actionWidth, 29 * d);
        float footerTop = frameBottom + 11 * d;
        var footer = new ImportedRect98(frame.X + 6 * d, footerTop, frame.W - 12 * d,
            MathF.Min(56 * d, h - footerTop - 9 * d));
        return (d, 28 * d, tabs, frame, list, details, search, footer);
    }

    private void LayoutImportedContent98(float w, float h)
    {
        var (d, row, tabs, _, list, details, search, footer) = ImportedContentGeometry98(w, h);
        float sectionWidth = MathF.Min(117 * d, tabs.W / ImportedSections98.Length);
        for (int i = 0; i < ImportedSections98.Length; i++)
        {
            string section = ImportedSections98[i];
            bool selected = section == _importedSection98;
            float tabInset = selected ? 0 : 4 * d;
            Button("section-" + i, section,
                new(tabs.X + i * sectionWidth, tabs.Y + tabInset, sectionWidth - 2 * d, tabs.H - tabInset),
                () => { _importedSection98 = section; FilterImportedContent98(); }, selected: selected);
        }
        Button("search", "", search, () => { _importedSearchFocus98 = true; _importedSearch98.SetCaret(_importedSearch98.ByteLength); });
        float actionLeft = search.X + search.W + 7 * d;
        Button("clear", "Clear", new(actionLeft, search.Y, 80 * d, search.H),
            () => { _importedSearch98.Clear(); FilterImportedContent98(); });
        Button("refresh", "Refresh", new(actionLeft + 87 * d, search.Y, 80 * d, search.H), RefreshImportedContent98,
            enabled: _importedRead98 is null);
        if (WindowsLocalKuidPicker98)
        {
            bool ready = _importedWindowsImport98 is null;
            Button("import", "Import file", new(actionLeft + 174 * d, search.Y, 103 * d, search.H),
                OpenLocalKuidImport98, enabled: ready);
            Button("import-folder", "Import folder", new(actionLeft + 284 * d, search.Y, 113 * d, search.H),
                () => StageWindowsLocalImport98(folder: true), enabled: ready);
            Button("hash-folders", "Hash folders", new(actionLeft + 404 * d, search.Y, 106 * d, search.H),
                () => OpenLocalKuidStorage98(hashes: true));
            Button("inbox", "Inbox", new(actionLeft + 517 * d, search.Y, 66 * d, search.H),
                () => OpenLocalKuidStorage98(hashes: false));
        }
        else if (LocalKuidImportAvailable98)
            Button("import", "Import", new(actionLeft + 174 * d, search.Y, 80 * d, search.H), OpenLocalKuidImport98);

        int visible = ImportedVisibleRows98(list, row);
        int maximum = Math.Max(0, _importedRows98.Count - visible);
        float listWidth = list.W - (maximum > 0 ? 23 * d : 0);
        float dataWidth = listWidth - ImportedDetailsWidth98 * d;
        var (nameWidth, authorWidth) = ImportedColumns98(dataWidth);
        SortButton("sort-name", "Name", ImportedSort98.Name, list.X, nameWidth);
        SortButton("sort-author", "Author", ImportedSort98.Author, list.X + nameWidth, authorWidth);
        SortButton("sort-date", "Installed", ImportedSort98.Date,
            list.X + nameWidth + authorWidth, dataWidth - nameWidth - authorWidth);
        if (_importedSelected98 is not null)
            Button("close-details", "Close", new(details.X + details.W - 69 * d, details.Y + 2 * d, 64 * d, row - 4 * d),
                () => { _importedSelected98 = null; _importedDependencyScroll98 = 0; });
        _importedScroll98 = Math.Clamp(_importedScroll98, 0, maximum);
        for (int i = 0; i < visible && i + _importedScroll98 < _importedRows98.Count; i++)
        {
            var entry = _importedRows98[i + _importedScroll98];
            float top = list.Y + (i + 1) * row;
            bool selected = entry == _importedSelected98;
            Button("row-" + i, "", new(list.X, top, dataWidth, row),
                () => SelectImportedContentRow98(entry.Kuid), selected: selected);
            Button(ImportedDetailsPrefix98 + entry.Kuid, "Show asset details",
                new(list.X + dataWidth, top, ImportedDetailsWidth98 * d, row),
                () => SelectImportedContentRow98(entry.Kuid), selected: selected);
        }
        if (maximum > 0)
            Scrollbar("", ImportedListScroll98(list, row, d), _importedScroll98, maximum,
                change => _importedScroll98 += change);
        int deps = Math.Max(0, (_importedSelected98?.Dependencies.Count ?? 0) - ImportedVisibleDependencies98(details, d));
        _importedDependencyScroll98 = Math.Clamp(_importedDependencyScroll98, 0, deps);
        if (deps > 0)
            Scrollbar("dep-", ImportedDependencyScroll98(details, d), _importedDependencyScroll98, deps,
                change => _importedDependencyScroll98 += change);
        BrowserButton("placeholder93-back", "Back to Menu", "browser_exit.png",
            footer.X, footer.Y, 245 * d, footer.H, CloseExtraContent78);
        if (_importedSelected98 is { RailyardManifestSha256: not null } vehicle)
        {
            Button("railyard", "Open in Railyard",
                new(footer.X + footer.W - 193 * d, footer.Y + (footer.H - 41 * d) / 2, 193 * d, 41 * d),
                () => OpenImportedRailyard98(vehicle));
            if (vehicle.RemovablePreparedTraincar98)
                RemoveButton(() => AssetLoader.QueueAndroidLocalRemovalFromAssets98(_options.AssetsDir, _options.StateDir, vehicle.Kuid), preceding: 201);
        }
        else if (_importedSelected98 is { RuntimeRoute: { } route })
            RemoveButton(() => PreparedRuntimeScenes98.QueueLibraryRemoval98(_options.AssetsDir, _options.StateDir,
                route.Map, route.Digest));
        else if (_importedSelected98 is { Kind: "scenery" or "track" or "trackside" or "groundtexture" or "consist" } portable)
            RemoveButton(() => AssetLoader.QueueAndroidLocalRemovalFromAssets98(_options.AssetsDir, _options.StateDir, portable.Kuid));

        void RemoveButton(Func<string> queue, float preceding = 0) => Button("remove", "Remove on Restart",
            new(footer.X + footer.W - (193 + preceding) * d, footer.Y + (footer.H - 41 * d) / 2, 193 * d, 41 * d),
            () =>
            {
                _importedStatus98 = "Checking whether this asset can be removed...";
                _importedRemoval98 = Task.Run(queue);
            }, enabled: _importedRemoval98 is null);

        void SortButton(string id, string label, ImportedSort98 sort, float x, float width) =>
            Button(id, label, new(x, list.Y, width, row), () => SortImportedContent98(sort),
                selected: _importedSort98 == sort);

        void Scrollbar(string prefix, ImportedRect98 rect, int index, int max, Action<int> scroll)
        {
            float size = rect.W;
            Button(prefix + "up", "", new(rect.X, rect.Y, size, size), () => scroll(-1), index > 0);
            Button(prefix + "down", "", new(rect.X, rect.Y + rect.H - size, size, size), () => scroll(1), index < max);
            Button(prefix + "thumb", "", new(rect.X, ThumbTop98(rect, index, max), size, size), () => { });
        }

        void Button(string id, string label, ImportedRect98 rect, Action action, bool enabled = true, bool selected = false)
        {
            AddControl(new UiControl
            {
                Id = "imported98-" + id, Text = label, X = rect.X, Y = rect.Y, W = rect.W, H = rect.H,
                HitOnly = true, Enabled = enabled, Selected = selected,
                OnClick = () => { _importedSearchFocus98 = false; action(); }
            });
        }
    }

    private void SelectImportedContentRow98(string kuid)
    {
        if (_importedRows98.FirstOrDefault(row => row.Kuid == kuid) is not { } entry) return;
        _importedSelected98 = entry;
        _importedDependencyScroll98 = 0;
    }

    private static (float Name, float Author) ImportedColumns98(float width) => (width * .57f, width * .21f);

    private void SortImportedContent98(ImportedSort98 sort)
    {
        _importedDescending98 = _importedSort98 == sort && !_importedDescending98;
        _importedSort98 = sort;
        FilterImportedContent98();
    }

    private static int ImportedVisibleRows98(ImportedRect98 list, float row) => Math.Max(1, (int)(list.H / row) - 1);
    private static int ImportedVisibleDependencies98(ImportedRect98 details, float d) =>
        Math.Max(1, (int)((details.H / d - 199) / 23));
    private static ImportedRect98 ImportedListScroll98(ImportedRect98 list, float row, float d) =>
        FitImportedScrollbar98(list.X + list.W - d, list.Y + row + 2 * d, 18 * d, list.H - row - 4 * d);
    private static ImportedRect98 ImportedDependencyScroll98(ImportedRect98 details, float d) =>
        FitImportedScrollbar98(details.X + details.W - d, details.Y + 198 * d, 18 * d, details.H - 199 * d);

    private static ImportedRect98 FitImportedScrollbar98(float right, float top, float width, float height)
    {
        float size = MathF.Min(width, height / 4);
        return new(right - size, top, size, height);
    }
    private static float ThumbTop98(ImportedRect98 rect, int index, int max) =>
        rect.Y + rect.W + (rect.H - 3 * rect.W) * index / max;

    private void ImportedContentWheel98(Vector2 position, float delta)
    {
        if (!ImportedPageActive98 || _browserPopup || _shellSettingsOpen || delta == 0) return;
        var (d, row, _, _, list, details, _, _) = ImportedContentGeometry98(ShellUiW, ShellUiH);
        int steps = Math.Sign(delta) * 3;
        if (list.Contains(position) && position.Y >= list.Y + row)
            _importedScroll98 = Math.Clamp(_importedScroll98 - steps, 0,
                Math.Max(0, _importedRows98.Count - ImportedVisibleRows98(list, row)));
        if (details.Contains(position) && position.Y >= details.Y + 198 * d)
            _importedDependencyScroll98 = Math.Clamp(_importedDependencyScroll98 - steps, 0,
                Math.Max(0, (_importedSelected98?.Dependencies.Count ?? 0) - ImportedVisibleDependencies98(details, d)));
    }

    private bool HandleImportedContentPointer98(Vector2 point, UiControl? hit, bool pressed, bool down)
    {
        if (!ImportedPageActive98 || _browserPopup || _shellSettingsOpen || _sourceHelpOpen78 || _pointerRouter.Cancelled)
        {
            _importedDragPane98 = 0;
            return false;
        }
        var (d, row, _, _, list, details, search, _) = ImportedContentGeometry98(ShellUiW, ShellUiH);
        int listMax = Math.Max(0, _importedRows98.Count - ImportedVisibleRows98(list, row));
        int detailMax = Math.Max(0, (_importedSelected98?.Dependencies.Count ?? 0) - ImportedVisibleDependencies98(details, d));
        if (pressed)
        {
            if (!search.Contains(point)) _importedSearchFocus98 = false;
            _importedDragPane98 = hit?.Id switch
            {
                "imported98-thumb" => 3, "imported98-dep-thumb" => 4,
                "imported98-up" or "imported98-down" or "imported98-dep-up" or "imported98-dep-down" => 0,
                _ when list.Contains(point) && point.Y >= list.Y + row => 1,
                _ when detailMax > 0 && details.Contains(point) && point.Y >= details.Y + 198 * d => 2,
                _ => 0
            };
            _importedDragPoint98 = point;
            _importedDragStart98 = _importedDragPane98 is 1 or 3 ? _importedScroll98 : _importedDependencyScroll98;
            _importedDragMoved98 = _importedDragPane98 is 3 or 4;
        }
        if (_importedDragPane98 == 0) return false;
        _importedDragMoved98 |= UiMovementExceedsTapSlop98(point, _importedDragPoint98);
        int pane = _importedDragPane98;
        if (!down) _importedDragPane98 = 0;
        if (!_importedDragMoved98) return false;
        float dy = point.Y - _importedDragPoint98.Y;
        if (pane is 1 or 3)
        {
            var rail = ImportedListScroll98(list, row, d);
            float shift = pane == 1 ? -dy / row : dy * listMax / MathF.Max(1, rail.H - 3 * rail.W);
            _importedScroll98 = Math.Clamp(_importedDragStart98 + (int)MathF.Round(shift), 0, listMax);
        }
        else
        {
            var rail = ImportedDependencyScroll98(details, d);
            float shift = pane == 2 ? -dy / (23 * d) : dy * detailMax / MathF.Max(1, rail.H - 3 * rail.W);
            _importedDependencyScroll98 = Math.Clamp(_importedDragStart98 + (int)MathF.Round(shift), 0, detailMax);
        }
        _uiPressedControl = _uiPressActivatedControl = null;
        _shellClickConsumed = true;
        return true;
    }

    private void DrawImportedContent98(float w, float h, bool interactive)
    {
        var (d, row, tabs, frame, list, details, search, footer) = ImportedContentGeometry98(w, h);
        var ui = _ui!;
        const string title = "IMPORTED CONTENT";
        float titleWidth = ui.AndroidTextWidth(title, d, 0x84u);
        ui.AndroidText((w - titleWidth) / 2, (40 * d + tabs.Y - 28 * d) / 2, title, Vector4.One, d, 1, 1, 0x84u);

        // Build 98: the original Extra Content window pieces and colours (TrainzLabWindow.UiFixBatch98.cs).
        var muted = new Vector4(.80f, .86f, .90f, 1f);
        var line = new Vector4(.58f, .72f, .78f, .32f);
        DrawImportedFrame98(frame.X, frame.Y, frame.W, frame.H,
            tabs.X + ImportedSections98.Length * ImportedSectionWidth98(tabs.W, d), d);
        if (_importedSelected98 is not null)
            ui.Rect(details.X - 5 * d, list.Y, d, list.H, line);

        int visible = ImportedVisibleRows98(list, row);
        int maximum = Math.Max(0, _importedRows98.Count - visible);
        var scrollbarTrack = new Vector4(48 / 255f, 61 / 255f, 67 / 255f, 1);
        if (maximum > 0) DrawTrack(ImportedListScroll98(list, row, d));
        if (_importedSelected98 is { } active && active.Dependencies.Count > ImportedVisibleDependencies98(details, d))
            DrawTrack(ImportedDependencyScroll98(details, d));

        void DrawTrack(ImportedRect98 rect) => ui.Rect(rect.X, rect.Y, rect.W, rect.H, scrollbarTrack);
        foreach (var control in _shellControls.Where(control => control.Id.StartsWith("imported98-", StringComparison.Ordinal)))
        {
            string id = control.Id["imported98-".Length..];
            if (id == "search" || id.StartsWith("row-", StringComparison.Ordinal) ||
                id.StartsWith(ImportedDetailsPrefix98, StringComparison.Ordinal)) continue;
            bool down = interactive && control.Enabled && UiDown(control);
            if (id is "thumb" or "dep-thumb")
            {
                DriverImage("hud_native_scrollbar.png", control.X, control.Y, control.W, control.H);
                continue;
            }
            if (id is "up" or "down" or "dep-up" or "dep-down")
            {
                string direction = id.EndsWith("up", StringComparison.Ordinal) ? "up" : "down";
                DriverImage("hud_native_arrow" + direction + (down ? "_on.png" : "_off.png"),
                    control.X, control.Y, control.W, control.H);
                continue;
            }
            float ty = control.Y + (control.H - 17 * d) / 2;
            if (id.StartsWith("sort-", StringComparison.Ordinal))
            {
                if (down) ui.Rect(control.X, control.Y, control.W, control.H, line);
                float labelLeft = control.X + (id == "sort-name" ? ImportedNameIndent98 : 8) * d;
                ui.AndroidText(labelLeft, ty, control.Text, control.Selected ? Vector4.One : muted, d);
                float arrowX = labelLeft + ui.AndroidTextWidth(control.Text, d) + 6 * d;
                bool hovering = interactive && UiHover(control);
                bool descending = control.Selected && _importedDescending98;
                string direction = descending ? "desc" : "asc";
                string state = hovering ? "over" : control.Selected ? "on" : "off";
                string sprite = $"hud_imported98_sort-{direction}-{state}.png";
                DriverImage(sprite, arrowX, control.Y + (control.H - 14 * d) / 2, 21 * d, 14 * d);
                RecordUiButtonPaint(control, UiButtonFeedback(control), sprite);
                continue;
            }
            if (id.StartsWith("section-", StringComparison.Ordinal))
            {
                bool hover = interactive && UiHover(control);
                int section98 = int.Parse(id.AsSpan("section-".Length), System.Globalization.CultureInfo.InvariantCulture);
                DrawImportedTab98(section98, control.Selected, hover || down, tabs.X, tabs.Y, tabs.W, frame.Y, d);
                ui.AndroidText(control.X + 12 * d, ty, control.Text, control.Selected || hover ? Vector4.One : muted, d);
                continue;
            }
            var color = down ? new Vector4(.16f, .30f, .40f, 1f) : new Vector4(.22f, .33f, .42f, .83f);
            ui.Rect(control.X, control.Y, control.W, control.H, color);
            ui.Rect(control.X, control.Y, control.W, d, line);
            float textWidth = ui.AndroidTextWidth(control.Text, d);
            ui.AndroidText(control.X + (control.W - textWidth) / 2, ty, control.Text,
                control.Enabled ? Vector4.One : muted, d);
        }
        NativeWell(search.X, search.Y, search.W, search.H, d);
        string searchText = _importedSearch98.Text;
        bool focus = interactive && ImportedContentOwnsText98;
        float caret = ui.AndroidTextWidth(_importedSearch98.PrefixAt(_importedSearch98.Cursor), d);
        float offset = focus ? MathF.Max(0, caret - search.W + 24 * d) : 0;
        ui.BeginClip(search.X + 8 * d, search.Y, search.W - 16 * d, search.H);
        float left = search.X + 8 * d - offset, y = search.Y + 8 * d;
        if (focus && _importedSearch98.HasSelection)
        {
            float start = ui.AndroidTextWidth(_importedSearch98.PrefixAt(_importedSearch98.SelectionStart), d);
            float end = ui.AndroidTextWidth(_importedSearch98.PrefixAt(_importedSearch98.SelectionEnd), d);
            ui.Rect(left + start, y, end - start, 18 * d, new(.22f, .50f, .65f, 1));
        }
        ui.AndroidText(left, y, searchText.Length == 0 && !focus ? "Search name or KUID" : searchText,
            searchText.Length == 0 ? new(.71f, .77f, .80f, 1) : Vector4.One, d);
        if (focus && !_importedSearch98.HasSelection && NativeSettingsEditor.CaretVisible((float)_shellWall.Elapsed.TotalSeconds))
            ui.Rect(left + caret, y, 1.5f * d, 18 * d, Vector4.One);
        ui.EndClip();

        float listWidth = list.W - (maximum > 0 ? 23 * d : 0);
        float dataWidth = listWidth - ImportedDetailsWidth98 * d;
        var (nameWidth, authorWidth) = ImportedColumns98(dataWidth);
        for (int i = 0; i < visible && i + _importedScroll98 < _importedRows98.Count; i++)
        {
            var entry = _importedRows98[i + _importedScroll98];
            float top = list.Y + (i + 1) * row;
            ui.Rect(list.X, top, listWidth, row,
                entry == _importedSelected98 ? ImportedSelectedRow98 : ImportedStripe98(i + _importedScroll98));
            DrawImportedRowBadges98(entry, list.X + 5 * d, top + (row - 22 * d) / 2, d);
            float nameLeft = list.X + ImportedNameIndent98 * d;
            ui.BeginClip(nameLeft, top, nameWidth - (ImportedNameIndent98 + 4) * d, row);
            ui.AndroidText(nameLeft, top + 7 * d, entry.Name, Vector4.One, d);
            ui.EndClip();
            float authorLeft = list.X + nameWidth + 8 * d;
            ui.BeginClip(authorLeft, top, authorWidth - 12 * d, row);
            ui.AndroidText(authorLeft, top + 7 * d, entry.Author, muted, d);
            ui.EndClip();
            float dateLeft = authorLeft + authorWidth;
            ui.BeginClip(dateLeft, top, dataWidth - nameWidth - authorWidth - 8 * d, row);
            ui.AndroidText(dateLeft, top + 7 * d,
                entry.PreparedMap ? "Prepared" :
                    entry.InstalledUtc.ToLocalTime().ToString("dd/MM/yy HH:mm", System.Globalization.CultureInfo.InvariantCulture), muted, d);
            ui.EndClip();

            float actionLeft = list.X + dataWidth, actionWidth = ImportedDetailsWidth98 * d;
            string actionId = "imported98-" + ImportedDetailsPrefix98 + entry.Kuid;
            var action = interactive ? _shellControls.FirstOrDefault(control => control.Id == actionId) : null;
            bool hover = action is not null && UiHover(action);
            bool pressed = action is not null && UiDown(action);
            if (hover || pressed)
                ui.Rect(actionLeft, top, actionWidth, row, new(.57f, .77f, .84f, pressed ? .28f : .14f));
            float size = 25 * d;
            string sprite = hover || pressed ? "hud_imported98_details-over.png" : "hud_imported98_details.png";
            DriverImage(sprite, actionLeft + (actionWidth - size) / 2, top + (row - size) / 2, size, size);
        }
        if (_importedRows98.Count == 0)
        {
            string empty = _importedRead98 is not null ? "Reading imported content..." :
                _importedInventory98?.Rows.Count == 0 ? "No imported content installed." : "No items match this search.";
            ui.AndroidText(list.X + 8 * d, list.Y + row + 16 * d, empty, muted, d);
        }
        string summary = _importedStatus98 ?? (_importedRows98.Count == 1 ? "1 item" : $"{_importedRows98.Count} items");
        float summaryLeft = footer.X + 260 * d;
        ui.BeginClip(summaryLeft, footer.Y, MathF.Max(0, footer.W - 469 * d), footer.H);
        ui.AndroidText(summaryLeft, footer.Y + (footer.H - 17 * d) / 2, summary,
            _importedStatus98 is null ? Vector4.One : ShellAmber, d);
        ui.EndClip();
        if (_importedSelected98 is { } selected)
        {
            ui.AndroidText(details.X + 8 * d, details.Y + 6 * d, "Asset details", Vector4.One, d);
            DrawImportedContentDetails98(selected, details, d);
        }
    }

    private void DrawImportedRowBadges98(ImportedContentRow98 row, float x, float y, float d)
    {
        string kind = row.Section switch
        {
            "Routes" => "hud_imported98_route.png",
            "Sessions" => "hud_imported98_session.png",
            _ => "hud_imported98_category_" +
                (row.CategoryArt ?? ImportedContentInventory98.CategoryArt98(row.Kind, null, null)) + ".png"
        };
        string source = row.DownloadStationId is null ? "local" : "dls";
        DriverImage(kind, x, y, 22 * d, 22 * d);
        DriverImage($"hud_imported98_{source}.png", x + 24 * d, y, 22 * d, 22 * d);
    }

    private void DrawImportedContentDetails98(ImportedContentRow98 selected, ImportedRect98 panel, float d)
    {
        var ui = _ui!;
        float left = panel.X + 8 * d, top = panel.Y + 43 * d, width = panel.W - 16 * d;
        float previewWidth = _importedPreview98 is null ? 0 : MathF.Min(panel.W * .38f, 148 * d);
        float textWidth = width - previewWidth - (previewWidth > 0 ? 12 * d : 0);
        ui.BeginClip(left, top, textWidth, 115 * d);
        ui.AndroidText(left, top, selected.Name, Vector4.One, d);
        ui.AndroidText(left, top + 23 * d, selected.Kuid, new(.78f, .87f, .91f, 1), d);
        ui.AndroidText(left, top + 46 * d, selected.Section + "   " + FormatImportedSize98(selected.SizeBytes), Vector4.One, d);
        float descriptionTop = top + 69 * d;
        foreach (string line in WrapImportedDescription98(selected.Description, textWidth, d).Take(2))
        {
            ui.AndroidText(left, descriptionTop, line, new(.78f, .87f, .91f, 1), d);
            descriptionTop += 21 * d;
        }
        ui.EndClip();
        if (_importedPreview98 is { } image)
        {
            float scale = MathF.Min(previewWidth / image.Width, 102 * d / image.Height);
            ui.Image(image, left + width - previewWidth + (previewWidth - image.Width * scale) / 2, top,
                image.Width * scale, image.Height * scale, Vector4.One);
        }
        int missing = selected.Dependencies.Count(dep => dep.Status == ImportedContentDependencyStatus98.Missing);
        ui.Rect(left, panel.Y + 174 * d, width, d, new(.58f, .72f, .78f, .32f));
        float depTop = panel.Y + 199 * d;
        ui.AndroidText(left, panel.Y + 156 * d, $"Dependencies ({selected.Dependencies.Count})", Vector4.One, d);
        if (missing != 0)
        {
            string count = $"{missing} missing";
            ui.AndroidText(left + width - ui.AndroidTextWidth(count, d), panel.Y + 156 * d,
                count, new(1f, .39f, .38f, 1f), d);
        }
        int visible = ImportedVisibleDependencies98(panel, d);
        int first = Math.Clamp(_importedDependencyScroll98, 0, Math.Max(0, selected.Dependencies.Count - visible));
        float depWidth = width - (selected.Dependencies.Count > visible ? 23 * d : 0);
        ui.BeginClip(left, panel.Y + 180 * d, depWidth, MathF.Max(0, panel.H - 180 * d));
        float statusX = left + .66f * depWidth;
        if (selected.Dependencies.Count > 0)
        {
            ui.AndroidText(left, panel.Y + 180 * d, "KUID", new(.78f, .87f, .91f, 1), d);
            ui.AndroidText(statusX, panel.Y + 180 * d, "Status", new(.78f, .87f, .91f, 1), d);
        }
        for (int i = 0; i < visible && i + first < selected.Dependencies.Count; i++)
        {
            var dep = selected.Dependencies[i + first];
            float y = depTop + 23 * i * d;
            var ink = dep.Status == ImportedContentDependencyStatus98.Missing ? new(1f, .39f, .38f, 1f) : Vector4.One;
            ui.AndroidText(left, y, dep.Kuid, ink, d);
            ui.AndroidText(statusX, y, dep.Status == ImportedContentDependencyStatus98.BuiltIn ? "Built-in" : dep.Status.ToString(), ink, d);
        }
        ui.EndClip();
    }

    private static string FormatImportedSize98(long bytes) => bytes >= 1024 * 1024 ?
        $"{bytes / (1024d * 1024d):0.0} MiB" : bytes >= 1024 ? $"{bytes / 1024d:0.0} KiB" : $"{bytes} B";

    private IEnumerable<string> WrapImportedDescription98(string description, float width, float d)
    {
        string line = "";
        foreach (string word in description.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            string next = line.Length == 0 ? word : line + " " + word;
            if (line.Length != 0 && _ui!.AndroidTextWidth(next, d) > width)
            {
                yield return line;
                line = word;
            }
            else line = next;
        }
        if (line.Length != 0) yield return line;
    }

    private void OpenImportedRailyard98(ImportedContentRow98 row)
    {
        _importedRailyardRequest98 = row;
        ReleaseImportedPreview98();
        OpenRailyard();
        if (_shellState != ShellStateKind.Railyard) _importedRailyardRequest98 = null;
    }

    private RailyardEntry ExactImportedRailyardEntry98(RailyardCatalog catalog)
    {
        var request = _importedRailyardRequest98!;
        var matches = catalog.PreparedVehicles98.Where(vehicle => vehicle.Resource.ToString() == request.Kuid &&
            vehicle.ManifestSha256 == request.RailyardManifestSha256).ToArray();
        if (matches.Length != 1)
            throw new InvalidDataException("The selected installed revision changed. Refresh Imported Content and try again.");
        return catalog.Entries.Single(entry => entry.Kuid == matches[0].Template.Kuid);
    }

    private void ReturnFromImportedRailyard98(string? issue = null)
    {
        _importedRailyardRequest98 = null;
        SetShellState(ShellStateKind.MainMenu, "close-imported-railyard");
        _browserExtraContent78 = true;
        _localPlayerPage93 = false;
        _importedStatus98 = issue;
    }
}
