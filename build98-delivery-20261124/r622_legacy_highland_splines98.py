"""Supplier edits added with wq.py."""

edit('AssetLoader.HighlandSplineAdmission98.cs', r'''        const string graph = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50";
        if (!map.TryGetProperty("sourceRoute", out var source) || source.ValueKind != JsonValueKind.Object ||
            !source.TryGetProperty("kuid", out var kuid) || kuid.GetString() != HighlandSplineRenderSpans98.RouteKuid)
            return null;''',
    r'''        if (!map.TryGetProperty("sourceRoute", out var source) || source.ValueKind != JsonValueKind.Object ||
            !source.TryGetProperty("kuid", out var kuid))
            return null;
        string? graph = kuid.GetString() switch
        {
            HighlandSplineRenderSpans98.RouteKuid => "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50",
            "946830:100004:0" => "2c81a7fbb73d006ba26aef959aff3d31da3e5a78cea70c364b88e44270db8ca8",
            _ => null
        };
        if (graph is null) return null;''')
