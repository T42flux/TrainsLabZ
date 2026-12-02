"""Bind supported native Classic track objects to the existing portable Track Objects receiver."""

add("ClassicSourceTrackside98.cs")

scenery = "ClassicStaticScenery98.cs"
edit(scenery, '''            double RotationRadians, IReadOnlyList<string> MeshReferences);''',
     '''            double RotationRadians, IReadOnlyList<string> MeshReferences, string SourceKind, RawTrackside.Owner? Trackside);''')
edit(scenery, '''            if (!string.Equals(Text(config, "kind"), SceneryKind, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Native Classic static scenery preparation requires kind scenery.");''',
     '''            string? kind = Text(config, "kind")?.ToLowerInvariant();
            if (kind is not (SceneryKind or "mospeedboard" or "mosignal"))
                throw new InvalidDataException("Native Classic static scenery preparation requires scenery or a supported trackside kind.");''')
edit(scenery, '''            foreach (string field in config.Keys)
                if (UnsupportedFields.Contains(field) || SmokeField.IsMatch(field))
                    throw new InvalidDataException("Classic scenery field requires its own runtime support: " + field);''',
     '''            bool binary = configName.Equals("config.chump", StringComparison.OrdinalIgnoreCase);
            RawTrackside.Owner? trackside = null;
            if (kind != SceneryKind || config.ContainsKey("trackside"))
                trackside = RawTrackside.Read(config, kind, binary ? bytes : null);
            else
                foreach (string field in config.Keys)
                    if (UnsupportedFields.Contains(field) || SmokeField.IsMatch(field))
                        throw new InvalidDataException("Classic scenery field requires its own runtime support: " + field);''')
edit(scenery, '''            string name = FirstText(config, "username", "asset-filename") ?? key.ToString();''',
     '''#if TRAINZLAB_SURVEYOR_90S1
            if (trackside is not null && TrainzLab.Engine.Surveyor.ManagedS1.SurveyorTrackside97.IsMark(key))
                throw new InvalidDataException("An installed Track Mark needs its dedicated native marker receiver.");
#endif
            string? authoredName = trackside is null
                ? FirstText(config, "username", "asset-filename")
                : FirstText(config, "username", "name", "asset-filename");
            string name = authoredName ?? key.ToString();''')
edit(scenery, '''            return new(key, name, dependencies, rotation, ReadMeshReferences(config));''',
     '''            return new(key, name, dependencies, rotation, ReadMeshReferences(config, trackside is not null), kind, trackside);''')
edit(scenery, '''            var materials = new ClassicSourceSceneryMaterials98(files, cancellation);
            var parts = new List<(ClassicStaticIm98.Part Geometry, int MaterialIndex, string Name)>();''',
     '''            var materials = new ClassicSourceSceneryMaterials98(files, cancellation);
            List<ClassicStaticIm98.Attachment>? lamps = owner.Trackside?.Signal is null ? null : [];
            var meshFiles = new List<string>();
            string kind = owner.Trackside is null ? SceneryKind : "trackside";
            var parts = new List<(ClassicStaticIm98.Part Geometry, int MaterialIndex, string Name)>();''')
edit(scenery, '''                string member = ClassicStaticIm98.ResolveMember(files, reference, "scenery");
                foreach (var geometry in ClassicStaticIm98.Read(files[member], member, cancellation))
                {
                    var (materialIndex, materialName) = materials.Add(geometry.Material.Span, member);''',
     '''                string member = ClassicStaticIm98.ResolveMember(files, reference, kind);
                if (lamps is not null && Path.GetFileName(member).StartsWith("rail_end", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("A Classic rail-end signal requires its own buffer runtime support.");
                foreach (var geometry in ClassicStaticIm98.Read(files[member], member, cancellation, lamps))
                {
                    var (materialIndex, materialName) = owner.Trackside is null
                        ? materials.Add(geometry.Material.Span, member)
                        : materials.AddTrackside(geometry.Material.Span, member, owner.SourceKind == SceneryKind);
                    if (owner.Trackside is not null) meshFiles.Add(member.ToLowerInvariant());''')
edit(scenery, '''            foreach (var (path, png) in materials.Textures)
                Add(path, png);
            var description = new Dictionary<string, object>
            {
                ["kind"] = SceneryKind,
                ["name"] = owner.Name,
                ["materials"] = materials.Rows,
                ["rotationRadians"] = owner.RotationRadians,
            };''',
     '''            var description = new Dictionary<string, object>
            {
                ["kind"] = kind,
                ["name"] = owner.Name,
                ["materials"] = materials.Rows
            };
            if (owner.Trackside is { } trackside)
                description.Add("trackside", RawTrackside.PortableRow(trackside, meshFiles, lamps, materials));
            else
                description.Add("rotationRadians", owner.RotationRadians);
            foreach (var (path, png) in materials.Textures)
                Add(path, png);''')
edit(scenery, '''[new(owner.Key.User, owner.Key.Content, owner.Key.Version, owner.Name, SceneryKind,''',
     '''[new(owner.Key.User, owner.Key.Content, owner.Key.Version, owner.Name, kind,''')
edit(scenery, '''        private static IReadOnlyList<string> ReadMeshReferences(Dictionary<string, object> config)''',
     '''        private static IReadOnlyList<string> ReadMeshReferences(Dictionary<string, object> config, bool trackside)''')
edit(scenery, '''                var auto = mesh.GetValueOrDefault("auto-create", slot == "default" ? 1 : 0);''',
     '''                if (trackside && mesh.Keys.Any(key => key is not ("mesh" or "auto-create")))
                    throw new InvalidDataException("A Classic Track Object needs passive mesh slots: " + slot);
                var auto = mesh.GetValueOrDefault("auto-create", slot == "default" ? 1 : 0);''')

