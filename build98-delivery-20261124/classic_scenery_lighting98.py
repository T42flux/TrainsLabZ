"""Carry and draw independently authored Classic MATL lighting on rigid local scenery."""

add("ClassicSceneryLighting98.cs")

native = "ClassicSourceSceneryMaterials98.cs"
edit(native, '''        [property: JsonPropertyName("doubleSided")] bool DoubleSided);

    private readonly record struct MaterialKey(string Name, string Texture, Vector4 Color, bool DoubleSided);''', '''        [property: JsonPropertyName("doubleSided")] bool DoubleSided,
        [property: JsonPropertyName("classicLighting"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? ClassicLighting);

    private readonly record struct MaterialKey(string Name, string Texture, Vector4 Color, bool DoubleSided,
        ClassicSceneryLighting98? Lighting);''')

edit(native, '''        if (ambient != diffuse || specular != Vector3.Zero || emissive != Vector3.Zero)
            throw input.Invalid("independent ambient, specular or emissive MATL terms require their own renderer support");''',
     '''        var lighting = new ClassicSceneryLighting98(ambient, specular, emissive, shininess);
        ClassicSceneryLighting98? authoredLighting = lighting.IsDefault(diffuse) ? null : lighting;
        if (authoredLighting is not null && (!lighting.IsValid || !ClassicSceneryLighting98.ValidColor(diffuse)))
            throw input.Invalid("invalid authored MATL lighting values");''')

edit(native, '''        var key = new MaterialKey(name, texture, color, sided != 0);''',
     '''        var key = new MaterialKey(name, texture, color, sided != 0, authoredLighting);''')
edit(native, '''            rows.Add(new(id, name, texture, [color.X, color.Y, color.Z, color.W], sided != 0));''', '''            rows.Add(new(id, name, texture, [color.X, color.Y, color.Z, color.W], sided != 0,
                authoredLighting?.PortableRow()));''')

edit("SceneData.cs", "    internal TrainzLab.Engine.WorldMaterialFinish97f12? InstalledSceneryFinish98 { get; init; }", '''    internal ClassicSceneryLighting98? ClassicLighting98 { get; init; }
    internal TrainzLab.Engine.WorldMaterialFinish97f12? InstalledSceneryFinish98 { get; init; }''')

receiver = "LocalKuidAddons98.cs"
edit(receiver, "        var authoredFinishes = ReadClassicMeshFinishes98(materialRows, localMaterials);", '''        var authoredLighting = ClassicSceneryLighting98.ReadRows(materialRows, localMaterials, kind);
        var authoredFinishes = ReadClassicMeshFinishes98(materialRows, localMaterials);''')
edit(receiver, "                UnlitAlphaSurface98 = material.UnlitAlphaSurface98,", '''                UnlitAlphaSurface98 = material.UnlitAlphaSurface98,
                ClassicLighting98 = authoredLighting.TryGetValue(material.Id, out var lighting) ? lighting : null,''')

edit("Scene.cs", "    internal WorldMaterialFinish97f12? Finish97f12 { get; init; }", '''    internal ClassicSceneryLighting98? ClassicLighting98 { get; init; }
    internal WorldMaterialFinish97f12? Finish97f12 { get; init; }''')
edit("Scene.cs", "                Emissive = source.Emissive,", '''                Emissive = m.ClassicLighting98?.Emissive ?? source.Emissive,
                ClassicLighting98 = m.ClassicLighting98,''')

edit("WorldMaterialFinish97f12.cs", "internal enum WorldFinishMode { Reflective = 1, Gloss = 2 }",
     "internal enum WorldFinishMode { Reflective = 1, Gloss = 2, ClassicDirectSpecular = 3 }")
edit("Scene.cs", "            finishes.TryGetValue(m.Id, out var finish);", '''            finishes.TryGetValue(m.Id, out var finish);
            if (finish is null && m.ClassicLighting98 is { } lighting && lighting.Specular != Vector3.Zero)
                finish = new(WorldFinishMode.ClassicDirectSpecular, null, 0, lighting.SpecularAndPower);''')

