"""Supplier edits added with wq.py."""

edit('ClassicScenerySmoke98.cs', r'''        private static readonly Regex UnusedSmokeAnchor = new(@"^a\.smoke[0-9]+$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);''',
    r'''        private static readonly Regex UnboundRigidLocator = new(@"^(?:a\.smoke[0-9]+|a\.steam\.[a-z0-9]+|point[0-9]+)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);''')

edit('ClassicScenerySmoke98.cs', r'''                var color = Values("color", 4);''',
    r'''                // The original scalar color reader keeps RGB, supplies opaque alpha,
                // and uses opaque white when the array has fewer than three channels.
                var color = Values("color", 2, maximum: 4);
                if (color.Length == 2) color = [255, 255, 255, 255];
                if (color.Length == 3) color = [.. color, 255];''')

edit('ClassicScenerySmoke98.cs', r'''            // Classic meshes can retain additional numbered smoke points with no
            // smoke container bound to them. Only config attachment names emit.
            if (anchors.Any(anchor => !requested.Contains(anchor.Name) && !UnusedSmokeAnchor.IsMatch(anchor.Name)))''',
    r'''            // Scriptless scenery can retain unused smoke, steam and modelling locators.
            // The numbered source containers supply every live emitter attachment.
            if (anchors.Any(anchor => !requested.Contains(anchor.Name) && !UnboundRigidLocator.IsMatch(anchor.Name)))''')
