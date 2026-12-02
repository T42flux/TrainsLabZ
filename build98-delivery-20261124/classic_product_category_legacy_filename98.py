"""Supplier edits added with wq.py."""

edit('ClassicSourcePassiveVehicles98.cs', r'''        private static readonly HashSet<string> CategoryFields = new(StringComparer.Ordinal);''',
    r'''        private static readonly HashSet<string> CategoryFields = new(StringComparer.Ordinal) { "asset-filename" };''')

edit('ClassicSourcePassiveVehicles98.cs', r'''            SurveyorNativeKuid? category = null;
            if (kind == "product")''',
    r'''            // Legacy stock Product categories carry this name in config without supplying a file member.
            if (kind == "product-category" && config.TryGetValue("asset-filename", out var filename) &&
                (filename is not string text || string.IsNullOrWhiteSpace(text) || text.Any(char.IsControl)))
                throw new InvalidDataException($"Raw Classic product-category {key} has invalid asset-filename text.");

            SurveyorNativeKuid? category = null;
            if (kind == "product")''')
