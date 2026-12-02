using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine;

internal static class Build98ClassicTypedInputTableProbe
{
    private static readonly JsonSerializerOptions Json = CompiledSessionCatalog83.JsonOptions;
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public static int Main(string[] args)
    {
        string folder = Environment.GetEnvironmentVariable("B98_CLASSIC_INPUTTABLE_PROOF")!;
        var program = JsonNode.Parse(File.ReadAllBytes(Path.Combine(folder, "provider.json")))!.AsObject();
        string rulePath = Path.Combine(Path.GetDirectoryName(folder)!, "r743-classic-dialects-proof",
            "inputtable-rule-binding-controls-r2.json");
        var rule = JsonNode.Parse(File.ReadAllBytes(rulePath))!["rule"]!.DeepClone().AsObject();
        rule["ruleIndex"] = 0;
        var evidence = new Dictionary<string, object>();

        var original = Prepare(program, rule);
        Check("exact typed program passes catalogue validation", original.Validate().Count == 0);
        var (instance, snapshot) = Exercise(original);
        Check("exact authored rule enters waiting under the original provider",
            instance.State == CompiledSessionRuleState83.Waiting &&
            instance.ProgramSha256 == program["contentSha256"]!.GetValue<string>());
        var rows = original.Sessions.Single().Rules.Single().Properties!["library"];
        Check("both original turntable rows are preserved",
            rows.GetProperty("0").GetString() == "turntable , Drehscheibe , 48" &&
            rows.GetProperty("1").GetString() == "turntable , Schiebebühne , 6");
        Check("snapshot retains the exact typed provider identity",
            JsonSerializer.Serialize(snapshot, Json).Contains(instance.ProgramSha256, StringComparison.Ordinal));

        Refuse("missing source provider", alteration => alteration.Remove("typedProvider"));
        Refuse("wrong installed baseline", alteration =>
        {
            var bytes = Convert.FromBase64String(alteration["typedProvider"]!["baselineLibrary"]!.GetValue<string>());
            bytes[^2] ^= 1;
            alteration["typedProvider"]!["baselineLibrary"] = Convert.ToBase64String(bytes);
            alteration["typedProvider"]!["baselineLibrarySha256"] = Hash(bytes);
        });
        Refuse("rehashed substituted method result", alteration =>
        {
            var bytes = Convert.FromBase64String(alteration["typedProvider"]!["originalLibrary"]!.GetValue<string>());
            int position = bytes.AsSpan().IndexOf("none\0"u8);
            if (position < 0) throw new InvalidOperationException("Original literal absent.");
            "icon"u8.CopyTo(bytes.AsSpan(position));
            RewriteHashes(alteration, bytes);
        });
        Refuse("rehashed changed executable", alteration =>
        {
            var bytes = Convert.FromBase64String(alteration["typedProvider"]!["originalLibrary"]!.GetValue<string>());
            bytes[^2] ^= 1;
            RewriteHashes(alteration, bytes);
        });
        var withChild = rule.DeepClone().AsObject();
        withChild["children"] = new JsonArray(1);
        Check("extra children cannot bind to the verified constant method", Prepare(program, withChild).Validate().Count != 0);

        File.WriteAllBytes(Path.Combine(args[1], "result.json"), JsonSerializer.SerializeToUtf8Bytes(new
        {
            passed = true, checks = evidence, assemblySha256 = Hash(File.ReadAllBytes(typeof(CompiledSessionRuntime83).Assembly.Location)),
            rows, snapshot
        }, new JsonSerializerOptions(Json) { WriteIndented = true }));
        return 0;

        void Check(string name, bool passed)
        {
            if (!passed) throw new InvalidOperationException(name);
            evidence.Add(name, passed);
            Console.WriteLine("PASS " + name);
        }

        void Refuse(string name, Action<JsonObject> mutate)
        {
            var altered = program.DeepClone().AsObject();
            mutate(altered);
            var errors = Prepare(altered, rule).Validate();
            Check(name, errors.Any(error => error.Contains("typed source", StringComparison.Ordinal)));
        }
    }

    private static void RewriteHashes(JsonObject program, byte[] bytes)
    {
        string digest = Hash(bytes);
        program["typedProvider"]!["originalLibrary"] = Convert.ToBase64String(bytes);
        program["librarySha256"] = digest;
        program["programKey"] = "typed-provider:" + program["typedProvider"]!["scriptAsset"]!.GetValue<string>() + ":" + digest;
        program.Remove("contentSha256");
        program["contentSha256"] = Hash(Encoding.UTF8.GetBytes(program.ToJsonString(Json)));
    }

    private static CompiledSessionCatalog83 Prepare(JsonObject program, JsonObject descriptor)
    {
        var binding = descriptor.DeepClone().AsObject();
        binding["programKey"] = program["programKey"]!.DeepClone();
        binding["programSha256"] = program["contentSha256"]!.DeepClone();
        binding["librarySha256"] = program["librarySha256"]!.DeepClone();
        return new()
        {
            Schema = CompiledSessionCatalog83.SchemaId,
            ContentSha256 = Hash(Encoding.UTF8.GetBytes(program.ToJsonString(Json))),
            Programs = [program.Deserialize<CompiledSessionProgram83>(Json)!],
            Sessions = [new()
            {
                SessionId = "original-typed-inputtable", RuleCount = 1, CompiledRules = 1,
                Roots = [0], Rules = [binding.Deserialize<CompiledSessionRuleDescriptor83>(Json)!],
            }],
            Coverage = new() { CatalogSchema = "original-authored-sessions/1", Ok = true,
                               SessionCount = 1, RuleCount = 1, CompiledRules = 1 }
        };
    }

    private static (CompiledSessionRuleInstance83, object) Exercise(CompiledSessionCatalog83 catalog)
    {
        using var runtime = new CompiledSessionRuntime83(new CompiledSessionHostServices83 { UseDirectAuthoredPrograms = true }, catalog);
        string session = catalog.Sessions.Single().SessionId;
        if (!runtime.TryRegister(session))
            throw new InvalidOperationException("Runtime did not register the exact table.");
        runtime.Activate(session);
        runtime.Step(1);
        return (runtime.Sessions[session].Rules.Values.Single(), runtime.ExportContinuationDocument(1));
    }
}
