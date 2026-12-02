"""Keep the original Classic bogey frame in parked previews and take rail yaw from its heading."""

edit("PreparedLocalVehicles98.cs", '''            if (!garratt && (local.M12 != 0 || local.M21 != 0 || local.M23 != 0 || local.M32 != 0 || local.M22 != 1))
                throw new NotSupportedException("This wagon's bogey has a non-yaw attachment.");''', '''            bool fullFrame = local.M12 != 0 || local.M21 != 0 || local.M23 != 0 || local.M32 != 0 || local.M22 != 1;
            bool fresh = row.TryGetProperty("nativePlacement", out var placement) &&
                placement.GetString() == PreparedFreshNativeStock98.Placement;
            if (!garratt && fullFrame && !fresh)
                throw new NotSupportedException("This wagon's legacy donor has a non-yaw attachment.");''')
edit("PreparedLocalVehicles98.cs", '''            var attachment = PreparedLocalVehicleStore98.Vector(bogey.GetProperty("attachmentGl"));
            var indices = new List<int>();''', '''            var attachment = PreparedLocalVehicleStore98.Vector(bogey.GetProperty("attachmentGl"));
            if (!garratt && fresh)
            {
                var frame = bodyFrames.Single(value => value.Name == FormattableString.Invariant($"a.bog{i}"));
                if (!frame.Orientation.Select(BitConverter.SingleToUInt32Bits)
                        .SequenceEqual(rotation.Select(BitConverter.SingleToUInt32Bits)) ||
                    new Vector3(frame.Position.X, frame.Position.Z, -frame.Position.Y) != attachment ||
                    local.M31 == 0 && local.M33 == 0)
                    throw new InvalidDataException("Prepared bogey mount differs from its original TrainCar frame.");
                if (fullFrame) previewMount = VehicleBoneCatalogue.ToRenderMatrix(frame.Position, frame.Orientation);
            }
            var indices = new List<int>();''')
