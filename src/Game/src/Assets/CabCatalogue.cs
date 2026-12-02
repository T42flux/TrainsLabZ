using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Assets;

/// <summary>One static part of the imported cab interior: a catalog mesh plus the
/// part-local transform that places it inside the interior frame.</summary>
public sealed class CabPartData
{
    public required int MeshId { get; init; }
    public required string Name { get; init; }
    public required string Source { get; init; }
    /// <summary>Part-local matrix in the catalog GL frame (x right, y up, z forward).</summary>
    public required Matrix4 Local { get; init; }
    public required string Material { get; init; }
    /// <summary>Historical window identification retained for compatibility.
    /// Source opacity controls rendering; this flag never suppresses a pane.</summary>
    public bool BakedWindowPane { get; init; }
    public float Opacity {get;init;}=1;
    public string? ControlName {get;init;}
    internal bool SeatCushion97f11 { get; init; }
}

/// <summary>
/// CAB-CATALOGUE: one imported original interior asset (e.g. the BR HST Class 43
/// cab, kuid -1:101168). This is data only: every part names a catalog mesh id and
/// the textures come from the catalog, so nothing here invents cockpit geometry.
/// The runtime loads one file per asset from
/// <c>&lt;catalog&gt;/cab/&lt;kuid&gt;/cab_manifest.json</c>, written by
/// <c>tools/content/import_cab_catalogue.py</c>.
/// </summary>
public sealed class CabCatalogue
{
    public const string Schema = "trainzlab-cab-catalogue/1";
    public const string Directory = "cab";

    public required string AssetKuid { get; init; }
    public required string AssetKind { get; init; }
    public required string AssetFilename { get; init; }
    public required string SourceArchive { get; init; }
    public required string SourceArchiveSha256 { get; init; }
    public required string SourceDir { get; init; }
    public required int SourceEntryCount { get; init; }
    public required string MainMesh { get; init; }
    /// <summary>Recovered default camera entry (the asset's <c>cameradefault</c>
    /// index into <c>cameralist</c>; the shipped indices differ by interior).</summary>
    public required string CameraEntry { get; init; }
    /// <summary>Eye offset in the catalogue GL frame (x right, y up, z forward).</summary>
    public required Vector3 EyeLocal { get; init; }
    public required float CameraYawRad { get; init; }
    public required float CameraPitchRad { get; init; }
    public required List<CabPartData> Parts { get; init; }
    public required int VertexCount { get; init; }
    public required int TriangleCount { get; init; }
    public required int AttachmentPointCount { get; init; }
    public required int UnresolvedTextureCount { get; init; }

    public int PartCount => Parts.Count;
    private Vector3? _driverEye97f11;

    internal Vector3 DriverSeatEye97f11(IReadOnlyList<MeshData> meshes)
    {
        if (_driverEye97f11 is { } cached) return cached;
        var eye = EyeLocal;
        if (eye.X != 0f)
        {
            float minimum = float.PositiveInfinity;
            float maximum = float.NegativeInfinity;
            foreach (var part in Parts)
            {
                if (!part.SeatCushion97f11) continue;
                var vertices = meshes[part.MeshId].Vertices;
                for (int i = 0; i < vertices.Length; i += MeshData.VertexStrideFloats)
                {
                    var local = new Vector4(vertices[i], vertices[i + 1], vertices[i + 2], 1f);
                    float x = Vector4.TransformRow(local, part.Local).X;
                    // Several original mesh sections contain both cushions.
                    // The authored eye identifies the driver's side of the cab.
                    if (!float.IsFinite(x) || x == 0f || MathF.Sign(x) != MathF.Sign(eye.X)) continue;
                    minimum = MathF.Min(minimum, x);
                    maximum = MathF.Max(maximum, x);
                }
            }
            if (maximum > minimum) eye.X = (minimum + maximum) * 0.5f;
        }
        _driverEye97f11 = eye;
        return eye;
    }

    /// <summary>Loads one per-asset cab manifest. Returns null when the path does
    /// not exist so a tree without imported interiors stays loadable.</summary>
    public static CabCatalogue? LoadFile(string path) => LoadFile(path, null);

