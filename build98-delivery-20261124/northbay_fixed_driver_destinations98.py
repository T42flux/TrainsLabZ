"""Use verified Northbay destination callbacks for menu and timetable labels."""

from hashlib import sha256
import json


proof = patch_path.with_name("northbay-driver-destinations-original98.json").read_bytes()
assert sha256(proof).hexdigest() == "10188e3495d2731ed90cd8eb2048c41f99a6bfd33f9184c40f422f6d2289e502"
definitions = json.loads(proof)["assets"]
product_proof = patch_path.with_name("northbay-product-driver-destinations-original98.json").read_bytes()
assert sha256(product_proof).hexdigest() == "e4ff8d0b6d12a5521ea34f4c1b5b11f7c01c8be5bcfb43d92d990239e722c2e0"
for key, owner in json.loads(product_proof)["assets"].items():
    destinations = [{"label": row["label"], "track": row["track"]} for row in owner["actors"][0]["freshEnglishDestinations"]]
    assert all([(row["label"], row["track"]) for row in actor["freshEnglishDestinations"]] ==
               [(row["label"], row["track"]) for row in destinations] for actor in owner["actors"])
    assert key not in definitions
    definitions[key] = {"actors": [actor["recordId"] for actor in owner["actors"]],
                        "configSha256": owner["configSha256"], "destinations": destinations}
entries = []
for key, owner in definitions.items():
    actors = ", ".join(map(str, owner["actors"]))
    destinations = ", ".join("(" + json.dumps(row["label"]) + ", " + json.dumps(row["track"]) + ")"
                             for row in owner["destinations"])
    entries.append(f"            {json.dumps(key)} => ([{actors}], {json.dumps(owner['configSha256'])}, [{destinations}]),")

edit("NativeIndustrySource83.cs",
    """        internal bool NorthbayLogDeck98 {get;init;}""",
    """        internal bool NorthbayLogDeck98 {get;init;}
        internal (string Label,string Track)[]? NorthbayFixedDestinations98 { get; init; }""")
edit("NativeIndustrySource83.Northbay98.cs",
    """NorthbayWaterProcess98 = water, NorthbayWaterFilling98 = filling, NorthbayLogDeck98 = logDeck""",
    """NorthbayWaterProcess98 = water, NorthbayWaterFilling98 = filling, NorthbayLogDeck98 = logDeck,
            NorthbayFixedDestinations98 = NorthbayFixedDestinations98(candidate, id, asset, tracks)""")
edit("NativeIndustrySource83.Northbay98.cs",
    """    private static Industry ReadNorthbayIndustry98(JsonElement row, JsonElement asset,""",
    """    private static (string Label,string Track)[]? NorthbayFixedDestinations98(string candidate, int actor,
        JsonElement asset, IReadOnlyList<Track922> tracks)
    {
        (int[] Actors, string Config, (string Label,string Track)[] Items)? source = candidate switch
        {
""" + "\n".join(entries) + """
            _ => null,
        };
        if (source is not { } definition) return null;
        if (!definition.Actors.Contains(actor) || asset.GetProperty("sourceSha256").GetString() != definition.Config ||
            definition.Items.Any(item => !tracks.Any(track => track.Name.Equals(item.Track, StringComparison.OrdinalIgnoreCase))))
            throw new InvalidDataException("Northbay driver destination lost its exact authored actor, config or track: " + actor);
        return definition.Items;
    }

    private static Industry ReadNorthbayIndustry98(JsonElement row, JsonElement asset,""")

edit("GslHost.IndustryMenus99.cs",
    """            var destinations = IndustryDestinationPolicies99(owner);
            if (destinations is null && owner.RuntimeUnavailable98 is not null)""",
    """            var names = IndustryDriverDestinations99(owner);
            if (names is null)""")
edit("GslHost.IndustryMenus99.cs",
    """            var names = destinations is null
                ? IndustryDriverDestinations99(owner.ClassName, owner.HasTrack, owner.Config)
                : BindIndustryDestinations99(owner.HasTrack, owner.Config, destinations);
""", "")
edit("GslHost.IndustryMenus99.cs",
    """    private static (string Label,string Track)[] IndustryDriverDestinations99(NativeIndustrySource83.Industry owner)
        => BindIndustryDestinations99(owner.HasTrack, owner.Config, IndustryDestinationPolicies99(owner) ??
            throw new InvalidDataException("No original industry destination policy for " + owner.ClassName));""",
    """    private static (string Label,string Track)[]? IndustryDriverDestinations99(NativeIndustrySource83.Industry owner)
    {
        if (owner.NorthbayFixedDestinations98 is { } fixedSource) return fixedSource;
        var destinations = IndustryDestinationPolicies99(owner);
        if (destinations is not null) return BindIndustryDestinations99(owner.HasTrack, owner.Config, destinations);
        if (owner.RuntimeUnavailable98 is not null) return null;
        throw new InvalidDataException("No original industry destination policy for " + owner.ClassName);
    }""")
edit("GslHost.InProcessTrainSchedule83.cs",
    """        return IndustryDriverDestinations99(industry)
            .FirstOrDefault""",
    """        return IndustryDriverDestinations99(industry)?.FirstOrDefault""")