renderer = "Renderer.cs"
edit(renderer, '''    // The ANG1 phone's 0xa0f590 selects OneTexture lighting for Reflective.
    // The port still samples its authored environment map below.
    if (uFinishMode == 2)''', '''    // Keep ANG1 Reflective lighting. Local Classic lighting can also bind
    // the existing direct highlight without installing an environment map.
    if (uFinishMode == 2 || uFinishMode == 3)''')
edit(renderer, "uniform vec3 uMaterialAmbientRatio;", '''uniform vec3 uMaterialAmbientRatio;
uniform vec4 uClassicMaterialAmbient98;''')
edit(renderer, "        c = base * (ambient * uMaterialAmbientRatio + uSunColor * (ndl * sunVisibility));", '''        if (uClassicMaterialAmbient98.a != 0.0)
            c = materialTexture * (ambient * uClassicMaterialAmbient98.rgb) + base * (uSunColor * (ndl * sunVisibility));
        else
            c = base * (ambient * uMaterialAmbientRatio + uSunColor * (ndl * sunVisibility));''')
edit(renderer, '''        BindMaterialLighting96(debugFlat ? Vector3.One : material.AmbientRatio,
            debugFlat ? Vector3.Zero : material.Emissive);''', '''        BindMaterialLighting96(debugFlat ? Vector3.One : material.AmbientRatio,
            debugFlat ? Vector3.Zero : material.Emissive, debugFlat ? null : material.ClassicLighting98?.Ambient);''')
edit(renderer, '''    private void BindMaterialLighting96(Vector3 ambientRatio, Vector3 emissive)
    {''', '''    private Vector4 _boundClassicMaterialAmbient98;

    private void BindMaterialLighting96(Vector3 ambientRatio, Vector3 emissive, Vector3? authoredAmbient = null)
    {
        var classicAmbient = authoredAmbient is { } color ? new Vector4(color, 1f) : Vector4.Zero;
        if (_boundClassicMaterialAmbient98 != classicAmbient)
        {
            _shader.SetVector4("uClassicMaterialAmbient98", classicAmbient);
            _boundClassicMaterialAmbient98 = classicAmbient;
        }''')

preview = "TrainzLabWindow.SurveyorPreview96.cs"
edit(preview, '''                    shader.SetVector3("uMatAmbient", Vector3.One); shader.SetVector3("uMatDiffuse", Vector3.One); shader.SetVector3("uMatEmissive", Vector3.Zero);''',
     '''                    BindSurveyorPreviewLighting98(shader, material);''')
edit(preview, '''    private readonly record struct PreviewPart96''', '''    private static void BindSurveyorPreviewLighting98(Shader shader, SceneMaterial? material)
    {
        var lighting = material?.ClassicLighting98;
        shader.SetVector3("uMatAmbient", lighting?.Ambient ?? Vector3.One);
        shader.SetVector3("uMatDiffuse", lighting is not null && material is not null ? material.BaseColor.Xyz : Vector3.One);
        shader.SetVector3("uMatEmissive", lighting?.Emissive ?? Vector3.Zero);
    }

    private readonly record struct PreviewPart96''')

preview_live = "SurveyorPreview97f11.cs"
edit(preview_live, '''                shader.SetVector3("uMatAmbient", Vector3.One); shader.SetVector3("uMatDiffuse", Vector3.One); shader.SetVector3("uMatEmissive", Vector3.Zero);''',
     '''                BindSurveyorPreviewLighting98(shader, null);''')
edit(preview_live, '''                        shader.SetMatrix("uModel", part.Model);
                        shader.SetFloat("uOpacity",''', '''                        shader.SetMatrix("uModel", part.Model);
                        BindSurveyorPreviewLighting98(shader, material);
                        shader.SetFloat("uOpacity",''')
