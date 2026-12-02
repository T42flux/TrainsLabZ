"""Admit portable paint at its authored size within the renderer's two native arrays."""

edit("LocalKuidAddons98.cs",
'''            // The portable converter admits 128×128 paint. Startup checks that format before
            // a route exists. Each actual route still checks its own paint array at admission.
            if (startup)
            {
                if (image.Width != 128 || image.Height != 128)
                    throw new InvalidDataException($"Ground texture {image.Width}x{image.Height} does not match the 128×128 portable paint format.");
            }
            else if (ground is null || ground.Palette.Count == 0 || !textures.TryGetValue(ground.Palette[0], out var first) ||
                first.Width != image.Width || first.Height != image.Height)
                throw new InvalidDataException($"Ground texture {image.Width}x{image.Height} does not match this route's paint array.");''',
'''            if (image.Width is < 1 or > 4096 || image.Height is < 1 or > 4096)
                throw new InvalidDataException("Ground texture exceeds the portable package size limit.");
            if (!startup)
            {
                if (ground is null || ground.Palette.Count == 0)
                    throw new InvalidDataException("The route has no ground palette.");
                // Every available local brush can be used on the same board. Reserve an
                // array extent on admission, before a later paint operation can need it.
                var extents = loaded.PaintExtents98 ??= ground.Palette
                    .Select(path => (textures[path].Width, textures[path].Height)).ToHashSet();
                var size = (image.Width, image.Height);
                if (extents.Count >= 2 && !extents.Contains(size))
                    throw new InvalidDataException($"The route already uses both terrain texture arrays at other sizes ({image.Width}x{image.Height} requested).");
                extents.Add(size);
            }''')

edit("LocalKuidAddons98.cs",
'''    internal readonly Dictionary<SurveyorNativeKuid, string> GroundNames = new();''',
'''    internal readonly Dictionary<SurveyorNativeKuid, string> GroundNames = new();
    internal HashSet<(int Width, int Height)>? PaintExtents98;''')