reader = "ClassicStaticIm98.cs"
edit(reader, '''    internal static Part[] Read(ReadOnlyMemory<byte> original, string memberName, CancellationToken cancellation = default) =>
        ReadBounded(original, memberName, MaximumMemberBytes, cancellation);

    internal static Part[] ReadBounded(ReadOnlyMemory<byte> original, string memberName, int meshBudget, CancellationToken cancellation)''',
     '''    internal sealed record Attachment(string Name, float[] Orientation, float[] Position);

    internal static Part[] Read(ReadOnlyMemory<byte> original, string memberName, CancellationToken cancellation = default) =>
        ReadBounded(original, memberName, MaximumMemberBytes, cancellation);

    internal static Part[] Read(ReadOnlyMemory<byte> original, string memberName, CancellationToken cancellation,
        List<Attachment>? lampAttachments) => ReadBounded(original, memberName, MaximumMemberBytes, cancellation, lampAttachments);

    internal static Part[] ReadBounded(ReadOnlyMemory<byte> original, string memberName, int meshBudget, CancellationToken cancellation,
        List<Attachment>? lampAttachments = null)''')
edit(reader, '''        bool infoRead = false;''', '''        bool infoRead = false, lampsRead = false;''')
edit(reader, '''                case "SKEL": case "INFL": case "ATCH":''',
     '''                case "ATCH" when lampAttachments is not null && !lampsRead:
                    ReadLampAttachments(section.Body.Span, memberName, lampAttachments);
                    lampsRead = true;
                    break;
                case "SKEL": case "INFL": case "ATCH":''')
edit(reader, '''    private static void ReadInfo(ReadOnlySpan<byte> data, string name)''',
     '''    private static void ReadLampAttachments(ReadOnlySpan<byte> data, string name, List<Attachment> target)
    {
        var reader = new Words(data, name);
        uint version = reader.Word(), count = reader.Word();
        if (version != 100 || count > 64 - target.Count)
            throw Invalid(name, "Unsupported signal lamp ATCH version or count");
        for (int i = 0; i < count; i++)
        {
            string point = reader.AttachmentName();
            var orientation = new float[9];
            for (int j = 0; j < orientation.Length; j++) orientation[j] = reader.FiniteFloat();
            float x = reader.FiniteFloat(), y = reader.FiniteFloat(), z = reader.FiniteFloat();
            if (!float.IsFinite(x * x + y * y + z * z))
                throw Invalid(name, "Invalid signal lamp position");
            target.Add(new(point, orientation, [x, z, -y]));
        }
        if (reader.Remaining != 0) throw Invalid(name, "Unexpected trailing signal lamp ATCH bytes");
    }

    private static void ReadInfo(ReadOnlySpan<byte> data, string name)''')
edit(reader, '''        private ReadOnlySpan<byte> Take(int count)''',
     '''        internal string AttachmentName()
        {
            uint length = Word();
            if (length is < 2 or > 64) throw Invalid(name, "Invalid signal lamp attachment name extent");
            var raw = Take((int)length);
            if (raw[^1] != 0 || raw[..^1].Contains((byte)0))
                throw Invalid(name, "Invalid signal lamp attachment name termination");
            return StrictUtf8.GetString(raw[..^1]);
        }

        private ReadOnlySpan<byte> Take(int count)''')

materials = "ClassicSourceSceneryMaterials98.cs"
edit(materials, '''    private (int MaterialIndex, string Name) AddMaterial(ReadOnlySpan<byte> material, string meshRelativePath,
        bool allowLighting, bool allowFinishes)''',
     '''    internal (int MaterialIndex, string Name) AddTrackside(ReadOnlySpan<byte> material, string meshRelativePath, bool allowLighting) =>
        AddMaterial(material, meshRelativePath, allowLighting, allowFinishes: false, plainTrackside: true);

    private (int MaterialIndex, string Name) AddMaterial(ReadOnlySpan<byte> material, string meshRelativePath,
        bool allowLighting, bool allowFinishes, bool plainTrackside = false)''')
edit(materials, '''        if (!finish && materialType is not ("notex" or "onetex"))''',
     '''        if (plainTrackside ? materialType != "onetex" : !finish && materialType is not ("notex" or "onetex"))''')
edit(materials, '''            throw input.Invalid("independent MATL lighting requires its own spline renderer contract");''',
     '''            throw input.Invalid(plainTrackside ? "independent MATL lighting requires its own signal or speedboard renderer contract" :
                "independent MATL lighting requires its own spline renderer contract");''')
edit(materials, '''    private string PrepareTexture(string path)''',
     '''    internal string PrepareTracksideCorona(string reference)
    {
        string relative = ClassicSourceGroundTextures98.ResolveRelative(reference, "");
        string extension = Path.GetExtension(relative).ToLowerInvariant();
        if (extension is not (".tga" or ".bmp" or ".png" or ".texture"))
            throw new InvalidDataException("Unsupported authored Classic signal corona image type: " + reference);
        string packed = relative[..^extension.Length] + ".texture";
        string[] candidates = [relative, packed, packed + ".txt"];
        string[] sources = candidates.Distinct(StringComparer.OrdinalIgnoreCase).Where(members.ContainsKey).ToArray();
        if (sources.Length != 1)
            throw new InvalidDataException("Expected one packaged source for Classic signal corona: " + reference);
        return PrepareTexture(sources[0]);
    }

    private string PrepareTexture(string path)''')
