#if TRAINZLAB_SURVEYOR_90S1
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;
using RawCompound = TrainzLab.Assets.ClassicSourceGroundTextures98.RawFixedTrack98;
using RawLink = TrainzLab.Assets.ClassicSourceGroundTextures98.RawLinkedCrossing98;
using RawRotary = TrainzLab.Assets.ClassicSourceGroundTextures98.RawRotaryTurntable98;

namespace TrainzLab.Assets;

internal sealed record LocalRigidCompound98(SurveyorCompositeShape98 Shape, uint Rotation,
    DriverCompoundModels98.Entry Model, RawCompound.HeightLimits? HeightLimits,
    LocalRotaryTurntable98? Rotary = null)
{
    internal bool Crossing => Shape.Kind == RawCompound.Crossing;
    internal RawLink.BoundAttachment? AttachedScenery98 { get; init; }

    internal (SurveyorCompositeShape98 Shape, bool[] Rail)? ResolveTrack(SceneAssets assets)
    {
        if (AttachedScenery98 is { } child)
        {
            if (LocalCrossingChild98.Resolve(assets, child) is null) return null;
            var span = Shape.Spans98.Single();
            var declared = LocalBridgeDefinition98.Wire(span.Resource);
            if (LocalCrossingChild98.HasExactRail(assets, declared)) return (Shape, [true]);
            return LocalCrossingChild98.HasExactRail(assets, RawLink.MissingSplineWire)
                ? (Shape.WithSpans98([span with { Resource = RawLink.MissingSpline }]), [true]) : null;
        }
        if (Model.Animation?.LegacyAdjoining98 == true)
            return ResolveLegacyCrossingTracks98(assets);
        if (!Crossing && Rotary is null)
        {
            bool loaded = Shape.Spans98.All(span =>
                assets.SplineAssets.TryGetValue(LocalBridgeDefinition98.Wire(span.Resource), out var spline) &&
                spline.Class == "rail" && assets.HasSplineGeometry98(spline));
            return loaded ? (Shape, Shape.Spans98.Select(_ => true).ToArray()) : null;
        }

        var spans = new SurveyorCompositeSpan98[Shape.Spans98.Count];
        var rails = new bool[spans.Length];
        for (int index = 0; index < spans.Length; index++)
        {
            var span = Shape.Spans98[index];
            var provider = AssetLoader.ResolveClassicCarriedSpline98(assets.SplineAssets, span.Resource, assets.ExternalSplineLod98);
            if (provider is null || provider.Class is not ("rail" or "road") || !provider.Spline ||
                ((Rotary is not null || span.Flags == RawCompound.AdjoiningCrossingFlags) && provider.Class != "rail"))
                return null;
            int colon = provider.Kuid.IndexOf(':');
            if (colon <= 0 || !int.TryParse(provider.Kuid.AsSpan(0, colon), out int packedUser) ||
                !uint.TryParse(provider.Kuid.AsSpan(colon + 1), out uint content))
                throw new InvalidDataException("Invalid installed crossing spline key: " + provider.Kuid);
            var physical = new SurveyorNativeKuid(content, unchecked((uint)packedUser));
            if (physical.User != span.Resource.User || physical.Content != span.Resource.Content ||
                span.Resource.Version != 0 && physical != span.Resource)
                throw new InvalidDataException("Installed crossing spline differs from its declared owner.");
            spans[index] = span with { Resource = physical };
            rails[index] = provider.Class == "rail";
        }
        bool supportedLayout = Rotary is not null || (Model.Animation is null
            ? rails.Contains(true) && rails.Contains(false)
            : rails is [true] && spans[0].Flags == RawCompound.FixedCrossingFlags);
        return supportedLayout ? (Shape.WithSpans98(spans), rails) : null;
    }

    private (SurveyorCompositeShape98 Shape, bool[] Rail)? ResolveLegacyCrossingTracks98(SceneAssets assets)
    {
        if (Shape.Spans98 is not [var road, var rail] ||
            road.Flags != RawCompound.AdjoiningCrossingFlags || rail.Flags != RawCompound.AdjoiningCrossingFlags)
            return null;
        return Matches(road, "road") && Matches(rail, "rail") ? (Shape, new[] { false, true }) : null;

        bool Matches(SurveyorCompositeSpan98 span, string kind) =>
            AssetLoader.ResolveClassicCarriedSpline98(assets.SplineAssets, span.Resource, assets.ExternalSplineLod98)
                is { Spline: true } provider && provider.Class == kind;
    }
}

public static partial class AssetLoader
{
    private static RawLink.BoundAttachment ReadLinkedCrossingAttachment98(string original, string mesh,
        RawLink.Attachment child)
    {
        var members = OriginalMembers(original).ToDictionary(name => name, _ => Array.Empty<byte>(),
            StringComparer.OrdinalIgnoreCase);
        string member = ClassicStaticIm98.ResolveMember(members, mesh, RawCompound.Crossing);
        string path = PortablePath98(original, member);
        UserSessionRegistry93.NoLinks(path);
        var source = PreparedLocalVehicleStore98.Read(path, ClassicStaticIm98.MaximumMemberBytes);
        var anchors = new List<ClassicStaticIm98.Attachment>();
        _ = ClassicStaticIm98.ReadBounded(source, member, ClassicStaticIm98.MaximumMemberBytes,
            CancellationToken.None, anchors, bones: new List<ClassicRigidImSkeleton98.Bone>());
        return RawLink.Bind(child, anchors);
    }