    internal static CabCatalogue? LoadFile(string path, Lazy<CabControlSources>? catalogue)
    {
        if (!File.Exists(path))
            return null;
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement root = doc.RootElement;
        ValidateCatalogueSchema98(root, path);
        string catalogDirectory=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!,"..",".."));
        var sourceControls = (catalogue?.Value ?? CabControlSources.Load(catalogDirectory))
            .Interiors[root.GetProperty("asset").GetProperty("kuid").GetString()!];
        return ReadCatalogue98(root, sourceControls, 0, path);
    }

    internal static CabCatalogue ReadPrepared98(JsonElement root, CabControlSources.Interior controls, int meshBase)
    {
        ValidateCatalogueSchema98(root, controls.Kuid);
        return ReadCatalogue98(root, controls, meshBase, controls.Kuid);
    }

    private static void ValidateCatalogueSchema98(JsonElement root, string path)
    {
        string schema = root.TryGetProperty("schema", out JsonElement s) ? s.GetString() ?? "" : "";
        if (schema != Schema) throw new InvalidDataException($"{path}: schema '{schema}', expected '{Schema}'");
    }

    private static CabCatalogue ReadCatalogue98(JsonElement root, CabControlSources.Interior sourceControls, int meshBase, string path)
    {
        JsonElement asset = root.GetProperty("asset");
        JsonElement cam = root.GetProperty("camera");
        float[] eye = cam.GetProperty("eyeLocalGl").EnumerateArray()
            .Select(v => v.GetSingle()).ToArray();
        if (eye.Length != 3 || eye.Any(v => !float.IsFinite(v)))
            throw new InvalidDataException($"{path}: invalid eyeLocalGl");
        var parts = new List<CabPartData>();
        bool rowMatrix=root.TryGetProperty("axes",out var axes)&&axes.TryGetProperty("partMatrixLayout",out var layout)&&
            layout.GetString()=="row-vector/row-major";
        foreach (JsonElement p in root.GetProperty("parts").EnumerateArray())
        {
            float[] m = p.GetProperty("localMatrix").EnumerateArray()
                .Select(v => v.GetSingle()).ToArray();
            if (m.Length != 16 || m.Any(v => !float.IsFinite(v)))
                throw new InvalidDataException(
                    $"{path}: part '{p.GetProperty("name").GetString()}' has an invalid matrix");
            if(!rowMatrix)
            {
                // Historical importer retained the native row rotation but put
                // translation in the column. Repair that storage at the read
                // boundary; original catalog geometry/material IDs stay intact.
                m[12]=m[3];m[13]=m[7];m[14]=m[11];m[3]=m[7]=m[11]=0;
            }
            string source = p.GetProperty("source").GetString()!;
            string material = p.GetProperty("material").GetString() ?? "";
            string texture = p.TryGetProperty("textureNote", out var note) ? note.GetString() ?? "" : "";
            bool cushion = texture.StartsWith("chair_top.texture ", StringComparison.OrdinalIgnoreCase) ||
                texture.StartsWith("chair_seattop.texture ", StringComparison.OrdinalIgnoreCase) ||
                texture.StartsWith("seat_top.texture ", StringComparison.OrdinalIgnoreCase) ||
                (texture.StartsWith("seat.texture ", StringComparison.OrdinalIgnoreCase) &&
                    (source == "class47cabmesh.im" || material.Contains("*top*", StringComparison.OrdinalIgnoreCase)));
            parts.Add(new CabPartData
            {
                SeatCushion97f11 = cushion,
                MeshId = checked(meshBase + p.GetProperty("meshId").GetInt32()),
                Opacity=sourceControls.PartOpacity(p.GetProperty("meshId").GetInt32()),
                ControlName=sourceControls.PartControls[p.GetProperty("meshId").GetInt32()],
                Name = p.GetProperty("name").GetString()!,
                Source = source,
                Local = new Matrix4(m[0], m[1], m[2], m[3],
                                    m[4], m[5], m[6], m[7],
                                    m[8], m[9], m[10], m[11],
                                    m[12], m[13], m[14], m[15]),
                Material = material,
                BakedWindowPane = (p.TryGetProperty("bakedWindowPane", out JsonElement bp) &&
                    bp.ValueKind == JsonValueKind.True) ||
                    // Retain old source-window tags for diagnostics. Their
                    // authored opacity now supplies the actual translucent pass.
                    (p.TryGetProperty("control",out var control) &&
                     (control.GetString()??"").StartsWith("window",StringComparison.OrdinalIgnoreCase) &&
                     (p.GetProperty("source").GetString()??"").Contains("window",StringComparison.OrdinalIgnoreCase)),
            });
        }
        if (parts.Count == 0)
            throw new InvalidDataException($"{path}: no parts");
        JsonElement totals = root.GetProperty("totals");
        return new CabCatalogue
        {
            AssetKuid = asset.GetProperty("kuid").GetString()!,
            AssetKind = asset.GetProperty("kind").GetString()!,
            AssetFilename = asset.TryGetProperty("assetFilename", out JsonElement af)
                ? af.GetString() ?? "" : "",
            SourceArchive = asset.GetProperty("archive").GetString()!,
            SourceArchiveSha256 = asset.GetProperty("archiveSha256").GetString()!,
            SourceDir = asset.GetProperty("dir").GetString()!,
            SourceEntryCount = asset.GetProperty("entryCount").GetInt32(),
            MainMesh = asset.GetProperty("mainMesh").GetString()!,
            CameraEntry = cam.GetProperty("default").GetString()!,
            EyeLocal = new Vector3(eye[0], eye[1], eye[2]),
            CameraYawRad = cam.GetProperty("yawRad").GetSingle(),
            CameraPitchRad = cam.GetProperty("pitchRad").GetSingle(),
            Parts = parts,
            VertexCount = totals.GetProperty("vertices").GetInt32(),
            TriangleCount = totals.GetProperty("triangles").GetInt32(),
            AttachmentPointCount = root.GetProperty("attachments").GetArrayLength(),
            UnresolvedTextureCount = root.GetProperty("unresolvedTextures").GetArrayLength(),
        };
    }
}

