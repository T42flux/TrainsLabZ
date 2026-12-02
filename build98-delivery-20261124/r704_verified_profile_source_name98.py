"""Disambiguate the verified BASE identity from the candidate's source world."""

edit("NormalSessionCandidateService.cs", '''verifiedUserSession93?.SaveIdentity.Base is { } source && assets.AuthoredSession is { } profile)
                {
                    verifiedEditedUserSource = source.RuntimeRouteId == assets.MapId &&
                        source.NativeRouteKuid == doc.Identity.RouteKuid &&
                        source.RuntimeSessionId == profile.Id && source.NativeProfileKuid == profile.Kuid &&
                        source.SourceSha256 == profile.SourceSha256;''',
'''verifiedUserSession93?.SaveIdentity.Base is { } verifiedBase && assets.AuthoredSession is { } profile)
                {
                    verifiedEditedUserSource = verifiedBase.RuntimeRouteId == assets.MapId &&
                        verifiedBase.NativeRouteKuid == doc.Identity.RouteKuid &&
                        verifiedBase.RuntimeSessionId == profile.Id && verifiedBase.NativeProfileKuid == profile.Kuid &&
                        verifiedBase.SourceSha256 == profile.SourceSha256;''')