    private static LocalRigidCompound98 ReadLocalRigidCompound98(JsonElement asset, string root,
        SurveyorNativeKuid key, string kind, string name, int firstMesh, IReadOnlyList<MeshData> meshes)
    {
        bool crossing = kind == RawCompound.Crossing;
        var declaration = asset.GetProperty(RawCompound.ManifestField(kind));
        if (declaration.GetProperty("schema").GetString() != RawCompound.PlacementSchema(kind))
            throw new InvalidDataException("Unknown Classic attached-track placement record.");
        string original = PortablePath98(root, PortableOriginalFolder98(key));
        string config = Path.Combine(original, "config.chump");
        if (!File.Exists(config)) config = Path.Combine(original, "config.txt");
        byte[] bytes = PreparedLocalVehicleStore98.Read(config, 1024 * 1024);
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(declaration.GetProperty("configSha256").GetString(),
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Fixed-track config differs from the placement source: " + key);
        var shape = SurveyorCompositeShapes98.ReadShape(declaration.GetProperty("shape"));
        byte[] frame = shape.OriginalObs.ToArray();
        uint tag = RawCompound.PlacementTag(kind);
        if (shape.Kind != kind || shape.Name != name || NativeBytes.U32(frame, 4) != tag ||
            shape.Spans98.Count == 0 || shape.Spans98.Any(span => span.Resource.IsNullResource97f11 ||
                (crossing ? span.Flags is not (RawCompound.AdjoiningCrossingFlags or RawCompound.FixedCrossingFlags) :
                    span.Flags != (kind == RawRotary.Kind ? RawCompound.FixedCrossingFlags : RawCompound.TrackFlags))) ||
            shape.Spans98.Count != SurveyorCompositeObs98.OwnedSpans(frame, key).Length ||
            shape.NodeSlots98.Count != 2 * shape.Spans98.Count)
            throw new InvalidDataException("Fixed-track shape differs from the original native owner: " + key);
        RawCompound.HeightLimits? heightLimits = null;
        LegacyCrossingBell98? bell = null;
        ClassicSourceGroundTextures98.RawCrossingAnimation98.Declaration? motion = null;
        if (crossing)
        {
            var fields = Path.GetFileName(config) == "config.chump"
                ? ClassicSourceGroundTextures98.BinaryConfig(bytes) : ClassicSourceGroundTextures98.TextConfig(bytes);
            var tracks = RawCompound.ReadTracks(fields, crossing: true);
            heightLimits = RawCompound.CrossingHeightLimits(fields);
            motion = ClassicSourceGroundTextures98.RawCrossingAnimation98.Read(fields);
            if (motion?.LegacyTracks is not null) bell = ReadLegacyCrossingBell98(asset, root, key, config, bytes, fields);
            if (!fields.TryGetValue("kind", out var sourceKind) || sourceKind is not RawCompound.Crossing ||
                !shape.Spans98.Select(span => (span.Resource, span.Flags)).SequenceEqual(tracks.Select(track => (track.Resource, track.Flags))) ||
                !shape.NodeSlots98.SequenceEqual(Enumerable.Range(0, shape.NodeSlots98.Count).Select(slot => (uint)slot)))
                throw new InvalidDataException("Rigid crossing layout differs from its original attached-track declarations.");
        }
        float rotation = asset.GetProperty("rotationRadians").GetSingle();
        if (!float.IsFinite(rotation) || rotation < 0)
            throw new InvalidDataException("Invalid fixed-track rotation step.");
        bool hasClip = asset.TryGetProperty(ClassicSourceGroundTextures98.RawCrossingAnimation98.Field, out var clipRow);
        if (hasClip != (motion is not null))
            throw new InvalidDataException("Installed crossing clip differs from its original config declaration.");
        LocalRotaryTurntable98? rotary = kind == RawRotary.Kind
            ? ReadLocalRotaryTurntable98(asset, root, bytes, config, declaration, key, name, meshes.Count)
            : null;
        (DriverCompoundModels98.Part[] parts, DriverCompoundModels98.CrossingAnimation? clip) = motion is { } animation
            ? ReadLocalCrossingAnimation98(clipRow, root, key, animation, firstMesh, meshes, bell)
            : (meshes.Select((mesh, index) => new DriverCompoundModels98.Part(firstMesh + index,
                mesh.Name, null, rotary is not null && index >= rotary.FirstDeckMesh, null)).ToArray(), null);
        return new(shape, BitConverter.SingleToUInt32Bits(rotation), new(kind, name, parts, clip), heightLimits, rotary)
        {
            AttachedScenery98 = motion?.Attachment is { } child
                ? ReadLinkedCrossingAttachment98(original, motion.Mesh, child) : null
        };
    }
}
#endif
