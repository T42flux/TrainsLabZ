using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class HighlandFreightProductTextures98
{
    internal const string Bank = "freight-product-textures";

    internal static string? ProductFor(string vehicle, string mesh, string? product, uint quantity)
    {
        string? authored = (vehicle, mesh) switch
        {
            ("-25:30", "profile4/-25:30:127/load/*load*27599CF0*woodchips*m.onetex") => "-3:10002",
            ("-25:64", "profile4/-25:64:127/load/coal.m.onetex") => "44179:60013",
            ("44179:60006", "profile4/44179:60006:1/load/*load*49473371*load_map*m.onetex" or
                "profile4/44179:60006:1/load/*load*21ACEDCB*load_map*m.onetex") => "44179:60013",
            _ => null,
        };
        if (authored is null || quantity == 0) return null;
        if (product != authored)
            throw new InvalidDataException("Steaming Chips has no authored product texture for " + vehicle + "/" + product);
        return authored;
    }

    internal static TextureImage Load(string assetsDir, string product)
    {
        // Exact source config, texture and decoded pixel receipts are retained
        // in highland-freight-product-textures-r548.json.
        var (file, size, hash) = product switch
        {
            "-3:10002" => ("woodchips.rgba", 128, "9447eeae06f0a142755d47383a26eeb8fabe82d73a4797439797bba309c6b40a"),
            "44179:60013" => ("coal.rgba", 512, "36d9a4bb63d8f6e99ab4923d3ed1c7f69f9e16ebc3d7b6935a1b743044e5ebbc"),
            _ => throw new InvalidDataException("No authenticated Highland freight product texture: " + product),
        };
        string path = Path.Combine(assetsDir, "maps", HighlandProfile4Placement98.Map, HighlandProfile4Session98.Bank, Bank, file);
        int length = checked(size * size * 4);
        byte[] pixels = PreparedLocalVehicleStore98.Read(path, length, hash);
        if (pixels.Length != length)
            throw new InvalidDataException("Highland freight product pixels differ from the original dimensions: " + file);
        return new() { Path = path, Width = size, Height = size, Rgba = pixels };
    }
}

public sealed partial class Scene
{
    private Dictionary<string, Texture>? _highlandFreightTextures98;

    internal Texture? ResolveHighlandFreightTexture98(int consistIndex, ConsistInstance consist, int partIndex, ConsistDraw draw)
    {
        if (Assets.HighlandProfile498 is null || draw.IsBogey ||
            (uint)draw.StockMeshId98 >= (uint)Assets.Meshes.Count) return null;
        int vehicle = consist.VehicleIndexForPart(partIndex);
        if (vehicle < 0 || VehicleAnimationState(consistIndex, vehicle) is not { } model) return null;
        string mesh = Assets.Meshes[draw.StockMeshId98].Name;
        var queue = model.HighlandFreightLoadQueue98(partIndex - consist.VehiclePartStarts[vehicle]);
        if (queue is null || HighlandFreightProductTextures98.ProductFor(
                model.Definition.Kuid, mesh, queue.ProductKuid, queue.Quantity) is not { } product) return null;
        var live = _highlandFreightTextures98 ??= new(StringComparer.Ordinal);
        if (live.TryGetValue(product, out var texture)) return texture;
        texture = new(HighlandFreightProductTextures98.Load(Assets.AssetsDir, product), deferGpuUpload: true);
        _textures.Add(texture);
        live.Add(product, texture);
        return texture;
    }
}
