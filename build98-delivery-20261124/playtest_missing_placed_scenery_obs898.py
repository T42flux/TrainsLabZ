"""Supplier edits added with wq.py."""

edit('PlaytestMissingScenery98.cs', r'''            missing = new(row.Asset, new((float)(pose.SectorX * 720d + pose.X), pose.Z,
                -(float)(pose.SectorY * 720d + pose.Y)));
            return IsFinite(missing.Position);
        }

        internal static bool IsFinite''',
    r'''            return TryAt(row.Asset, pose, out missing);
        }

        internal static bool TryReadOriginal(byte[] bytes, SurveyorNativeRecord row, out MissingSceneryOccurrence98 missing)
        {
            if (TryRead(bytes, row, out missing, out _)) return true;
            if (!IsOrdinary(row.Tag, row.Asset) || !SurveyorNativeRecords.HasLegacyObjectHeader98(bytes)) return false;

            // The original OBS8 Actor0 has 29 bytes, with no layer byte.
            // MapObject v3 (ANG1 0x4ddbf0) stores it after version and
            // color, followed by its length-prefixed terminated name.
            int actor = row.PayloadOffset;
            if (row.Tag == 0x6d6f6273)
            {
                if (row.PayloadLength != 29) return false;
            }
            else
            {
                if (row.PayloadLength < 42 || NativeBytes.U32(bytes, actor) != 3 ||
                    NativeBytes.U32(bytes, actor + 37) != (uint)(row.PayloadLength - 41) ||
                    bytes[actor + row.PayloadLength - 1] != 0) return false;
                actor += 8;
            }
            if (bytes[actor] != 0 ||
                !float.IsFinite(BitConverter.UInt32BitsToSingle(NativeBytes.U32(bytes, actor + 17))) ||
                !float.IsFinite(BitConverter.UInt32BitsToSingle(NativeBytes.U32(bytes, actor + 21))) ||
                !float.IsFinite(BitConverter.UInt32BitsToSingle(NativeBytes.U32(bytes, actor + 25)))) return false;
            return TryAt(row.Asset, SurveyorNativeCoordinate.Read(bytes, actor + 1), out missing);
        }

        private static bool TryAt(SurveyorNativeKuid resource, SurveyorNativeCoordinate pose, out MissingSceneryOccurrence98 missing)
        {
            missing = new(resource, new((float)(pose.SectorX * 720d + pose.X), pose.Z,
                -(float)(pose.SectorY * 720d + pose.Y)));
            return IsFinite(missing.Position);
        }

        internal static bool IsFinite''')

edit('PlaytestMissingScenery98.cs', r'''                    if (!drawn.Contains(row.Id) && MissingSceneryOccurrence98.TryRead(bytes, row, out var marker, out _))''',
    r'''                    if (!drawn.Contains(row.Id) && MissingSceneryOccurrence98.TryReadOriginal(bytes, row, out var marker))''')
