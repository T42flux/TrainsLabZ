"""Give the saved vehicle identity a distinct name inside authored profile application."""

edit("AuthoredSessionPopulation.cs", '''                var source=car.GetProperty("kuid");
                int user=source[0].GetInt32();
                uint content=source[1].GetUInt32();
''', '''                var traincarIdentity=car.GetProperty("kuid");
                int user=traincarIdentity[0].GetInt32();
                uint content=traincarIdentity[1].GetUInt32();
''')
edit("AuthoredSessionPopulation.cs",
     '                    (source.GetArrayLength()!=3 || prepared.User!=user || prepared.Content!=content || prepared.Version!=source[2].GetUInt32()))',
     '                    (traincarIdentity.GetArrayLength()!=3 || prepared.User!=user || prepared.Content!=content || prepared.Version!=traincarIdentity[2].GetUInt32()))')
