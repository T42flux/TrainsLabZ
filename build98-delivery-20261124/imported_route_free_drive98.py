"""Expose the two imported routes' existing Quick Drive factory through Sessions."""

edit("ShellMenuModel.cs",
    '''            else sessions.Add(new ShellSession {Id=route.Id+"-preview",RouteId=route.Id, Name="Explore route",SourceIdentity="Viewer placement export",State="preview",Kind="local-preview", Description="Explore the route and drive its available trains. No authored objectives."});''',
    '''            else if (map.RootElement.TryGetProperty("routePreparationOnly98", out var preparation) &&
                preparation.ValueKind == JsonValueKind.True &&
                (route.Id, route.SourceIdentity) is
                    (NorthbayFreeDrive98.MapId, NorthbayFreeDrive98.MapKuid) or
                    (HighlandProfile4Placement98.Map, HighlandProfile4Placement98.RouteKuid))
            {
                sessions.Add(new ShellSession
                {
                    Id = "route-quickdrive:" + route.Id,
                    RouteId = route.Id,
                    Name = "Free Drive",
                    SourceIdentity = route.SourceIdentity!,
                    State = "playable",
                    Kind = "native-route-quickdrive",
                    RouteQuickDrive115 = true,
                    Description = "Explore the route and drive its available trains.",
                });
                route.State = "playable";
            }
            else sessions.Add(new ShellSession {Id=route.Id+"-preview",RouteId=route.Id, Name="Explore route",SourceIdentity="Viewer placement export",State="preview",Kind="local-preview", Description="Explore the route and drive its available trains. No authored objectives."});''')
