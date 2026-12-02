using System.Globalization;
using System.Text;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    internal static class RawOrdinaryVehicle
    {
        private static readonly HashSet<string> Metadata = new(StringComparer.Ordinal)
        {
            "kuid", "kind", "username", "name", "description", "author", "contact-email", "contact-website",
            "license", "organisation", "trainz-build", "category-class", "category-era", "category-region",
            "category-keyword", "thumbnails", "thumbnail", "region", "origin", "company",
            "kuid-table", "optional-kuid-table", "obsolete-table",
        };
        private static readonly HashSet<string> CarFields = new(StringComparer.Ordinal)
        {
            "engine", "real-engine", "mass", "enginespec", "bogeys", "bogey", "bogey-1", "asset-filename", "mesh-table", "queues",
            ClassicVehicleAudioBanks98.Engine, ClassicVehicleAudioBanks98.Horn,
            "max-coupler-gap", "max-coupler-compression-stress", "max-coupler-expansion-stress", "max-couple-velocity",
        };
        private static readonly HashSet<string> BogeyFields = new(StringComparer.Ordinal)
        {
            "asset-filename", "mesh-table", "direct-drive", "animdist",
        };
        private static readonly HashSet<string> EngineFields = new(StringComparer.Ordinal)
        {
            "motor", "mass", "pressure", "volume", "flowsize", "throttle-power", "dynamic-brake", "throttle-adjustment-rate",
            "asset-filename",
        };

        private static readonly HashSet<string> ProductFields = new(StringComparer.Ordinal)
        {
            "mass", "instance-type", "product-category", "mesh-table", "icon-texture", "allows-mixing", "product-texture",
            "asset-filename",
        };
        private static readonly HashSet<string> CategoryFields = new(StringComparer.Ordinal) { "asset-filename" };
        private static readonly HashSet<string> EngineSoundFields = new(StringComparer.Ordinal)
            { "style", "isramping", "isfading", "speedup" };
        private static readonly HashSet<string> HornFields = new(StringComparer.Ordinal) { "two-part", "three-part" };

        internal sealed record Owner(string Kind, SurveyorNativeKuid Key, string Name, Dictionary<string, object> Config,
            SurveyorNativeKuid? Engine, SurveyorNativeKuid[] Bogeys, bool Powered = false,
            ClassicSourceResourceQueues98.Queue[]? Queues = null, SurveyorNativeKuid? Category = null,
            SurveyorNativeKuid? EngineSound = null, SurveyorNativeKuid? HornSound = null,
            string[]? UnattachedProductMeshes = null)
        {
            internal IEnumerable<SurveyorNativeKuid> Dependencies()
            {
                if (Engine is { } engine) yield return engine;
                foreach (var bogey in Bogeys) yield return bogey;
                foreach (var queue in Queues ?? []) yield return queue.Product;
                if (Category is { } category) yield return category;
                if (EngineSound is { } engineSound) yield return engineSound;
                if (HornSound is { } hornSound) yield return hornSound;
            }
        }

        internal sealed record Source(Owner Owner, Dictionary<string, byte[]> Members, string? Dsid);

        private sealed record Model(string Path, string Sha256, object[] Parts,
            Dictionary<string, ClassicStaticIm98.Attachment> Frames, IReadOnlyList<ClassicRigidImSkeleton98.Bone> Bones);

        private readonly record struct MaterialKey(string Name, string Texture, Vector4 Color, bool DoubleSided,
            string? SourceBindings, ClassicSourceSceneryMaterials98.VehicleFinish? Finish, string? NormalTexture);

        internal static bool IsKind(string kind) => kind is "traincar" or "bogey" or "engine" or "product" || IsConfigOnlyKind(kind) ||
            ClassicVehicleAudioBanks98.IsRole(kind);

        internal static int MemberLimit(string kind, string name)
        {
            if (kind == "engine") return ClassicSourceConsists98.MaximumThumbnailBytes;
            if (ClassicVehicleAudioBanks98.IsRole(kind) && ClassicVehicleAudioBanks98.IsAudioMember(name))
                return ClassicVehicleAudioBanks98.MaximumSampleBytes;
            return ClassicSourceImports98.MaximumMemberBytes;
        }

        internal static bool IsConfigOnlyKind(string kind) => kind == "product-category";

        internal static void ValidateEngineMembers(Source source)
        {
            if (source.Owner.Kind != "engine" || source.Members.Count == 1) return;
            if (source.Owner.Config.GetValueOrDefault("thumbnails") is not Dictionary<string, object> rows)
                throw new InvalidDataException("Raw Classic engine companion files require authored thumbnails: " + source.Owner.Key);

            var thumbnails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var value in rows.Values)
            {
                if (value is not Dictionary<string, object> row || row.GetValueOrDefault("image") is not string image)
                    throw new InvalidDataException("Invalid raw Classic engine thumbnail declaration: " + source.Owner.Key);
                string path = ResolveRelative(image, "");
                if (Path.GetExtension(path).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg"))
                    throw new InvalidDataException("Unsupported raw Classic engine thumbnail file: " + path);
                thumbnails.Add(path);
            }
            foreach (var (path, bytes) in source.Members)
            {
                if (path.Equals("config.chump", StringComparison.OrdinalIgnoreCase)) continue;
                if (!thumbnails.Contains(path) || !ClassicSourceConsists98.IsThumbnailImage(bytes))
                    throw new InvalidDataException("Unsupported raw Classic engine companion file: " + path);
            }
        }

        internal static void ValidateProductTextures(Source source, CancellationToken cancellation)
        {
            if (source.Owner.Kind != "product") return;
            if (source.Owner.UnattachedProductMeshes is { } meshes)
            {
                foreach (string path in meshes)
                    if (!source.Members.ContainsKey(path))
                        throw new InvalidDataException("Missing authored Classic Product mesh: " + path);
            }
            Validate("icon-texture");
            Validate("product-texture");

            void Validate(string tag)
            {
                if (!source.Owner.Config.TryGetValue(tag, out var field)) return;
                if (field is not string texture || string.IsNullOrWhiteSpace(texture))
                    throw new InvalidDataException($"Invalid authored Classic Product {tag}: {source.Owner.Key}");
                string path = ResolveRelative(texture, "");
                if (!source.Members.ContainsKey(path) && path.EndsWith(".texture", StringComparison.OrdinalIgnoreCase))
                    path += ".txt";
                if (!source.Members.ContainsKey(path))
                    throw new InvalidDataException($"Missing authored Classic Product {tag}: {texture}");
                _ = ReadTexture(source.Members, path, cancellation, allowNoTiling: true);
            }
        }

        private static bool IsHornSoundLengthMetadata(object value) =>
            value is Dictionary<string, object> { Count: 1 } extensions &&
            extensions.GetValueOrDefault("sound-length-base") is Dictionary<string, object> lengths &&
            lengths.Count > 0 && lengths.All(entry => entry.Key.StartsWith("sound/", StringComparison.Ordinal) &&
                entry.Key.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) && entry.Value is string seconds &&
                double.TryParse(seconds, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double duration) &&
                duration >= 0 && double.IsFinite(duration));

        internal static Owner ReadOwner(string kind, string configName, byte[] bytes, SurveyorNativeKuid? expected)
        {
            if (kind == "product" && configName.Equals("config.txt", StringComparison.OrdinalIgnoreCase))
                return ReadTextQueueProduct(bytes, expected).Owner;
            if (!configName.Equals("config.chump", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Raw Classic {kind} requires original binary config.chump.");
            var config = BinaryConfig(bytes);
            var key = OwnerKuid(config.GetValueOrDefault("kuid"), expected);
            var native = new SurveyorNativeConfig(bytes);
            if (native.ReadText("kind") != kind || !PreparedFreshNativeStock98.OwnKuid(native, key))
                throw new InvalidDataException("Raw Classic vehicle config differs from its original identity: " + key);

            var fields = kind switch
            {
                "traincar" => CarFields,
                "bogey" => BogeyFields,
                "engine" => EngineFields,
                "product" => ProductFields,
                "product-category" => CategoryFields,
                ClassicVehicleAudioBanks98.Engine => EngineSoundFields,
                ClassicVehicleAudioBanks98.Horn => HornFields,
                _ => throw new InvalidDataException("Unsupported raw Classic vehicle kind: " + kind),
            };
            foreach (var (field, value) in config)
                if (!CheckUnrestrictedField($"Classic {kind}", field == "name" ? "username" : field, value) &&
                    !Metadata.Contains(field) && !fields.Contains(field) &&
                    !(kind == ClassicVehicleAudioBanks98.Horn && field == "extensions" && IsHornSoundLengthMetadata(value)))
                    throw new InvalidDataException($"Raw Classic {kind} {key} field requires another receiver: {field}.");

            // Early builtin bogeys use compact identity and an asset-filename mesh without a build tag.
            bool compactLegacyBogey = kind == "bogey" && config.GetValueOrDefault("kuid") is int &&
                !config.ContainsKey("mesh-table") && config.GetValueOrDefault("asset-filename") is string stem &&
                !string.IsNullOrWhiteSpace(stem);
            if (config.ContainsKey("trainz-build") || kind == "traincar" || (kind == "bogey" && !compactLegacyBogey))
            {
                float build = PreparedElectricVehicle98.Number(native, "trainz-build");
                if (build <= 0 || build > 3.8f)
                    throw new InvalidDataException("Raw Classic vehicle source exceeds its supported build through Trainz 12: " + key);
            }
            string name = Text(config, "username") ?? Text(config, "name") ?? key.ToString();
            if (name.Length is < 1 or > 512 || name.Contains('\0'))
                throw new InvalidDataException("Invalid authored Classic vehicle name: " + key);
            if (ClassicVehicleAudioBanks98.IsRole(kind))
            {
                if (kind == ClassicVehicleAudioBanks98.Engine) _ = ClassicVehicleAudioBanks98.ReadEnginePolicy(native);
                else _ = ClassicVehicleAudioBanks98.ReadHornPolicy(native);
                var sound = new Owner(kind, key, name, config, null, []);
                RequireDeclaredDependencies(sound);
                return sound;
            }
            if (kind is "product" or "product-category")
                return ReadResource(kind, config, native, key, name);
            if (kind == "engine")
            {
                ValidateAssetFilename(kind, config, key);
                _ = PreparedPassiveEngine98.ReadOriginal(bytes, key, key);
                return new(kind, key, name, config, null, []);
            }
            if (kind == "bogey")
            {
                if (RawSpline.Integer(config, "direct-drive") is not (0 or 1))
                    throw new InvalidDataException("Raw Classic bogey has an invalid direct-drive flag: " + key);
                if (config.TryGetValue("animdist", out var distance)) _ = RawSpline.Number(distance, "animdist");
                return new(kind, key, name, config, null, []);
            }
            bool powered = config.TryGetValue("engine", out var engineFlag) && engineFlag is not 0;
            if (powered && PreparedElectricVehicle98.Number(native, "engine") != 1)
                throw new InvalidDataException("Raw Classic traincar requires engine 0 or the supported powered diesel flag 1: " + key);
            if (config.ContainsKey("real-engine") &&
                (!powered || PreparedElectricVehicle98.Number(native, "real-engine") is not (0 or 1)))
                throw new InvalidDataException("Raw Classic real-engine flag requires a basic powered diesel and a binary value: " + key);
            if (PreparedElectricVehicle98.Number(native, "mass") <= 0)
                throw new InvalidDataException("Raw Classic traincar needs a positive original mass: " + key);
            foreach (string field in CarFields)
                if (field.StartsWith("max-", StringComparison.Ordinal) && config.ContainsKey(field) &&
                    PreparedElectricVehicle98.Number(native, field) < 0)
                    throw new InvalidDataException($"Raw Classic traincar {key} has a negative {field}.");

            var engine = native.ReadKuid("enginespec");
            var bogeys = ReadBogeys(config, key);
            var queues = ClassicSourceResourceQueues98.ReadTraincar(native, key);
            if (powered && queues.Length != 0)
                throw new InvalidDataException("Raw Classic resource queues require a passive original TrainCar: " + key);
            var engineSound = ReadSoundRequest(ClassicVehicleAudioBanks98.Engine);
            var hornSound = ReadSoundRequest(ClassicVehicleAudioBanks98.Horn);
            var owner = new Owner(kind, key, name, config, engine, bogeys, powered, queues,
                EngineSound: engineSound, HornSound: hornSound);
            RequireDeclaredDependencies(owner);
            return owner;

            SurveyorNativeKuid? ReadSoundRequest(string role)
            {
                var field = native.Fields.SingleOrDefault(field => field.Name == role);
                if (field is null) return null;
                if (!powered || field.Kind != 13 || field.Value.Length != 8)
                    throw new InvalidDataException($"Raw Classic traincar {key} requires a basic powered diesel and an exact {role} KUID.");
                return native.ReadKuid(role);
            }
        }

        private static void ValidateAssetFilename(string kind, Dictionary<string, object> config, SurveyorNativeKuid key)
        {
            // The legacy asset name is metadata. Artwork has its own authored file references.
            if (config.TryGetValue("asset-filename", out var filename) &&
                (filename is not string text || string.IsNullOrWhiteSpace(text) || text.Any(char.IsControl)))
                throw new InvalidDataException($"Raw Classic {kind} {key} has invalid asset-filename text.");
        }

        internal static (Owner Owner, float Mass) ReadTextQueueProduct(byte[] bytes, SurveyorNativeKuid? expected)
        {
            var config = TextConfig(bytes);
            var key = Kuid(config.GetValueOrDefault("kuid"));
            if ((expected is { } container && key != NormalizeKey(container)) || Text(config, "kind") != "product")
                throw new InvalidDataException("Classic Product config.txt differs from its original identity: " + key);
            foreach (var (field, value) in config)
            {
                if (!CheckUnrestrictedField("Classic product", field == "name" ? "username" : field, value) &&
                    !Metadata.Contains(field) && !ProductFields.Contains(field) &&
                    !(field.StartsWith("string-table-", StringComparison.Ordinal) && value is Dictionary<string, object> { Count: 0 }))
                    throw new InvalidDataException($"Classic product {key} field requires another receiver: {field}.");
            }
            ValidateAssetFilename("product", config, key);

            float build = RawSpline.Number(config.GetValueOrDefault("trainz-build"), "trainz-build");
            float mass = RawSpline.Number(config.GetValueOrDefault("mass"), "mass");
            string name = Text(config, "username") ?? Text(config, "name") ?? key.ToString();
            if (build <= 0 || build > 3.8f || mass < 0 || name.Length is < 1 or > 512 || name.Contains('\0'))
                throw new InvalidDataException("Invalid Classic Product build, mass or name: " + key);
            if (Text(config, "instance-type") != "instance" || config.ContainsKey("product-texture") ||
                RawSpline.Integer(config, "allows-mixing") is not (0 or 1) ||
                config.GetValueOrDefault("mesh-table") is not Dictionary<string, object> { Count: >= 1 and <= byte.MaxValue } slots)
                throw new InvalidDataException("Classic Product config.txt requires an instance mesh table for an empty unattached queue: " + key);

            var meshes = new List<string>(slots.Count);
            foreach (var (slot, value) in slots)
            {
                if (value is not Dictionary<string, object> fields || fields.Keys.Any(field => field != "mesh") ||
                    Text(fields, "mesh") is not { Length: > 0 } mesh || !mesh.EndsWith(".im", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"Classic text Product {key} has an unsupported instance mesh slot: {slot}.");
                meshes.Add(SourcePath(mesh));
            }

            if (config.TryGetValue("obsolete-table", out var table))
            {
                if (table is not Dictionary<string, object> aliases)
                    throw new InvalidDataException("Invalid Classic Product obsolete table: " + key);
                config["obsolete-table"] = aliases.ToDictionary(entry => entry.Key,
                    entry => (object)Kuid(entry.Value), StringComparer.Ordinal);
            }

            var category = Kuid(config.GetValueOrDefault("product-category"));
            var owner = new Owner("product", key, name, config, null, [], Category: category, UnattachedProductMeshes: meshes.ToArray());
            RequireDeclaredDependencies(owner);
            return (owner, mass);
        }

        private static Owner ReadResource(string kind, Dictionary<string, object> config,
            SurveyorNativeConfig native, SurveyorNativeKuid key, string name)
        {
            if (config.GetValueOrDefault("kuid") is not SurveyorNativeKuid exact || exact != key)
                throw new InvalidDataException("Raw Classic resource requires its full original KUID in config: " + key);
            ValidateAssetFilename(kind, config, key);

            SurveyorNativeKuid? category = null;
            if (kind == "product")
            {
                if (config.TryGetValue("allows-mixing", out var mixing) && mixing is not 0)
                    throw new InvalidDataException($"Raw Classic product {key} field requires another receiver: allows-mixing.");
                if (Text(config, "instance-type") != "resource" || config.TryGetValue("mesh-table", out var table) &&
                    table is not Dictionary<string, object> { Count: 0 })
                    throw new InvalidDataException("Raw Classic Product requires a resource-only source without item-mesh geometry: " + key);
                if (PreparedElectricVehicle98.Number(native, "mass") < 0)
                    throw new InvalidDataException("Raw Classic Product has a negative authored unit mass: " + key);
                if (config.ContainsKey("product-category"))
                {
                    category = native.ReadKuid("product-category");
                    if (category.Value.IsNullResource97f11)
                        throw new InvalidDataException("Raw Classic Product has an empty original category reference: " + key);
                }
            }
            var owner = new Owner(kind, key, name, config, null, [], Category: category);
            RequireDeclaredDependencies(owner);
            return owner;
        }

        private static void RequireDeclaredDependencies(Owner owner)
        {
            var declared = Dependencies(owner.Config, "kuid-table").Concat(Dependencies(owner.Config, "optional-kuid-table"));
            var exact = owner.Dependencies().Select(key => key.ToString()).ToHashSet(StringComparer.Ordinal);
            if (declared.Any(dependency => !exact.Contains(dependency)))
                throw new InvalidDataException("Raw Classic vehicle source declares an unsupported dependency: " + owner.Key);
        }

        private static SurveyorNativeKuid[] ReadBogeys(Dictionary<string, object> config, SurveyorNativeKuid key)
        {
            if (config.TryGetValue("bogeys", out var value))
            {
                if (config.ContainsKey("bogey") || config.ContainsKey("bogey-1") ||
                    value is not Dictionary<string, object> rows || rows.Count is < 1 or > 2)
                    throw new InvalidDataException("Ambiguous or unsupported raw Classic bogey declarations: " + key);
                var requests = new SurveyorNativeKuid[rows.Count];
                for (int i = 0; i < requests.Length; i++)
                {
                    if (rows.GetValueOrDefault(i.ToString(CultureInfo.InvariantCulture)) is not Dictionary<string, object> row ||
                        row.Keys.Any(field => field is not ("bogey" or "reversed")) ||
                        RawSpline.Integer(row, "reversed") is not (0 or 1))
                        throw new InvalidDataException("Expected an ordinal raw Classic bogey declaration and optional binary reversed flag: " + key);
                    requests[i] = ReadReference(row.GetValueOrDefault("bogey"), $"bogeys.{i}.bogey");
                }
                return requests.Length == 1 ? [requests[0], requests[0]] : requests;
            }
            var first = ReadReference(config.GetValueOrDefault("bogey"), "bogey");
            return [first, config.TryGetValue("bogey-1", out var second) ? ReadReference(second, "bogey-1") : first];

            SurveyorNativeKuid ReadReference(object? reference, string field)
            {
                if (reference is not int content) return Kuid(reference);
                if (content >= 0 && config.GetValueOrDefault("kuid-table") is Dictionary<string, object> table)
                {
                    var matches = table.Values.Select(Kuid).Where(candidate => candidate.Content == (uint)content).Distinct().ToArray();
                    if (matches.Length == 1) return matches[0];
                }
                throw new InvalidDataException($"Raw Classic {field} has no unique original dependency KUID: {key}.");
            }
        }

        internal static bool DeclaresObsolete(Owner owner, SurveyorNativeKuid requested) =>
            owner.Config.GetValueOrDefault("obsolete-table") is Dictionary<string, object> aliases &&
            aliases.Values.Any(value => value is SurveyorNativeKuid key && key == requested);

        private static Source? SelectProvider(IReadOnlyDictionary<SurveyorNativeKuid, Source> sources,
            SurveyorNativeKuid requested, string kind, bool allowObsolete = false)
        {
            if (sources.TryGetValue(requested, out var exact))
                return exact.Owner.Kind == kind ? exact : null;
            bool allowBaseRevision = kind == "bogey" && requested.Version == 0;
            if (!allowObsolete && !allowBaseRevision) return null;

            Source? selected = null;
            foreach (var candidate in sources.Values)
            {
                var physical = candidate.Owner.Key;
                if (candidate.Owner.Kind != kind) continue;

                // ANG1's registry (0x81aa74) resolves an authored base bogey KUID to
                // its installed physical revision. Keep both identities in the manifest.
                bool matches = allowBaseRevision
                    ? physical.User == requested.User && physical.Content == requested.Content
                    : DeclaresObsolete(candidate.Owner, requested);
                if (!matches) continue;
                if (selected is not null)
                    throw new InvalidDataException(allowBaseRevision
                        ? $"Classic {kind} {requested} has ambiguous same-family providers."
                        : $"Classic {kind} {requested} has ambiguous obsolete providers.");
                selected = candidate;
            }
            return selected;
        }

        internal static void ValidateSelection(IReadOnlyDictionary<SurveyorNativeKuid, Source> sources)
        {
            var used = new HashSet<SurveyorNativeKuid>();
            var missing = new HashSet<string>(StringComparer.Ordinal);
            foreach (var source in sources.Values)
            {
                if (source.Owner.Engine is not { } engine) continue;
                Require(engine, "engine", allowObsolete: !source.Owner.Powered);
                if (source.Owner.EngineSound is { } engineSound) Require(engineSound, ClassicVehicleAudioBanks98.Engine);
                if (source.Owner.HornSound is { } hornSound) Require(hornSound, ClassicVehicleAudioBanks98.Horn);
                foreach (var request in source.Owner.Bogeys) Require(request, "bogey");
                foreach (var queue in source.Owner.Queues ?? [])
                {
                    if (Require(queue.Product, "product", allowObsolete: true) is not { } product) continue;
                    if (product.Owner.UnattachedProductMeshes is not null &&
                        (queue.InitialCount != 0 || queue.AttachmentPoints is not null || queue.HasExplicitFilter))
                        throw new InvalidDataException($"Classic text Product {product.Owner.Key} requires an empty unattached queue with one default Product.");
                    if (product.Owner.Category is { } category)
                    {
                        if (queue.InitialCount != 0 || sources.ContainsKey(category)) Require(category, "product-category");
                    }
                    else if (queue.InitialCount != 0)
                        missing.Add($"{source.Owner.Key}/{queue.Name} initial Product {queue.Product} needs an authored category");
                }

                Source? Require(SurveyorNativeKuid key, string kind, bool allowObsolete = false)
                {
                    if (SelectProvider(sources, key, kind, allowObsolete) is { } provider)
                    {
                        used.Add(provider.Owner.Key);
                        return provider;
                    }
                    missing.Add($"{source.Owner.Key} needs exact {kind} {key}");
                    return null;
                }
            }
            if (missing.Count != 0)
                throw new InvalidDataException("Classic vehicle dependencies must accompany the traincar: " +
                    string.Join("; ", missing.Order(StringComparer.Ordinal)));
            foreach (var source in sources.Values)
                if (source.Owner.Kind != "traincar" && !used.Contains(source.Owner.Key))
                    throw new InvalidDataException("Classic vehicle dependency has no included traincar owner: " + source.Owner.Key);
        }

        internal static Package Prepare(Source body, IReadOnlyDictionary<SurveyorNativeKuid, Source> source,
            int remainingBytes, CancellationToken cancellation)
        {
            var owner = body.Owner;
            var engineKey = owner.Engine!.Value;
            var engine = SelectProvider(source, engineKey, "engine", allowObsolete: !owner.Powered)
                ?? throw new InvalidDataException($"Classic traincar {owner.Key} needs exact engine {engineKey}.");
            byte[] engineConfig = engine.Members["config.chump"];
            if (owner.Powered)
            {
                if (engine.Owner.Config.GetValueOrDefault("kuid") is not SurveyorNativeKuid exact || exact != engineKey)
                    throw new InvalidDataException("Raw Classic diesel requires a complete exact KUID in its Engine config: " + engineKey);
                _ = PreparedPassiveEngine98.ReadOriginal(engineConfig, engineKey, engineKey, diesel: true);
            }
            var trucks = owner.Bogeys.Select(requested => SelectProvider(source, requested, "bogey")
                ?? throw new InvalidDataException($"Classic traincar {owner.Key} needs exact bogey {requested}.")).ToArray();
            var key = owner.Key;
            string label = FormattableString.Invariant($"{key.User}-{key.Content}-{key.Version}");
            string folder = "vehicles/" + label;
            var prepared = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            var provenance = new Dictionary<string, object>(StringComparer.Ordinal);
            Retain("body", body);
            Retain("engine", engine);
            for (int i = 0; i < trucks.Length; i++) Retain("bogey-" + i, trucks[i]);

            var meshes = new List<(ClassicStaticIm98.Part Geometry, int MaterialIndex, string Name)>();
            var materialRows = new List<object>();
            var materialIds = new Dictionary<MaterialKey, int>();
            var preparedTextures = new HashSet<string>(StringComparer.Ordinal);
            using var bumpBank = new MemoryStream();
            using var bumpWriter = new BinaryWriter(bumpBank);
            int remainingDropRows = 4 * MiB / 8;
            long meshExtent = 16;
            var shadows = new List<object>();
            var bodyMeshes = MeshPaths(body, allowShadow: !owner.Powered);
            RetainShadow("body", body, bodyMeshes.Shadow);
            string bodyPath = bodyMeshes.Visible;
            var bodyModel = ConvertModel(body, bodyPath, key + "/body/" + bodyPath);
            if (bodyModel.Frames.Keys.Any(name => name.StartsWith("a.bog", StringComparison.OrdinalIgnoreCase) && name is not ("a.bog0" or "a.bog1")))
                throw new InvalidDataException("Raw Classic traincar requires exactly two original bogey mounts: " + key);
            float front = Frame(bodyModel, "a.limfront").Position[2], rear = -Frame(bodyModel, "a.limback").Position[2];
            if (front <= 0 || rear <= 0)
                throw new InvalidDataException("Original Classic coupler positions must straddle the body origin: " + key);
            var productQueues = new List<Dictionary<string, object>>();
            foreach (var queue in owner.Queues ?? [])
            {
                if (queue.AttachmentPoints?.Any(name => !bodyModel.Frames.ContainsKey(name)) == true)
                    throw new InvalidDataException($"Raw Classic traincar {key} lacks an original attachment point for {queue.Name}.");
                var product = SelectProvider(source, queue.Product, "product", allowObsolete: true)
                    ?? throw new InvalidDataException($"Classic traincar {owner.Key} needs exact product {queue.Product}.");
                int ordinal = productQueues.Count;
                Retain("product-" + ordinal, product);
                if (product.Owner.Category is { } category && source.TryGetValue(category, out var categorySource))
                    Retain("product-category-" + ordinal, categorySource);
                productQueues.Add(queue.Describe(product.Owner.Key, product.Owner.Category));
            }
            var firstSeat = Frame(bodyModel, "a.bog0");
            var secondSeat = Frame(bodyModel, "a.bog1");
            if (firstSeat.Position[2] <= secondSeat.Position[2] || firstSeat.Position[2] > front || secondSeat.Position[2] < -rear)
                throw new InvalidDataException("Original Classic bogey seats must follow the body order between its couplers: " + key);
            var bogeys = new object[trucks.Length];
            for (int i = 0; i < trucks.Length; i++)
            {
                var truck = trucks[i];
                var truckMeshes = MeshPaths(truck, allowShadow: !owner.Powered);
                RetainShadow("bogey-" + i, truck, truckMeshes.Shadow);
                var truckModel = ConvertModel(truck, truckMeshes.Visible, key + "/bogey/" + i, allowSkeleton: true);
                var animation = ClassicRigidImSkeleton98.Animation(truck.Owner.Key.ToString(), truck.Owner.Config,
                    truck.Members, truckModel.Bones);
                int? reversed = null;
                if (owner.Config.GetValueOrDefault("bogeys") is Dictionary<string, object> declarations &&
                    declarations.GetValueOrDefault((declarations.Count == 1 ? 0 : i).ToString(CultureInfo.InvariantCulture)) is Dictionary<string, object> mount &&
                    mount.ContainsKey("reversed"))
                    reversed = RawSpline.Integer(mount, "reversed");
                var ground = new List<float[]>();
                while (truckModel.Frames.TryGetValue("a.ground" + ground.Count, out var point))
                    ground.Add([point.Position[0], -point.Position[2], point.Position[1]]);
                // ANG1 0x54c78c enumerates only a.ground%d for this contact list.
                // The compact static PM can also retain its separate identity mount in the original mesh.
                var truckConfig = truck.Owner.Config;
                bool hasLegacyOrigin = !owner.Powered && animation is null && truckModel.Bones.Count == 0 &&
                    truckModel.Path.EndsWith(".pm", StringComparison.OrdinalIgnoreCase) &&
                    truckConfig.GetValueOrDefault("kuid") is int && !truckConfig.ContainsKey("trainz-build") &&
                    !truckConfig.ContainsKey("mesh-table") && !truckConfig.ContainsKey("animdist") &&
                    !truckConfig.ContainsKey("direct-drive") &&
                    truckModel.Frames.TryGetValue("a.bog0", out var origin) && origin.Position.All(value => value == 0) &&
                    origin.Orientation.AsSpan().SequenceEqual([1f, 0, 0, 0, 1, 0, 0, 0, 1]);
                if (ground.Count + (hasLegacyOrigin ? 1 : 0) != truckModel.Frames.Count)
                    throw new InvalidDataException("Raw Classic bogey has a noncontiguous or unsupported attachment: " + truck.Owner.Key);
                var seat = i == 0 ? firstSeat : secondSeat;
                bogeys[i] = new
                {
                    requested = Wire(owner.Bogeys[i]), source = Wire(truck.Owner.Key), attachmentGl = seat.Position,
                    orientationTrainz = seat.Orientation, sourceMesh = truckModel.Path, sourceMeshSha256 = truckModel.Sha256,
                    bones = truckModel.Bones.Select(bone => new { name = bone.Name, parent = bone.Parent,
                        translation = bone.Translation, quaternion = bone.Quaternion }), groundTrainz = ground, parts = truckModel.Parts,
                    animation = animation is null ? null : "anim.kin", directDrive = RawSpline.Integer(truck.Owner.Config, "direct-drive"),
                    animationDistanceM = animation?.Distance ?? 0, animationFrames = animation?.Frames ?? 0,
                    animationSha256 = animation?.Sha256, reversed,
                };
            }
            if (meshExtent + bumpBank.Length > remainingBytes)
                throw new InvalidDataException("Classic vehicle geometry exceeds the remaining prepared package limit.");
            var meshBank = ClassicStaticIm98.Pack(meshes);
            Add("meshes.bin", meshBank);
            var bodyConfig = new SurveyorNativeConfig(body.Members["config.chump"]);
            var manifest = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["schema"] = "trainzlab-local-vehicle-preparation/2", ["kuid"] = Wire(key), ["name"] = owner.Name,
                ["massKg"] = PreparedElectricVehicle98.Number(bodyConfig, "mass"), ["enginespec"] = Wire(engineKey),
                ["engineConfigSha256"] = Hash(engineConfig),
                ["origin"] = Text(owner.Config, "origin") ?? "", ["company"] = Text(owner.Config, "company") ?? "",
                ["description"] = Text(owner.Config, "description") ?? "", ["materials"] = materialRows, ["meshesSha256"] = Hash(meshBank),
                ["bodyLevels"] = new[] { new { threshold = 0, source = bodyModel.Path, sourceMeshSha256 = bodyModel.Sha256, parts = bodyModel.Parts } },
                ["bogeys"] = bogeys, ["frontCouplerM"] = front, ["rearCouplerM"] = rear,
                ["nativePlacement"] = PreparedFreshNativeStock98.Placement, ["sources"] = provenance,
            };
            if (owner.Powered) manifest.Add("powered", true);
            else manifest.Add("engineProvider", Wire(engine.Owner.Key));
            if (productQueues.Count != 0) manifest.Add("productQueues", productQueues);
            if (shadows.Count != 0) manifest.Add("shadows", shadows);
            if (owner.EngineSound is { } engineSound) AddSound("engineSound", source[engineSound], true);
            if (owner.HornSound is { } hornSound) AddSound("hornSound", source[hornSound], false);
            if (bumpBank.Length != 0)
            {
                byte[] tangents = bumpBank.ToArray();
                Add("bump_tangents.bin", tangents);
                manifest.Add("bumpTangentsSha256", Hash(tangents));
            }
            var description = JsonSerializer.SerializeToUtf8Bytes(manifest);
            if (description.Length > 4 * MiB)
                throw new InvalidDataException("Raw Classic vehicle preparation manifest exceeds 4 MiB.");
            Add("vehicle.json", description);
            return new(prepared, [new(key.User, key.Content, key.Version, owner.Name, "traincar", folder, folder, [])]);

            void Add(string name, byte[] bytes)
            {
                cancellation.ThrowIfCancellationRequested();
                if (bytes.Length > remainingBytes || prepared.Count >= ClassicSourceImports98.MaximumMembers)
                    throw new InvalidDataException("Classic vehicle exceeds the remaining prepared package limits.");
                remainingBytes -= bytes.Length;
                prepared.Add(folder + "/" + name, bytes);
            }

            void AddSound(string property, Source sound, bool engineBank)
            {
                string role = sound.Owner.Kind;
                var config = new SurveyorNativeConfig(sound.Members["config.chump"]);
                var hornMode = engineBank ? ClassicHornMode98.OneShot : ClassicVehicleAudioBanks98.ReadHornPolicy(config);
                var members = engineBank ? ClassicVehicleAudioBanks98.ReadEngineMembers(sound.Members.Keys)
                    : ClassicVehicleAudioBanks98.ReadHornMembers(sound.Members.Keys, hornMode);
                if (engineBank && members.Values.Sum(name => (long)sound.Members[name].Length) > ClassicVehicleAudioBanks98.MaximumEngineBytes)
                    throw new InvalidDataException("Authored EngineSoundSpec exceeds the PCM bank size limit: " + sound.Owner.Key);
                var samples = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var (clip, member) in members)
                {
                    cancellation.ThrowIfCancellationRequested();
                    byte[] bytes = sound.Members[member];
                    var (frames, channels, sampleRate) = ClassicVehicleAudioBanks98.ReadSourcePcm(bytes, member, engineBank);
                    samples.Add(clip, new { file = $"original/{role}/{member}", sha256 = Hash(bytes), frames, channels, sampleRate });
                }
                if (hornMode == ClassicHornMode98.TwoPart &&
                    !AudioEngine.MatchesPreparedHornQueue98(sound.Members[members["start"]], sound.Members[members["loop"]]))
                    throw new InvalidDataException("Authored two-part horn attack and sustain PCM formats differ.");
                Retain(role, sound);
                manifest.Add(property, new { kuid = Wire(sound.Owner.Key), samples });
            }

            void RetainShadow(string role, Source original, string? path)
            {
                if (path is not null) shadows.Add(new { role, source = path, sourceMeshSha256 = Hash(original.Members[path]) });
            }

            void Retain(string role, Source original)
            {
                var pins = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var (path, bytes) in original.Members.OrderBy(item => item.Key, StringComparer.Ordinal))
                {
                    string name = path.Equals("config.chump", StringComparison.OrdinalIgnoreCase) ? "config.chump" : path;
                    Add("original/" + role + "/" + name, bytes);
                    pins.Add(name, new { bytes = bytes.Length, sha256 = Hash(bytes) });
                }
                provenance.Add(role, new { kuid = Wire(original.Owner.Key), kind = original.Owner.Kind, dsid = original.Dsid, members = pins });
            }

            Model ConvertModel(Source original, string path, string prefix, bool allowSkeleton = false)
            {
                var frames = new List<ClassicStaticIm98.Attachment>();
                byte[] sourceMesh = original.Members[path];
                int budget = Math.Min(remainingBytes - (int)bumpBank.Length, ClassicStaticIm98.MaximumMemberBytes) - (int)meshExtent;
                List<ClassicRigidImSkeleton98.Bone>? bones = allowSkeleton ? [] : null;
                var geometry = ClassicStaticIm98.ReadBounded(sourceMesh, path, budget, cancellation, frames,
                    allowTangents: true, bones: bones, retainProgressive: true);
                var rest = (bones ?? []).ToDictionary(bone => bone.Name, StringComparer.Ordinal);
                var indexed = new Dictionary<string, ClassicStaticIm98.Attachment>(StringComparer.Ordinal);
                foreach (var frame in frames)
                    if (!indexed.TryAdd(frame.Name, frame))
                        throw new InvalidDataException("Repeated raw Classic vehicle attachment: " + frame.Name);
                var materials = new ClassicSourceSceneryMaterials98(original.Members, cancellation);
                var parts = new object[geometry.Length];
                for (int i = 0; i < geometry.Length; i++)
                {
                    var part = geometry[i];
                    var material = materials.AddVehicle(part.Material.Span, path);
                    string name = prefix + "/" + material.Name;
                    var partRow = new Dictionary<string, object?>(StringComparer.Ordinal)
                    {
                        ["meshId"] = meshes.Count, ["mesh"] = name, ["parent"] = part.Parent, ["railyard"] = material.Terms,
                    };
                    if (part.Parent is { } parent)
                    {
                        if (!rest.TryGetValue(parent, out var bone))
                            throw new InvalidDataException("Raw Classic bogey part names an absent original SKEL bone: " + parent);
                        partRow.Add("restTrainz", bone.RestRow());
                    }
                    if (material.NormalTexture is not null)
                    {
                        var bump = ClassicSourceVehicleTangents98.Prepare(part, name, remainingDropRows, cancellation);
                        part = bump.Geometry;
                        var tangents = part.Tangents!;
                        long tangentBytes = tangents.Length * 4L;
                        if (bumpBank.Length + tangentBytes > ClassicStaticIm98.MaximumMemberBytes ||
                            bumpBank.Length + tangentBytes + meshExtent > remainingBytes)
                            throw new InvalidDataException("Classic vehicle exceeds the prepared bump tangent limit.");
                        partRow.Add("bumpTangents", new { offset = (int)bumpBank.Length, count = tangents.Length / 3 });
                        if (bump.Dropped is not null)
                        {
                            remainingDropRows -= bump.Dropped.Length;
                            partRow.Add("sourceZeroAreaTriangles", bump.Dropped);
                        }
                        foreach (float tangent in tangents) bumpWriter.Write(tangent);
                    }
                    else if (part.Tangents is not null)
                        throw new InvalidDataException("Raw Classic vehicle tangents require a matching original normal map: " + name);
                    meshExtent += 20 + Encoding.UTF8.GetByteCount(name) + 4L * (part.Vertices.Length + (long)part.Indices.Length);
                    if (meshExtent + bumpBank.Length > remainingBytes || meshExtent > ClassicStaticIm98.MaximumMemberBytes ||
                        meshes.Count >= ClassicStaticIm98.MaximumParts)
                        throw new InvalidDataException("Raw Classic vehicle exceeds the prepared geometry limits.");
                    parts[i] = partRow;
                    string? sourceKey = material.SourceBindings is null ? null : JsonSerializer.Serialize(material.SourceBindings);
                    var materialKey = new MaterialKey(material.Name, material.Texture, material.Color, material.DoubleSided,
                        sourceKey, material.Finish, material.NormalTexture);
                    if (!materialIds.TryGetValue(materialKey, out int id))
                    {
                        id = materialRows.Count;
                        materialIds.Add(materialKey, id);
                        var color = material.Color;
                        var row = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["id"] = id, ["name"] = material.Name, ["texture"] = material.Texture,
                            ["baseColor"] = new[] { color.X, color.Y, color.Z, color.W }, ["doubleSided"] = material.DoubleSided,
                        };
                        if (material.SourceBindings is not null) row.Add("sourceBindings", material.SourceBindings);
                        if (material.Finish is not null) row.Add("finish", material.Finish.PortableRow());
                        if (material.NormalTexture is not null) row.Add("normalTexture", material.NormalTexture);
                        materialRows.Add(row);
                    }
                    meshes.Add((part, id, name));
                }
                foreach (var (texturePath, image) in materials.Textures)
                    if (preparedTextures.Add(texturePath)) Add(texturePath, image);
                if (rest.Count > 0 && !geometry.Any(part => part.Parent is not null))
                    throw new InvalidDataException("Raw Classic bogey SKEL has no rigid GEOM parent: " + path);
                return new(path, Hash(sourceMesh), parts, indexed, bones ?? []);
            }
        }

        private static ClassicStaticIm98.Attachment Frame(Model model, string name) =>
            model.Frames.TryGetValue(name, out var frame) ? frame :
                throw new InvalidDataException($"Raw Classic traincar mesh {model.Path} has no original {name} attachment.");

        private static (string Visible, string? Shadow) MeshPaths(Source source, bool allowShadow)
        {
            var config = source.Owner.Config;
            bool body = source.Owner.Kind == "traincar";
            string path;
            if (config.TryGetValue("mesh-table", out var value))
            {
                if (value is not Dictionary<string, object> slots ||
                    (slots.Count != 1 && !(allowShadow && body && slots.Count == 2 && slots.ContainsKey("shadow"))) ||
                    slots.GetValueOrDefault("default") is not Dictionary<string, object> slot ||
                    slot.Keys.Any(field => field is not ("mesh" or "auto-create") &&
                        !(source.Owner.Kind == "bogey" && field is "anim" or "animation")) ||
                    RawSpline.Integer(slot, "auto-create", 1) != 1)
                    throw new InvalidDataException("Raw Classic vehicle needs a single ordinary visible default mesh: " + source.Owner.Key);
                path = SourcePath(Text(slot, "mesh") ?? "");
            }
            else
            {
                string stem = SourcePath(Text(config, "asset-filename") ?? "");
                string[] roots = source.Owner.Kind == "traincar" && !stem.Contains('/') ? [stem, $"{stem}_body/{stem}_body"] : [stem];
                string[] matches = roots.SelectMany(root => new[] { root + ".im", root + ".pm" })
                    .Where(source.Members.ContainsKey).ToArray();
                if (matches.Length != 1)
                    throw new InvalidDataException("Raw Classic vehicle asset-filename must select one original IM or PM: " + source.Owner.Key);
                path = matches[0];
            }
            if ((!path.EndsWith(".im", StringComparison.OrdinalIgnoreCase) && !path.EndsWith(".pm", StringComparison.OrdinalIgnoreCase)) ||
                !source.Members.ContainsKey(path))
                throw new InvalidDataException("Raw Classic vehicle is missing its original IM or PM member: " + path);
            string? shadow = allowShadow ? ShadowMember(config, body, path, source.Members.ContainsKey) : null;
            foreach (string name in source.Members.Keys)
                if (!name.Equals(path, StringComparison.OrdinalIgnoreCase) &&
                    !name.Equals(shadow, StringComparison.OrdinalIgnoreCase) &&
                    !name.Equals("config.chump", StringComparison.OrdinalIgnoreCase) &&
                    !(source.Owner.Kind == "bogey" && name == "anim.kin") &&
                    Path.GetExtension(name).ToLowerInvariant() is not (".bmp" or ".png" or ".tga" or ".texture" or ".jpg" or ".jpeg") &&
                    !name.EndsWith(".texture.txt", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Unsupported raw Classic vehicle payload: " + name);
            string ActualName(string relative) => source.Members.Keys.Single(name =>
                name.Equals(relative, StringComparison.OrdinalIgnoreCase));
            return (ActualName(path), shadow is null ? null : ActualName(shadow));
        }

        private static string? ShadowMember(Dictionary<string, object> config, bool body, string visible,
            Func<string, bool> hasMember)
        {
            if (body && config.GetValueOrDefault("mesh-table") is Dictionary<string, object> slots &&
                slots.TryGetValue("shadow", out var declaration))
            {
                if (slots.Count != 2 || slots.GetValueOrDefault("default") is not Dictionary<string, object> primary ||
                    primary.Keys.Any(field => field is not ("mesh" or "auto-create")) ||
                    RawSpline.Integer(primary, "auto-create", 1) != 1 ||
                    !string.Equals(SourcePath(Text(primary, "mesh") ?? ""), visible, StringComparison.OrdinalIgnoreCase) ||
                    declaration is not Dictionary<string, object> { Count: 1 } slot ||
                    Text(slot, "mesh") is not { Length: > 0 } reference)
                    throw new InvalidDataException("Classic passive body shadow requires a separate mesh-only slot.");
                string member = SourcePath(reference);
                if (string.Equals(member, visible, StringComparison.OrdinalIgnoreCase) ||
                    Path.GetExtension(member).ToLowerInvariant() is not (".im" or ".pm") || !hasMember(member))
                    throw new InvalidDataException("Classic passive body is missing its separate authored shadow mesh: " + member);
                return member;
            }

            // The compact BogeySpec constructs this second PM path separately from the visible PM at ANG1 0x5c7b60.
            if (!body && !config.ContainsKey("mesh-table") && !config.ContainsKey("trainz-build") &&
                !config.ContainsKey("animdist") && !config.ContainsKey("direct-drive") && !hasMember("anim.kin") &&
                Text(config, "asset-filename") is { Length: > 0 } stem && !stem.Contains('/') && !stem.Contains('\\') &&
                visible.Equals(stem + ".pm", StringComparison.OrdinalIgnoreCase))
            {
                string member = $"{stem}_shadow/{stem}_shadow.pm";
                if (hasMember(member)) return member;
            }
            return null;
        }

        internal static void ValidatePreparedShadows(string directory, JsonElement row, bool powered)
        {
            if (!row.TryGetProperty("shadows", out var shadows)) return;
            if (powered || shadows.GetArrayLength() is < 1 or > 3)
                throw new InvalidDataException("Prepared Classic shadows require a passive body and original static roles.");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var shadow in shadows.EnumerateArray())
            {
                string role = PreparedLocalVehicleStore98.Text(shadow, "role");
                if (role is not ("body" or "bogey-0" or "bogey-1") || !seen.Add(role))
                    throw new InvalidDataException("Invalid or repeated prepared Classic shadow owner: " + role);
                bool body = role == "body";
                var visibleRow = body ? row.GetProperty("bodyLevels").EnumerateArray().Single() :
                    row.GetProperty("bogeys")[role == "bogey-0" ? 0 : 1];
                if (!body && visibleRow.GetProperty("animation").ValueKind != JsonValueKind.Null)
                    throw new InvalidDataException("Prepared animated bogey requires a separate shadow receiver.");
                string visible = PreparedLocalVehicleStore98.Text(visibleRow, body ? "source" : "sourceMesh");
                byte[] config = PreparedElectricVehicle98.ReadMember(directory, row, role, "config.chump", MiB);
                var fields = BinaryConfig(config);
                var members = row.GetProperty("sources").GetProperty(role).GetProperty("members");
                string? authored = ShadowMember(fields, body, visible, member => members.TryGetProperty(member.ToLowerInvariant(), out _));
                string path = PreparedLocalVehicleStore98.Text(shadow, "source");
                if (Text(fields, "kind") != (body ? "traincar" : "bogey") || authored is null ||
                    !string.Equals(path, authored, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Prepared Classic shadow differs from its authored mesh role: " + role);
                byte[] sourceMesh = PreparedElectricVehicle98.ReadMember(directory, row, role, path, ClassicStaticIm98.MaximumMemberBytes);
                if (Hash(sourceMesh) != PreparedLocalVehicleStore98.Text(shadow, "sourceMeshSha256"))
                    throw new InvalidDataException("Prepared Classic shadow hash differs from its original mesh: " + role);
                var attachments = new List<ClassicStaticIm98.Attachment>();
                _ = ClassicStaticIm98.ReadBounded(sourceMesh, path, ClassicStaticIm98.MaximumMemberBytes, default, attachments,
                    retainProgressive: true);
                if (attachments.Count != 0)
                    throw new InvalidDataException("Prepared Classic shadow requires an unattached model: " + role);
            }
        }

        private static long[] Wire(SurveyorNativeKuid key) => [key.User, key.Content, key.Version];
    }
}
