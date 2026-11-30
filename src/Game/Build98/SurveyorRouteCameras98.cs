#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

/// <summary>Build 98 (user, 28 Nov 2026): premade routes show their own cameras in Surveyor. Every stock route OBS
/// holds MOCamera records (OBS tag bOmc, asset -1:6130; British Midlands 26, USA 11, Outback 26, Black Forest 30).
/// Record v4, 68 bytes: MapObject v4 placement = the eye (+10), sub-version 0 (+44), the saved target coordinate
/// (+48, MOCamera+0x3bc, reader 0x4e218c) and the type word (+64, MOCamera+0x3f8: 0 = "static" mesh, else "tracking",
/// 0x4e2408). The world receiver 0x4e29d4 aims from the eye toward the target and substitutes a 1 m east target below a
/// horizontal distance squared of 0.0001. The installed PC-CDP Rosworth OBS uses this same MOCamera frame.</summary>
internal static class SurveyorNativeCameras98
{
    internal const uint Tag = 0x636d4f62;

    internal static List<SurveyorExtras96.CameraPoint> Read(params SurveyorNativeRecords?[] banks)
    {
        var cameras = new List<SurveyorExtras96.CameraPoint>();
        for (int index = 0; index < banks.Length; index++)
        {
            if (banks[index] is not { } bank) continue;
            byte[] bytes = bank.Encode();
            foreach (var record in bank.Records)
            {
                if (!SurveyorCameraRecord98.TryRead(bytes, record, out var frame)) continue;
                Vector3 eye = Render(frame.Eye), target = Render(frame.Target);
                if (!Finite(eye) || !Finite(target)) continue;
                float dx = target.X - eye.X, dy = target.Y - eye.Y, dz = target.Z - eye.Z, flat = dx * dx + dz * dz;
                bool level = flat < .0001f;
                cameras.Add(new SurveyorExtras96.CameraPoint
                {
                    Position = new[] { eye.X, eye.Y, eye.Z },
                    Yaw = level ? 0f : MathF.Atan2(dz, dx),
                    Pitch = level ? 0f : MathF.Atan2(dy, MathF.Sqrt(flat)),
                    Type = frame.Type == 0 ? 0 : 1,
                    NativeId = record.Id, NativeSession = index == 1, NativeLayer = frame.Layer,
                    NativeEye = frame.Eye, NativeTarget = frame.Target,
                    Name = "Camera " + (cameras.Count + 1)
                });
            }
        }
        return cameras;
    }

    private static Vector3 Render(SurveyorNativeCoordinate p) =>
        new((float)(p.SectorX * 720d + p.X), p.Z, -(float)(p.SectorY * 720d + p.Y));

    private static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}

#endif
