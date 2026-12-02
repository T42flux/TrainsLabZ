"""Supplier edits added with wq.py."""

edit('NativeRouteIdentityFloor922.cs', r'''        if (count == 0 || count != names.Records.Count)''',
    r'''        bool verifiedEmpty = count == 0 && assets.ClassicFreeDrive98 is not null &&
            names.SourceHashes.ContainsKey("external-map-names.json");
        if (count != names.Records.Count || (count == 0 && !verifiedEmpty))''')
