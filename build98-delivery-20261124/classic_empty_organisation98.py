"""Read the original zero-extent kind-3 organisation note as blank metadata."""

edit("ClassicSourceGroundTextureInput98.cs", '''                3 when depth == 0 && name == "license" => ClassicSourceConsists98.ReadNativeText(field.Value, allowLegacyLicense: true),
                3 => NativeText(field.Value),''',
     '''                3 when depth == 0 && name == "license" => ClassicSourceConsists98.ReadNativeText(field.Value, allowLegacyLicense: true),
                // Some original configs omit the body of this optional metadata field.
                3 when depth == 0 && name == "organisation" && field.Value.Length == 0 => "",
                3 => NativeText(field.Value),''')
