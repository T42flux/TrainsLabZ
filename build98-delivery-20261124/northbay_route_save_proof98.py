"""Validate the captured native train Save participant with its actual map-only format."""

edit("SurveyorEditorSession.NativeTrainUi93.cs",
    """        return authority is null?null:new NativeEditorTrainHydration93(_originalTrainRoute93,_originalTrainProfile93,authority,route,profile,_installedTrainStockUi93);""",
    """        return authority is null ? null : new NativeEditorTrainHydration93(_originalTrainRoute93, _originalTrainProfile93,
            authority, route, profile, _installedTrainStockUi93, null, _baseline.RouteOnly98);""")
