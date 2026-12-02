#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.CoreOperations18;

/// <summary>Actual original ground KUID -> loaded texture mapping. Joins every
/// original padded material record to its corresponding exported layer record,
/// checking ordered weights/rotations and global consistency. No texture-name,
/// mesh-name or nearest-colour inference is used.</summary>
public sealed partial class SurveyorGroundTextures18
{
    private readonly SceneAssets _assets;
    private readonly Dictionary<SurveyorNativeKuid,int> _textures=new();
    /// <summary>build97-fix1 blank route: the palette is the textures the ground uses (from every installed ground texture).</summary>
    private GroundData BuildBlank97f1(SurveyorNativeGround current,TerrainData terrain,GroundData original)
    {
        var palette=new List<string>();var materials=new List<int>();var at=new Dictionary<string,int>(StringComparer.Ordinal);
        int Index(SurveyorNativeKuid key)
        {
            string path;int material;
            if(_available97f1!.TryGetValue(key,out var a)){path=a.Texture;material=a.MaterialId;}
            else if(_textures.TryGetValue(key,out int t)){path=original.Palette[t];material=t<original.PaletteMaterials.Length?original.PaletteMaterials[t]:0;}
            else throw new KeyNotFoundException("Ground texture is not installed: "+key);
            if(!at.TryGetValue(path,out int i)){i=palette.Count;palette.Add(path);materials.Add(material);at[path]=i;}return i;
        }
        var layers=new GroundLayer[terrain.VertexCount][];var indices=new ushort[layers.Length];
        foreach(var section in terrain.Sections)
        {
            var keys=current.PaletteAt(section.H,section.V);
            for(int local=0;local<section.VertexCount;local++)
            {
                var mapped=new List<GroundLayer>();
                foreach(var value in current.VertexAt(section.H,section.V,local%73+2,local/73+2).Materials)
                {var key=keys[value.Slot]??throw new InvalidDataException("Current ground material lost its resource key.");mapped.Add(new(){TextureIndex=checked((ushort)Index(key)),Weight=value.Weight,Rotation=value.Rotation});}
                int vertex=section.VertexStart+local;layers[vertex]=mapped.ToArray();indices[vertex]=mapped.Count==0?ushort.MaxValue:mapped.OrderByDescending(m=>m.Weight).First().TextureIndex;
            }
        }
        if(layers.Any(l=>l is null))throw new InvalidDataException("Unowned vertex in current ground material publication.");
        if(palette.Count==0){palette.Add(original.Palette[0]);materials.Add(original.PaletteMaterials.Length>0?original.PaletteMaterials[0]:0);}
        return new(){Palette=palette,PaletteMaterials=materials.ToArray(),Indices=indices,Layers=layers,NoTextureIndex=original.NoTextureIndex};
    }
    public SurveyorGroundTextures18(SurveyorNativeGround originalGround,SceneAssets actualAssets)
    {
        _assets=actualAssets;var ground=actualAssets.Ground??throw new InvalidDataException("Actual converted ground textures are missing.");
        foreach(var section in actualAssets.Terrain.Sections)
        {
            var palette=originalGround.PaletteAt(section.H,section.V);
            if(section.VertexCount!=73*73)throw new InvalidDataException("Ground material join requires the actual original73x73 render patch.");
            for(int local=0;local<section.VertexCount;local++)
            {
                var source=originalGround.VertexAt(section.H,section.V,local%73+2,local/73+2).Materials;
                var target=ground.Layers[section.VertexStart+local];
                if(source.Length!=target.Length)throw new InvalidDataException("Original and converted ground layer counts differ.");
                for(int i=0;i<source.Length;i++)
                {
                    if(source[i].Weight!=target[i].Weight||source[i].Rotation!=target[i].Rotation||target[i].TextureIndex>=ground.Palette.Count)throw new InvalidDataException("Original and converted ground weight/rotation identity differs.");
                    var key=palette[source[i].Slot]??throw new InvalidDataException("Original occupied material has no resource key.");int texture=target[i].TextureIndex;
                    if(_textures.TryGetValue(key,out int prior)&&prior!=texture)throw new InvalidDataException("Original ground resource maps to conflicting textures.");
                    if(!actualAssets.Textures.ContainsKey(ground.Palette[texture]))throw new InvalidDataException("Ground texture is not actually loaded.");_textures[key]=texture;
                }
            }
        }
        AdmitAvailable97f1(); // build97-fix1
        AdmitSharedTextures98(ground);
        var available98 = _available97f1 ?? _sharedTextures98;
        foreach (var (key, texture) in actualAssets.LocalAddons98.Ground)
            if (!_textures.ContainsKey(key)) available98.TryAdd(key, texture);
    }
    private Dictionary<SurveyorNativeKuid,BlankGroundTexture97f1>? _available97f1;
    private void AdmitAvailable97f1()
    {
        if(BlankRouteGround97f1.Available(_assets.AssetsDir,_assets.MapId) is not{}available)return;
        _available97f1=new();foreach(var a in available)_available97f1[new SurveyorNativeKuid(a.Content,a.Packed)]=a;
    }
    private readonly Dictionary<SurveyorNativeKuid,BlankGroundTexture97f1> _sharedTextures98 = new();
    private IReadOnlyList<SurveyorNativeKuid>? _palette98;

