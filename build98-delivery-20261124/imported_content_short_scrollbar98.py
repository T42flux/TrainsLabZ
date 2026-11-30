"""Fit imported-content arrow and thumb targets inside short scroll tracks."""

edit("TrainzLabWindow.ImportedContent98.cs",
    '''    private static ImportedRect98 ImportedListScroll98(ImportedRect98 list, float row, float d) =>
        new(list.X + list.W - 19 * d, list.Y + row + 2 * d, 18 * d, list.H - row - 4 * d);
    private static ImportedRect98 ImportedDependencyScroll98(ImportedRect98 details, float d) =>
        new(details.X + details.W - 19 * d, details.Y + 198 * d, 18 * d, details.H - 199 * d);''',
    '''    private static ImportedRect98 ImportedListScroll98(ImportedRect98 list, float row, float d) =>
        FitImportedScrollbar98(list.X + list.W - d, list.Y + row + 2 * d, 18 * d, list.H - row - 4 * d);
    private static ImportedRect98 ImportedDependencyScroll98(ImportedRect98 details, float d) =>
        FitImportedScrollbar98(details.X + details.W - d, details.Y + 198 * d, 18 * d, details.H - 199 * d);

    private static ImportedRect98 FitImportedScrollbar98(float right, float top, float width, float height)
    {
        float size = MathF.Min(width, height / 4);
        return new(right - size, top, size, height);
    }''')
