"""Retain Classic PMIN source alongside its original mobile indexed projection."""

add("ClassicProgressiveMesh98.cs")

edit("ClassicRigidImSkeleton98.cs", '''        if (bytes.Length is < 2 or > 256 || bytes[^1] != 0 || bytes[..^1].Contains((byte)0))
            throw Invalid(member, "Invalid rigid bogey bone name");
        return Utf8.GetString(bytes[..^1]);
''', '''        if (bytes.Length is < 2 or > 256)
            throw Invalid(member, "Invalid rigid bogey bone name");
        // Legacy PM GEOM and SKEL names can use the whole declared extent.
        bool terminated = bytes[^1] == 0;
        var name = terminated ? bytes[..^1] : bytes;
        if ((!terminated && !member.EndsWith(".pm", StringComparison.OrdinalIgnoreCase)) || name.Contains((byte)0))
            throw Invalid(member, "Invalid rigid bogey bone name");
        return Utf8.GetString(name);
''')

edit("ClassicStaticIm98.cs", '''        List<Attachment>? lampAttachments = null, bool allowTangents = false, List<ClassicRigidImSkeleton98.Bone>? bones = null)
''', '''        List<Attachment>? lampAttachments = null, bool allowTangents = false, List<ClassicRigidImSkeleton98.Bone>? bones = null,
        bool retainProgressive = false)
''')

edit("ClassicStaticIm98.cs", '''                case "SKEL": case "INFL": case "ATCH":
''', '''                case "PMIN" when retainProgressive && remaining.IsEmpty && header[8..].StartsWith("IDXM"u8) &&
                    memberName.EndsWith(".pm", StringComparison.OrdinalIgnoreCase):
                    ClassicProgressiveMesh98.ValidateBank(section.Body.Span, memberName, cancellation);
                    break;
                case "SKEL": case "INFL": case "ATCH":
''')

edit("ClassicSourcePassiveVehicles98.cs", '''                var geometry = ClassicStaticIm98.ReadBounded(sourceMesh, path, budget, cancellation, frames, allowTangents: true, bones: bones);
''', '''                var geometry = ClassicStaticIm98.ReadBounded(sourceMesh, path, budget, cancellation, frames,
                    allowTangents: true, bones: bones, retainProgressive: true);
''')

edit("ClassicSourcePassiveVehicles98.cs", '''                string[] matches = roots.Select(root => root + ".im").Where(source.Members.ContainsKey).ToArray();
                if (matches.Length != 1)
                    throw new InvalidDataException("Raw Classic vehicle asset-filename must select one original rigid IM: " + source.Owner.Key);
                path = matches[0];
            }
            if (!path.EndsWith(".im", StringComparison.OrdinalIgnoreCase) || !source.Members.ContainsKey(path))
                throw new InvalidDataException("Raw Classic vehicle is missing an original rigid IM member: " + path);
''', '''                string[] matches = roots.SelectMany(root => new[] { root + ".im", root + ".pm" })
                    .Where(source.Members.ContainsKey).ToArray();
                if (matches.Length != 1)
                    throw new InvalidDataException("Raw Classic vehicle asset-filename must select one original IM or PM: " + source.Owner.Key);
                path = matches[0];
            }
            if ((!path.EndsWith(".im", StringComparison.OrdinalIgnoreCase) && !path.EndsWith(".pm", StringComparison.OrdinalIgnoreCase)) ||
                !source.Members.ContainsKey(path))
                throw new InvalidDataException("Raw Classic vehicle is missing its original IM or PM member: " + path);
''')

edit("PreparedLocalVehicles98.cs", '''            if (electric && !scriptedElectricLamps && mesh.EndsWith(".pm", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Prepared electric requires the authored progressive pantograph receiver.");
            string meshSha = PreparedLocalVehicleStore98.Text(panto, "sourceMeshSha256");
            if (PreparedLocalVehicleStore98.Hash(PreparedElectricVehicle98.ReadMember(directory, row,
                "pantograph", mesh, 64 * 1024 * 1024)) != meshSha)
                throw new InvalidDataException("Prepared pantograph source model differs.");
''', '''            string meshSha = PreparedLocalVehicleStore98.Text(panto, "sourceMeshSha256");
            byte[] originalPantograph = PreparedElectricVehicle98.ReadMember(directory, row, "pantograph", mesh, 64 * 1024 * 1024);
            if (PreparedLocalVehicleStore98.Hash(originalPantograph) != meshSha)
                throw new InvalidDataException("Prepared pantograph source model differs.");
            if (electric && !scriptedElectricLamps && mesh.EndsWith(".pm", StringComparison.OrdinalIgnoreCase))
                ClassicProgressiveMesh98.RequireModel(originalPantograph, mesh);
''')
