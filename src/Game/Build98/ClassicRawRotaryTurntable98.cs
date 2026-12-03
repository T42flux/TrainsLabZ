using System.Buffers.Binary;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine;
using Rotary = TrainzLab.Assets.ClassicSourceGroundTextures98.RawRotaryTurntable98;
#endif

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    internal static class RawRotaryTurntable98
    {
        internal const string Kind = "turntable";
        internal const uint ActorTag = 0x74744f62;
        internal const string Schema = "trainzlab-classic-rotary-turntable-placement/1";
        internal const string ModelField = "classicRotaryTurntable";
        internal const int MaximumAnchors = 256;

        internal readonly record struct GroundOpening(int Width, int Depth)
        {
            internal (float MinX, float MaxX, float MinZ, float MaxZ) Bounds(double east, double north)
            {
                // ANG1 0x1d14e0 visits 10 m cells from -(count/2) and snaps to each cell origin.
                float left = (float)((Math.Floor(east / 10) - Width / 2) * 10);
                float top = (float)(-(Math.Floor(north / 10) - Depth / 2) * 10);
                return (left, left + Width * 10f, top - Depth * 10f, top);
            }
        }

        internal sealed record Declaration(string BaseMesh, string DeckMesh, float[] Angles, GroundOpening? Opening,
            RawFixedTrack98.Track[] Spans, bool CenterOnCell, bool AmbientOnly, LinearDeclaration? Linear);

        internal sealed record LinearDeclaration(string Member, float[] Stops, float Rate);
        internal sealed record Binding(int DeckSpan, int FirstDeckMesh);

        internal static Declaration Read(Dictionary<string, object> config, byte[]? binary)
        {
            if (Text(config, "kind")?.ToLowerInvariant() != Kind ||
                config.TryGetValue("trainz-build", out object? declared) &&
                (!float.TryParse(System.Convert.ToString(declared, CultureInfo.InvariantCulture), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out float build) || !float.IsFinite(build) || build <= 0 || build > 3.8f))
                throw new InvalidDataException("Classic rotary turntable exceeds the supported Trainz 12 builds.");
            bool linear = config.ContainsKey("keyframes") && !config.ContainsKey("angle");
            foreach (var (field, value) in config)
                if (!Metadata.Contains(field) && field is not ("mesh-table" or "attached-track" or "light" or
                    "rotstep" or "category-keyword" or "angle" or "dighole" or "snapmode") &&
                    !(linear && field is ("keyframes" or "frame-rate" or "looping")) &&
                    !CheckUnrestrictedField("Classic turntable", field, value))
                    throw new InvalidDataException("Classic turntable field needs its own runtime receiver: " + field);
            bool ambientOnly = config.GetValueOrDefault("light", 1) switch
            {
                1 or "1" => false,
                0 or "0" when linear => true,
                _ => throw new InvalidDataException("Unsupported Classic turntable lighting mode.")
            };
            bool centerOnCell = config.GetValueOrDefault("snapmode", 0) switch
            {
                0 or "0" => false,
                2 or "2" => true,
                _ => throw new InvalidDataException("Unsupported Classic rotary turntable snap mode.")
            };
            if (config.GetValueOrDefault("mesh-table") is not Dictionary<string, object> { Count: 2 } slots)
                throw new InvalidDataException("Classic rotary turntable needs one fixed base and one moving deck mesh.");
            string baseMesh = ReadMesh(slots, "default"), deckMesh = ReadMesh(slots, "turntable", linear);
            if (baseMesh.Equals(deckMesh, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Classic rotary turntable repeats the base as its moving deck.");
            var framed = binary is null ? null : new SurveyorNativeConfig(binary);
            float[] angles = linear ? [] : Numbers(config, framed, "angle");
            if (!linear && (angles.Length is < 2 or > 128 || angles.Any(angle => angle < 0 || angle >= 360) ||
                angles.Distinct().Count() != angles.Length))
                throw new InvalidDataException("Classic rotary turntable needs finite, distinct authored stop angles.");
            GroundOpening? opening = null;
            if (!linear || config.ContainsKey("dighole"))
            {
                var extents = Numbers(config, framed, "dighole");
                if (extents.Length != 2 || extents.Any(length => length < 1 || length >= 64 || length != MathF.Truncate(length)) ||
                    extents[0] * extents[1] >= 64)
                    throw new InvalidDataException("Classic turntable needs supported whole-cell terrain opening dimensions.");
                opening = new((int)extents[0], (int)extents[1]);
            }
            LinearDeclaration? motion = null;
            if (linear)
            {
                var stops = Numbers(config, framed, "keyframes");
                if (stops.Length is < 2 or > 128 || stops[0] != 0f ||
                    !stops.Zip(stops.Skip(1), (start, end) => end > start).All(increasing => increasing) ||
                    config.GetValueOrDefault("looping", 1) is not (0 or "0") ||
                    !float.TryParse(System.Convert.ToString(config.GetValueOrDefault("frame-rate", 30), CultureInfo.InvariantCulture),
                        NumberStyles.Float, CultureInfo.InvariantCulture, out float rate) || !float.IsFinite(rate) || rate <= 0f || rate > 1000f ||
                    Text((Dictionary<string, object>)slots["turntable"], "anim") is not { Length: > 0 } animation)
                    throw new InvalidDataException("Classic traverser needs ordered keyframes, a nonlooping rate and a deck animation.");
                string member = ResolveRelative(animation, "");
                if (!member.EndsWith(".kin", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Classic traverser requires a direct KIN member.");
                motion = new(member, stops, rate);
            }
            var spans = RawFixedTrack98.ReadTrackDeclarations(config, "Classic rotary turntable", RawFixedTrack98.FixedCrossingFlags,
                allowAdjoining: false, defaultAdjoining: 0);
            if (spans.Length < 2)
                throw new InvalidDataException("Classic rotary turntable needs a deck and at least one authored outlet.");
            return new(baseMesh, deckMesh, angles, opening, spans, centerOnCell, ambientOnly, motion);
        }

        internal static ClassicStaticIm98.Attachment Unqualify(ClassicStaticIm98.Attachment source)
            => source with { Name = source.Name[(source.Name.LastIndexOf('/') + 1)..] };

        internal static ClassicStaticIm98.Part[] ReadGeometry(byte[] source, string member,
            List<ClassicStaticIm98.Attachment> anchors, CancellationToken cancellation,
            LinearDeclaration? linear = null, byte[]? animation = null,
            List<ClassicRigidImSkeleton98.Bone>? sourceBones = null)
        {
            var bones = sourceBones ?? new List<ClassicRigidImSkeleton98.Bone>();
            var parts = ClassicStaticIm98.ReadBounded(source, member, ClassicStaticIm98.MaximumMemberBytes,
                cancellation, anchors, bones: bones, attachmentLimit: MaximumAnchors, allowZeroAreaInvalidNormals: true);
            if (linear is null && bones.Count == 0 && parts.All(part => part.Parent is null)) return parts;
            if (bones.Count != 1 || (linear is null ? bones[0].Rest != Matrix4.Identity :
                !bones[0].Quaternion.AsSpan().SequenceEqual(new float[] { 0, 0, 0, 1 })) ||
                parts.Any(part => part.Parent != bones[0].Name) ||
                !bones[0].Name.StartsWith("b.", StringComparison.Ordinal) ||
                anchors.Any(anchor => anchor.Name.Contains('/') &&
                    !anchor.Name.StartsWith("a." + bones[0].Name[2..] + "/", StringComparison.Ordinal)))
                throw new InvalidDataException("Classic turntable mesh requires one supported root for its geometry and attachments: " + member);
            if (linear is not null)
            {
                _ = BindLinear(linear, animation, bones[0]);
                // GEOM vertices are bone-local. The named ATCH positions are already in the authored rest pose.
                float[] t = bones[0].Translation;
                foreach (var part in parts)
                    for (int i = 0; i < part.Vertices.Length; i += ClassicStaticIm98.VertexWidth)
                    {
                        part.Vertices[i] += t[0];
                        part.Vertices[i + 1] += t[2];
                        part.Vertices[i + 2] -= t[1];
                    }
            }
            return parts;
        }

        internal static Binding Bind(Declaration source, IReadOnlyList<ClassicStaticIm98.Attachment> deckAnchors, int firstDeckMesh)
        {
            var deck = deckAnchors.Select(anchor => anchor.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            int deckSpan = -1;
            for (int index = 0; index < source.Spans.Length; index++)
            {
                string[] vertices = source.Spans[index].Vertices;
                bool startsOnDeck = deck.Contains(vertices[0]), endsOnDeck = deck.Contains(vertices[1]);
                if (!startsOnDeck && !endsOnDeck) continue;
                if (!startsOnDeck || !endsOnDeck || deckSpan != -1)
                    throw new InvalidDataException("Classic rotary turntable needs a single span on its moving mesh.");
                deckSpan = index;
            }
            if (deckSpan == -1 || firstDeckMesh <= 0)
                throw new InvalidDataException("Classic rotary turntable has no moving span or fixed model parts.");
            return new(deckSpan, firstDeckMesh);
        }

        internal static ClassicLinearTurntable98 BindLinear(LinearDeclaration linear, byte[]? animation,
            ClassicRigidImSkeleton98.Bone bone) => new(linear.Stops, linear.Rate,
                animation ?? throw new InvalidDataException("Missing authored Classic traverser KIN member."), bone);

        private static string ReadMesh(Dictionary<string, object> slots, string name, bool allowAnimation = false)
        {
            if (slots.GetValueOrDefault(name) is not Dictionary<string, object> slot ||
                slot.Keys.Any(key => key is not ("mesh" or "auto-create") && !(allowAnimation && key == "anim")) ||
                slot.GetValueOrDefault("auto-create", 1) is not (1 or "1") || Text(slot, "mesh") is not { Length: > 0 } member)
                throw new InvalidDataException("Classic rotary turntable needs an auto-created rigid mesh: " + name);
            string relative = ResolveRelative(member, "");
            if (!relative.EndsWith(".im", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Classic rotary turntable needs a direct IM mesh: " + name);
            return relative;
        }

        internal static float[] Numbers(Dictionary<string, object> config, SurveyorNativeConfig? binary, string name,
            string owner = "Classic rotary turntable")
        {
            float[]? values = null;
            if (binary is not null)
            {
                var field = binary.Fields.SingleOrDefault(field => field.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (field is { Kind: 2, Value.Length: >= 8 and <= 512 } && field.Value.Length % 4 == 0)
                    values = Enumerable.Range(0, field.Value.Length / 4).Select(index =>
                        BinaryPrimitives.ReadSingleLittleEndian(field.Value.AsSpan(4 * index))).ToArray();
            }
            else if (config.GetValueOrDefault(name) is string text)
                values = text.Split(',').Select(word => float.TryParse(word, NumberStyles.Float,
                    CultureInfo.InvariantCulture, out float value) ? value : float.NaN).ToArray();
            if (values is null || values.Any(value => !float.IsFinite(value)))
                throw new InvalidDataException("Invalid " + owner + " values: " + name);
            return values;
        }
    }
}

#if TRAINZLAB_SURVEYOR_90S1
internal sealed record LocalRotaryTurntable98(int DeckSpan, int FirstDeckMesh, float[] Angles, Rotary.GroundOpening? Opening,
    bool CenterOnCell, bool AmbientOnly, ClassicLinearTurntable98? Linear)
{
    internal readonly record struct Cut(NativeDomainKey93 Owner, float MinX, float MaxX, float MinZ, float MaxZ);

    internal static bool HasInstalled(SceneAssets assets) =>
        assets.LocalAddons98.RigidCompounds98.Values.Any(value => value.Rotary?.Opening is not null);

    internal static Cut[] TerrainCuts(SceneAssets assets, IEnumerable<NativeObsActor93> actors)
    {
        var cuts = new List<Cut>();
        foreach (var actor in actors)
        {
            if (actor.Tag != Rotary.ActorTag ||
                assets.LocalAddons98.RigidCompounds98.GetValueOrDefault(actor.Resource)?.Rotary?.Opening is not { } opening)
                continue;
            var p = actor.Position;
            var (minX, maxX, minZ, maxZ) = opening.Bounds(p.SectorX * 720d + p.X, p.SectorY * 720d + p.Y);
            cuts.Add(new(actor.Key, minX, maxX, minZ, maxZ));
        }
        return cuts.OrderBy(cut => cut.Owner.Member, StringComparer.Ordinal).ThenBy(cut => cut.Owner.Id).ToArray();
    }
}

public static partial class AssetLoader
{
    private static LocalRotaryTurntable98 ReadLocalRotaryTurntable98(JsonElement asset, string root, byte[] config,
        string configFile, JsonElement placement, SurveyorNativeKuid key, string name, int meshCount)
    {
        bool binary = Path.GetFileName(configFile) == "config.chump";
        var fields = binary ? ClassicSourceGroundTextures98.BinaryConfig(config) : ClassicSourceGroundTextures98.TextConfig(config);
        var source = Rotary.Read(fields, binary ? config : null);
        var baseAnchors = new List<ClassicStaticIm98.Attachment>();
        var deckAnchors = new List<ClassicStaticIm98.Attachment>();
        var row = asset.GetProperty(Rotary.ModelField);
        var linear = source.Linear;
        byte[]? animation = linear is null ? null : Original(linear.Member, ClassicLinearTurntable98.MaximumClipBytes);
        int fixedParts = ReadMember(source.BaseMesh, row.GetProperty("BaseMember").GetString(), baseAnchors);
        var movingBones = linear is null ? null : new List<ClassicRigidImSkeleton98.Bone>();
        int deckParts = ReadMember(source.DeckMesh, row.GetProperty("DeckMember").GetString(), deckAnchors, movingBones);
        var motion = linear is null ? null : Rotary.BindLinear(linear, animation, movingBones!.Single());
        var attached = deckAnchors.Select(Rotary.Unqualify).ToArray();
        var binding = Rotary.Bind(source, attached, fixedParts);
        if (fixedParts + deckParts != meshCount || row.GetProperty("DeckSpan").GetInt32() != binding.DeckSpan ||
            row.GetProperty("FirstDeckMesh").GetInt32() != binding.FirstDeckMesh ||
            !JsonNode.DeepEquals(JsonNode.Parse(placement.GetRawText()), JsonSerializer.SerializeToNode(
                ClassicSourceGroundTextures98.RawFixedTrack98.Shape(key, name, source.Spans,
                    baseAnchors.Select(Rotary.Unqualify).Concat(attached).ToArray(), config, Rotary.Kind))))
            throw new InvalidDataException("Installed rotary deck, outlets or node mapping differ from the authored members.");
        return new(binding.DeckSpan, binding.FirstDeckMesh, source.Angles, source.Opening, source.CenterOnCell,
            source.AmbientOnly, motion);

        int ReadMember(string reference, string? member, List<ClassicStaticIm98.Attachment> anchors,
            List<ClassicRigidImSkeleton98.Bone>? bones = null)
        {
            if (member is null || !reference.Equals(member, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Installed turntable mesh differs from its authored IM path.");
            byte[] bytes = Original(member, ClassicStaticIm98.MaximumMemberBytes);
            return Rotary.ReadGeometry(bytes, member, anchors, default, bones is null ? null : linear,
                animation, bones).Length;
        }

        byte[] Original(string member, int maximum)
        {
            if (!PortableMemberPath98(member))
                throw new InvalidDataException("Invalid original Classic turntable member path.");
            string path = PortablePath98(root, PortableOriginalFolder98(key) + "/" + member);
            UserSessionRegistry93.NoLinks(path);
            return PreparedLocalVehicleStore98.Read(path, maximum);
        }
    }
}
#endif
