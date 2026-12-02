"""Keep supported destinations usable when a route contains an unbound industry."""

edit("IndustryPolicies922.cs",
    """    internal static IndustryDestination922[] Destinations(string cls)=>cls switch""",
    """    internal static IndustryDestination922[] Destinations(string cls) => DestinationsOrNull(cls) ??
        throw new InvalidDataException("No original industry destination policy for " + cls);

    internal static IndustryDestination922[]? DestinationsOrNull(string cls) => cls switch""")
edit("IndustryPolicies922.cs",
    """        _=>throw new InvalidDataException("No original industry destination policy for "+cls)""",
    """        _ => null""")

edit("GslHost.IndustryMenus99.cs",
    """            var names=IndustryDriverDestinations99(owner);
            if(names.Length==0)""",
    """            var destinations = IndustryDestinationPolicies99(owner);
            if (destinations is null && owner.RuntimeUnavailable98 is not null)
            {
                rows.Add(new(owner.Name, new { label = owner.Name, available = false }));
                continue;
            }
            var names = destinations is null
                ? IndustryDriverDestinations99(owner.ClassName, owner.HasTrack, owner.Config)
                : BindIndustryDestinations99(owner.HasTrack, owner.Config, destinations);
            if(names.Length==0)""")
edit("GslHost.IndustryMenus99.cs",
    """    private static (string Label,string Track)[] IndustryDriverDestinations99(NativeIndustrySource83.Industry owner)
        => owner.NorthbayLogDeck98
            ? BindIndustryDestinations99(owner.HasTrack,owner.Config,[new("log_pickup",NorthbayLogDeck98.Track)])
            : IndustryDriverDestinations99(owner.ClassName,owner.HasTrack,owner.Config);

""", """    private static IndustryDestination922[]? IndustryDestinationPolicies99(NativeIndustrySource83.Industry owner)
        => owner.NorthbayLogDeck98 ? [new("log_pickup", NorthbayLogDeck98.Track)]
            : IndustryPolicies922.DestinationsOrNull(owner.ClassName);

    private static (string Label,string Track)[] IndustryDriverDestinations99(NativeIndustrySource83.Industry owner)
        => BindIndustryDestinations99(owner.HasTrack, owner.Config, IndustryDestinationPolicies99(owner) ??
            throw new InvalidDataException("No original industry destination policy for " + owner.ClassName));

""")

edit("GslHost.InProcessDriverMenu83.cs",
    """            row.TryGetProperty("items",out children)?children.EnumerateArray().Select(c=>ReadInProcessProvidedMenu83(c,kuid)).ToArray():null);""",
    """            row.TryGetProperty("items",out children)?children.EnumerateArray().Select(c=>ReadInProcessProvidedMenu83(c,kuid)).ToArray():null,
            Available: !row.TryGetProperty("available",out var available) || available.GetBoolean());""")
