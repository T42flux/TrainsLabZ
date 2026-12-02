"""Preserve rest-pose trucks that have no authored KIN member."""

edit("PreparedLocalVehicles98.cs", '''            string clipName = PreparedLocalVehicleStore98.Text(bogey, "animation");
            if (!string.Equals(clipName, "anim.kin", StringComparison.Ordinal))
                throw new InvalidDataException("Invalid prepared bogey KIN path.");
            string clipSha = PreparedLocalVehicleStore98.Text(bogey, "animationSha256");''', '''            var clipNode = bogey.GetProperty("animation");
            string? clipName = clipNode.GetString();
            if (clipName is not null && !string.Equals(clipName, "anim.kin", StringComparison.Ordinal))
                throw new InvalidDataException("Invalid prepared bogey KIN path.");''')
edit("PreparedLocalVehicles98.cs", '''            var clip = NativeKinAnimation.Read(PreparedLocalVehicleStore98.Read(
                Path.Combine(directory, "original", sourceDirectory, clipName), 16 * 1024 * 1024, clipSha), clipSha);
            float cycle = PreparedLocalVehicleStore98.Number(bogey.GetProperty("animationDistanceM"));
            if (clip.FrameCount != bogey.GetProperty("animationFrames").GetInt32() || cycle <= 0 ||
                garratt && clip.FramesPerSecond != PreparedLocalVehicleStore98.Number(bogey.GetProperty("animationFps")))
                throw new InvalidDataException("Prepared bogey animation extent differs.");
            clips.Add(modelKey, clip);''', '''            string truckDirectory = Path.Combine(directory, "original", sourceDirectory);
            float cycle = PreparedLocalVehicleStore98.Number(bogey.GetProperty("animationDistanceM"));
            NativeKinAnimation? clip = null;
            if (clipName is null)
            {
                if (electric || garratt || cycle != 0 || bogey.GetProperty("animationFrames").GetInt32() != 0 ||
                    bogey.GetProperty("animationSha256").ValueKind != JsonValueKind.Null || File.Exists(Path.Combine(truckDirectory, "anim.kin")))
                    throw new InvalidDataException("The static truck has contradictory original animation data.");
            }
            else
            {
                string clipSha = PreparedLocalVehicleStore98.Text(bogey, "animationSha256");
                clip = NativeKinAnimation.Read(PreparedLocalVehicleStore98.Read(
                    Path.Combine(truckDirectory, clipName), 16 * 1024 * 1024, clipSha), clipSha);
                if (clip.FrameCount != bogey.GetProperty("animationFrames").GetInt32() || cycle <= 0 ||
                    garratt && clip.FramesPerSecond != PreparedLocalVehicleStore98.Number(bogey.GetProperty("animationFps")))
                    throw new InvalidDataException("Prepared bogey animation extent differs.");
                clips.Add(modelKey, clip);
            }''')
edit("PreparedLocalVehicles98.cs", '''                    sourceParts.Select(MeshId).ToArray(), meshes, clip);''', '''                    sourceParts.Select(MeshId).ToArray(), meshes, clip!);''')
edit("PreparedLocalVehicles98.cs", '''                    if (!bones.Any(b => b.Name == parent) || !clip.Bones.Any(b => b.Name == parent))''', '''                    if (!bones.Any(b => b.Name == parent) || clip is not null && !clip.Bones.Any(b => b.Name == parent))''')
edit("PreparedLocalVehicles98.cs", '''                modelKey, bogey.GetProperty("directDrive").GetByte(), cycle, indices));''', '''                clip is null ? null : modelKey, bogey.GetProperty("directDrive").GetByte(), cycle, indices));''')
