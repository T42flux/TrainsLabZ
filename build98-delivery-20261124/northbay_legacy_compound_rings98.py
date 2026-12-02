"""Accept the verified Northbay legacy incidence-ring records without weakening other formats."""

add("NorthbayLegacyCompoundRings98.cs")

edit("SurveyorCompositeObs98.cs",
    """        if (!nodesMatch && !incidenceMatches)
            throw new InvalidDataException("The native attached vertex ring has inconsistent ownership.");""",
    """        if (!nodesMatch && !incidenceMatches && !NorthbayLegacyCompoundRings98.Matches(record, key, nodes - 8))
            throw new InvalidDataException("The native attached vertex ring has inconsistent ownership.");""")
