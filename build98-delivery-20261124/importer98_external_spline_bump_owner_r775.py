"""Supplier edits added with wq.py."""

edit('ExternalSplineLodDraw98.cs', r'''internal ExternalSplineLodDraw98(IEnumerable<ExternalSplineLodModule98> modules, StockBumpMaterials98 sourceBump)''',
    r'''internal ExternalSplineLodDraw98(IEnumerable<ExternalSplineLodModule98> modules, StockBumpMaterials98? sourceBump)''')

edit('ExternalSplineLodDraw98.cs', r'''                        StockBump98 = bump is not null && normalPath is not null ?
                            sourceBump.ResolveExternalSpline98(TextureFor(normalPath), bump.Terms) : null };''',
    r'''                        StockBump98 = bump is not null && normalPath is not null
                            ? (sourceBump ?? throw new InvalidDataException("Missing original spline bump lookup."))
                                .ResolveExternalSpline98(TextureFor(normalPath), bump.Terms)
                            : null };''')

edit('ExternalSplineLodDraw98.cs', r'''        => new(modules, _stockBump98 ?? throw new InvalidDataException("Missing original spline bump lookup."));''',
    r'''        => new(modules, _stockBump98);''')
