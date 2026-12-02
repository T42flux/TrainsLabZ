"""Skip Classic's native null resource in prepared-map dependency inventories."""

edit("PreparedLegacyMapImports98.cs", '''
            var references = new Dictionary<SurveyorNativeKuid, SurveyorNativeKuid>();
            foreach (var dependency in row.GetProperty("resources").EnumerateArray())
            {
                var target = AssetLoader.ImportedContentKey98(dependency.GetProperty("kuid").GetString());
                if (target != key && !target.IsNullResource97f11) references.TryAdd(target, target);
            }
''', '''
            var references = new Dictionary<SurveyorNativeKuid, SurveyorNativeKuid>();
            string nullResource = new SurveyorNativeKuid(uint.MaxValue, uint.MaxValue).ToString();
            foreach (var dependency in row.GetProperty("resources").EnumerateArray())
            {
                string? wire = dependency.GetProperty("kuid").GetString();
                if (wire == nullResource) continue;
                var target = AssetLoader.ImportedContentKey98(wire);
                if (target != key) references.TryAdd(target, target);
            }
''')
