"""Validate the edited map's native vehicle sources when resuming Driver."""

edit("NormalSessionCandidateService.cs", '''            if(assets.RouteQuickDrive115 is {} routeOnly)
            {
                // This domain has no authored profile/vehicle export.''', '''            if(assets.RouteQuickDrive115 is {} routeOnly && !assets.HasVerifiedRouteOnlyPopulation98)
            {
                // This domain has no authored profile/vehicle export.''')

edit("NorthbayRouteEditorResume98.cs", '''    private static bool IsHash(string value) => value.Length == 64 &&
        value.All''', '''    private static bool IsHash(string? value) => value is { Length: 64 } &&
        value.All''')