    private void AdmitSharedTextures98(GroundData ground)
    {
        // The New Route template carries the shared, converted KUID-to-material
        // inventory. The map's original GND still owns its existing bindings.
        if (_available97f1 is not null || ground.Palette.Count == 0) return;
        string root = _assets.AssetsDir;
        var available = BlankRouteGround97f1.Available(root,NativeRouteContent111.NewRoute97f1);
        var parent = Directory.GetParent(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar));
        if (available is null && parent?.Name.Equals("surveyor-contexts",StringComparison.OrdinalIgnoreCase) == true &&
            parent.Parent is { } installed)
            available = BlankRouteGround97f1.Available(installed.FullName,NativeRouteContent111.NewRoute97f1);
        if (available is null) return;
        var first = _assets.Textures[ground.Palette[0]];
        foreach (var asset in available)
        {
            var key = new SurveyorNativeKuid(asset.Content,asset.Packed);
            if (_textures.ContainsKey(key) ||
                (uint)asset.MaterialId >= (uint)_assets.Materials.Count ||
                _assets.Materials[asset.MaterialId].Texture != asset.Texture ||
                !_assets.Textures.TryGetValue(asset.Texture,out var image) ||
                image.Width != first.Width || image.Height != first.Height)
                continue;
            _sharedTextures98.Add(key,asset);
        }
    }

    public IReadOnlyList<SurveyorNativeKuid> Palette => _palette98 ??= Array.AsReadOnly(
        _textures.Keys.Union((_available97f1 ?? _sharedTextures98).Keys)
            .OrderBy(key=>key.PackedUser).ThenBy(key=>key.Content).ToArray());

    private (int Banks, int MaxSide)? _groundCapacity98;

    internal void BindGroundCapacity98(int banks, int maxSide)
    {
        var available = (_available97f1 ?? _sharedTextures98).Values.Select(row => row.Texture);
        var extents = PaintExtents98(_assets.Ground!.Palette.Concat(available));
        _groundCapacity98 = FitsGroundExtents98(extents, banks, maxSide) ? null : (banks, maxSide);
    }

    internal void RequireGroundCapacity98(SurveyorNativeGround candidate, TerrainData terrain)
    {
        if (_groundCapacity98 is not { } limit) return;

        // A board palette can keep unused slots. Only the resolved candidate can
        // rule out a full replacement that removes an old extent from use.
        IEnumerable<string?> paths = candidate.Sections.SelectMany(section => candidate.PaletteAt(section.X, section.Y))
            .Where(key => key.HasValue).Select(key => TexturePath94(key.GetValueOrDefault()));
        var original = _assets.Ground!.Palette;
        var possible = PaintExtents98(paths.Concat(_available97f1 is null ? original : original.Take(1)));
        if (FitsGroundExtents98(possible, limit.Banks, limit.MaxSide)) return;

        var required = PaintExtents98(Build(candidate, terrain).Palette);
        GroundPaletteBankBindings98.RequireCapacity(required.Count, limit.Banks);
        foreach (var (width, height) in required)
            GroundPaletteBankBindings98.RequireTextureExtent(width, height, limit.MaxSide);
    }

    private HashSet<(int Width, int Height)> PaintExtents98(IEnumerable<string?> paths) => paths
        .OfType<string>().Distinct(StringComparer.Ordinal)
        .Select(path => _assets.Textures.GetValueOrDefault(path)).OfType<TextureImage>()
        .Select(image => (image.Width, image.Height)).ToHashSet();

    private static bool FitsGroundExtents98(HashSet<(int Width, int Height)> extents, int banks, int maxSide) =>
        extents.Count <= banks && extents.All(size => size.Width <= maxSide && size.Height <= maxSide);

    public string? TexturePath94(SurveyorNativeKuid key)
    {
        if ((_available97f1 ?? _sharedTextures98).TryGetValue(key,out var asset))
            return asset.Texture;
        return _textures.TryGetValue(key,out int index) ? _assets.Ground!.Palette[index] : null;
    }

    public void Require(SurveyorNativeKuid actualResource)
    {
        if (!_textures.ContainsKey(actualResource) &&
            !(_available97f1 ?? _sharedTextures98).ContainsKey(actualResource))
            throw new KeyNotFoundException("Original ground texture resource is not admitted in the actual loaded catalog: "+actualResource);
    }
    public GroundData Build(SurveyorNativeGround actualCurrent,TerrainData actualCurrentTerrain)
    {
        var original=_assets.Ground??throw new InvalidDataException("Original loaded ground texture catalog retired.");
        if(_available97f1 is not null)return BuildBlank97f1(actualCurrent,actualCurrentTerrain,original);
        var renderPalette = original.Palette.ToList();
        var renderMaterials = original.PaletteMaterials.ToList();
        var appended = new Dictionary<SurveyorNativeKuid,int>();
        int Index(SurveyorNativeKuid key)
        {
            if (_textures.TryGetValue(key,out int index) || appended.TryGetValue(key,out index)) return index;
            Require(key);
            var asset = _sharedTextures98[key];
            index = renderPalette.Count;
            renderPalette.Add(asset.Texture);
            renderMaterials.Add(asset.MaterialId);
            appended.Add(key,index);
            return index;
        }
        var layers=new GroundLayer[actualCurrentTerrain.VertexCount][];var indices=new ushort[layers.Length];
        foreach(var section in actualCurrentTerrain.Sections)
        {
            var palette=actualCurrent.PaletteAt(section.H,section.V);
            for(int local=0;local<section.VertexCount;local++)
            {
                var source=actualCurrent.VertexAt(section.H,section.V,local%73+2,local/73+2).Materials;
                var mapped=new List<GroundLayer>();
                foreach(var value in source)
                {
                    var key=palette[value.Slot]??throw new InvalidDataException("Current ground material lost its resource key.");
                    mapped.Add(new(){TextureIndex=checked((ushort)Index(key)),Weight=value.Weight,Rotation=value.Rotation});
                }
                int vertex=section.VertexStart+local;layers[vertex]=mapped.ToArray();indices[vertex]=mapped.Count==0?ushort.MaxValue:mapped.OrderByDescending(m=>m.Weight).First().TextureIndex;
            }
        }
        if(layers.Any(l=>l is null))throw new InvalidDataException("Unowned vertex in current ground material publication.");
        return new(){Palette=renderPalette,PaletteMaterials=renderMaterials.ToArray(),Indices=indices,Layers=layers,NoTextureIndex=original.NoTextureIndex};
    }
}
#endif
