"""Keep thumbnail selection restricted to authored text consist preview files"""

edit('ImportedContentInventory98.cs', r'''                    string? consistThumbnail = Thumbnail(original, null, consist.ThumbnailPaths);''',
    r'''                    string? consistThumbnail = consist.ThumbnailPaths.Count == 0 ? null :
                        Thumbnail(original, null, consist.ThumbnailPaths);''')
