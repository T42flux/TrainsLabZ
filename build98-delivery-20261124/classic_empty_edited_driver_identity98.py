"""Let an exactly reconstructed edited Classic source restore its empty-fleet identity ceiling."""

edit("NormalSessionCandidateService.cs", """                verifiedEditedUserSource = doc.UserSession93 is { Version: 1, Base: not null };""",
     """                verifiedEditedUserSource = doc.UserSession93 is { Version: 1, Base: not null };
                if (doc.RoutePlaytest98 is { } playtest && assets.RoutePlaytest98 == playtest &&
                    assets.HasVerifiedRouteOnlyPopulation98 && assets.RouteQuickDrive115 is { } verifiedRoute)
                {
                    verifiedRoute.Validate(assets);
                    verifiedEditedUserSource = true;
                }""")