/// <summary>
/// CAB-CATALOGUE: the imported interior assets plus the per-traincar binding the
/// archive declares (config.chump <c>interior =</c>, recorded as
/// <c>deps.interior</c>).
///
/// Before this set existed the runtime loaded one cab
/// (<c>assets/local/catalog/cab_manifest.json</c>, always the DL500 -1:101472) and
/// drew it for every vehicle on every route: the archive's per-locomotive interior
/// was never consulted. The set is loaded from
/// <c>&lt;catalog&gt;/cab/&lt;kuid&gt;/cab_manifest.json</c> (one file per asset)
/// and <c>&lt;catalog&gt;/cab_binding.json</c> (vehicle name -> traincar kuid ->
/// interior kuid, generated by the importer from every traincar config).
///
/// Binding is by the vehicle's own kuid: a vehicle whose config declares no
/// interior resolves to null and draws NO cockpit -- the DL500 is never used as a
/// substitute for a locomotive or freight car that declares a different or no
/// interior.
/// </summary>
public sealed class CabCatalogueSet
{
    public VehicleRenderAttachments? RenderAttachments {get;private set;}
    public const string BindingSchema = "trainzlab-cab-binding/1";
    public const string BindingFile = "cab_binding.json";

    private readonly Dictionary<string, CabCatalogue> _byKuid =
        new(StringComparer.Ordinal);
    private readonly Dictionary<string, CabCatalogue> _byManifest =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string?> _interiorByVehicle =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Every imported interior, keyed by its kuid.</summary>
    public IReadOnlyDictionary<string, CabCatalogue> Interiors => _byKuid;
    /// <summary>Interiors the traincar configs declare (imported or not).</summary>
    public IReadOnlyList<string> DeclaredInteriors { get; private set; } = Array.Empty<string>();
    /// <summary>Vehicle name -> interior kuid (null: no interior declared).</summary>
    public IReadOnlyDictionary<string, string?> InteriorByVehicle => _interiorByVehicle;
    public int VehicleCount => _interiorByVehicle.Count;
    public int VehiclesWithInterior => _interiorByVehicle.Values.Count(v => v is not null);
    public int VehicleWithoutInterior => _interiorByVehicle.Values.Count(v => v is null);
    public string BindingPath { get; private set; } = "";

    /// <summary>Loads every per-asset manifest plus the binding table. Returns null
    /// only when the catalog has no interior at all (a tree older than the import).
    /// A legacy single <c>cab_manifest.json</c> is still accepted so an existing
    /// catalog stays loadable, and it is reported as the one interior it is.</summary>
    public static CabCatalogueSet? Load(string catalogDir)
    {
        var set = new CabCatalogueSet();
        string attachmentPath=Path.Combine(catalogDir,"vehicle_render_attachments.json");
        if(File.Exists(attachmentPath))set.RenderAttachments=VehicleRenderAttachments.Load(attachmentPath);
        string cabDir = Path.Combine(catalogDir, CabCatalogue.Directory);
        if (Directory.Exists(cabDir))
        {
            var controls = new Lazy<CabControlSources>(() => CabControlSources.Load(catalogDir));
            foreach (string dir in Directory.EnumerateDirectories(cabDir).OrderBy(d => d,
                         StringComparer.Ordinal))
            {
                string manifest = Path.Combine(dir, "cab_manifest.json");
                CabCatalogue? cab = CabCatalogue.LoadFile(manifest, controls);
                if (cab is null)
                    continue;
                set.Add(cab, manifest);
            }
        }
        // Legacy single-file layout of the first import (build-63 and earlier).
        if (set._byKuid.Count == 0)
        {
            string legacy = Path.Combine(catalogDir, "cab_manifest.json");
            CabCatalogue? cab = CabCatalogue.LoadFile(legacy);
            if (cab is not null)
                set.Add(cab, legacy);
        }
        if (set._byKuid.Count == 0)
            return null;

        set.BindingPath = Path.Combine(catalogDir, BindingFile);
        if (File.Exists(set.BindingPath))
            set.LoadBinding(set.BindingPath);
        if(set.RenderAttachments is {} attachments)
            set.DeclaredInteriors=set.DeclaredInteriors.Concat(attachments.Vehicles.Values.Select(v=>v.Interior)
                .OfType<string>()).Distinct(StringComparer.Ordinal).OrderBy(v=>v,StringComparer.Ordinal).ToArray();
        return set;
    }

