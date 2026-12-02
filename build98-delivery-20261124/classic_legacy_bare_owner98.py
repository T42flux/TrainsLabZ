"""Bind a canonical legacy bare author:content spelling only to its exact containing owner."""

owner = "ClassicSourceGroundTextureInput98.cs"
edit(owner, '''    private static readonly Regex UnknownArchive''',
     '''    private static readonly Regex BareOwnerKey = new(@"\\A(?:0|-?[1-9][0-9]{0,7}):(?:0|[1-9][0-9]{0,9})\\z",
        RegexOptions.CultureInvariant);
    private static readonly Regex UnknownArchive''')
edit(owner, '''        if (value is not int content) return Kuid(value);
        if (content < 0 || container is not { } key || key.Content != (uint)content)''',
     '''        if (value is string bare && BareOwnerKey.IsMatch(bare))
        {
            var declared = Kuid("kuid:" + bare);
            if (container is not { } owner || NormalizeKey(owner) != declared)
                throw new InvalidDataException("Classic bare asset identity requires its exact containing KUID.");
            return declared;
        }
        if (value is not int content) return Kuid(value);
        if (content < 0 || container is not { } key || key.Content != (uint)content)''')
