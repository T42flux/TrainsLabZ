"""Reuse validated Classic compact identities in installed track and vehicle readers."""

edit("ClassicSourceGroundTextureInput98.cs", '''                object value = token == "{" ? Read(depth + 1) : Unquote(token);
                if (depth == 0 && name is ("trackoffsets" or "trackdirections") && value is string list && token[0] != '"')''',
     '''                object value = token == "{" ? Read(depth + 1) : Unquote(token);
                if (depth == 0 && name == "kuid" && int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out int compactKuid))
                    value = compactKuid;
                if (depth == 0 && name is ("trackoffsets" or "trackdirections" or "chunky_info") && value is string list && token[0] != '"')''')

edit("ImportedContentInventory98.cs", '''using TrainzLab.Engine.Surveyor.Native;
''', '''using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;
''')

edit("ImportedContentInventory98.cs", '''            var id = config.ReadKuid("kuid");
            if (source.Value.TryGetProperty("kuid", out var declared) && PreparedLocalVehicleStore98.Kuid(declared) != id)
                throw new InvalidDataException("Prepared dependency source KUID differs.");
            if (source.Name == "body") body = config;
            else embedded.Add(id);
        }
        if (body is null || body.ReadKuid("kuid") != key) throw new InvalidDataException("Prepared vehicle original identity differs.");''',
     '''            var id = source.Value.TryGetProperty("kuid", out var declared)
                ? PreparedLocalVehicleStore98.Kuid(declared) : config.ReadKuid("kuid");
            if (!PreparedFreshNativeStock98.OwnKuid(config, id))
                throw new InvalidDataException("Prepared dependency source KUID differs.");
            if (source.Name == "body") body = config;
            else embedded.Add(id);
        }
        if (body is null || !PreparedFreshNativeStock98.OwnKuid(body, key))
            throw new InvalidDataException("Prepared vehicle original identity differs.");''')