    /// <summary>Adds one asset and records the manifest it came from.</summary>
    public void Add(CabCatalogue cab, string manifestPath)
    {
        _byKuid[cab.AssetKuid] = cab;
        _byManifest[manifestPath] = cab;
    }

    internal void IncludePreparedCab98(CabCatalogue cab, VehicleRenderAttachments.Vehicle attachment)
    {
        if (attachment.Interior != cab.AssetKuid)
            throw new InvalidDataException("Prepared cab and vehicle attachment differ.");
        if (_byKuid.TryGetValue(cab.AssetKuid, out var prior))
        {
            if (prior.SourceArchiveSha256 != cab.SourceArchiveSha256 || prior.MainMesh != cab.MainMesh)
                throw new InvalidDataException("Prepared cab collides with another installed interior.");
        }
        else _byKuid.Add(cab.AssetKuid, cab);
        RenderAttachments ??= new VehicleRenderAttachments();
        RenderAttachments.IncludePrepared98(attachment);
        DeclaredInteriors = DeclaredInteriors.Append(cab.AssetKuid).Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal).ToArray();
    }

    private void LoadBinding(string path)
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement root = doc.RootElement;
        string schema = root.TryGetProperty("schema", out JsonElement s)
            ? s.GetString() ?? "" : "";
        if (schema != BindingSchema)
            throw new InvalidDataException(
                $"{path}: schema '{schema}', expected '{BindingSchema}'");
        var declared = new List<string>();
        if (root.TryGetProperty("interiors", out JsonElement interiors))
            foreach (JsonProperty kv in interiors.EnumerateObject())
                declared.Add(kv.Name);
        DeclaredInteriors = declared.OrderBy(k => k, StringComparer.Ordinal).ToArray();
        if (root.TryGetProperty("vehicles", out JsonElement vehicles))
            foreach (JsonProperty kv in vehicles.EnumerateObject())
            {
                string? interior = kv.Value.TryGetProperty("interior", out JsonElement i) &&
                    i.ValueKind == JsonValueKind.String ? i.GetString() : null;
                _interiorByVehicle[kv.Name] = interior;
            }
    }

    /// <summary>The interior kuid a named vehicle's own config declares, or null
    /// when it declares none (freight/passenger stock, or a config that is not in
    /// the shipped archive set). Never a substitute.</summary>
    public string? InteriorFor(string? vehicleName,string? traincar=null)
    {
        if(traincar is not null&&RenderAttachments?.Vehicles.ContainsKey(traincar)==true)
            return RenderAttachments.InteriorFor(traincar);
        if (string.IsNullOrEmpty(vehicleName))
            return null;
        if (_interiorByVehicle.TryGetValue(vehicleName, out string? interior))
            return interior;
        // Instance numbers ("BR Class 37 blue 2") share the type's config.
        string baseName = StripNumber(vehicleName);
        if (baseName.Length > 0 && _interiorByVehicle.TryGetValue(baseName, out interior))
            return interior;
        return null;
    }

    public CabCatalogue? CatalogueFor(string? interiorKuid) =>
        interiorKuid is not null && _byKuid.TryGetValue(interiorKuid, out CabCatalogue? cab)
            ? cab : null;

    public bool IsImported(string? interiorKuid) =>
        interiorKuid is not null && _byKuid.ContainsKey(interiorKuid);

    private static string StripNumber(string name)
    {
        int i = name.Length;
        while (i > 0 && char.IsDigit(name[i - 1]))
            i--;
        if (i < name.Length && i > 0 && name[i - 1] == ' ')
            return name[..(i - 1)];
        return name;
    }
}
