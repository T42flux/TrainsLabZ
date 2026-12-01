"""Keep the imported Highland caption for the original unnamed route levers."""

edit("SurveyorEditedJunctionArrows98.cs",
    """                    string name = lever.Name.Length != 0 ? lever.Name : NativeMapSymbol.FallbackName(NativeMapNameFamily.Junction, 0, lever.Actor);""",
    """                    string name = lever.Name.Length != 0 ? lever.Name : "Unnamed junction";""")
