"""Bind the original contiguous one- or two-pantograph body attachment sequence."""

edit("PreparedLocalVehicles98.cs",
    '''            var mounts = PreparedLocalVehicleStore98.ReadAttachmentFrames(directory, sourceBody, bodySha, "a.pant0", "a.pant1");
            foreach (var mount in mounts)''',
    '''            // ANG1 0x5cb970 starts at a.pant0 and stops at the first missing frame or at two.
            var mounts = bodyFrames.Where(frame => frame.Name is "a.pant0" or "a.pant1")
                .OrderBy(frame => frame.Name, StringComparer.Ordinal).ToArray();
            if (mounts.Length == 0 || mounts[0].Name != "a.pant0")
                throw new InvalidDataException("Prepared pantograph requires its original first attachment frame.");
            foreach (var mount in mounts)''')
