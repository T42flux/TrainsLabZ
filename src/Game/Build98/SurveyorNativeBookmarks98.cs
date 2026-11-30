using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Native
{
    internal readonly record struct SurveyorNativeBookmark98(SurveyorNativeCoordinate Pivot,float Distance,
        float Inclination,float NativeYaw)
    {
        internal Vector3 WorldPivot=>new(Pivot.SectorX*720f+Pivot.X,Pivot.Z,-(Pivot.SectorY*720f+Pivot.Y));
        internal float PortYaw=>Wrap(-NativeYaw-MathF.PI*.5f);
        internal float PortPitch=>Inclination-MathF.PI*.5f;

        internal static SurveyorNativeBookmark98 Capture(NativeRoamingCamera camera)
        {
            var pivot=camera.CurrentGroundPivot;
            short east=checked((short)MathF.Floor(pivot.X/720f));
            short north=checked((short)MathF.Floor(-pivot.Z/720f));
            var source=SurveyorNativeCoordinate.FromLocal(east,north,pivot.X-east*720f,-pivot.Z-north*720f,pivot.Y);
            return new(source,camera.CurrentDollyDistance,camera.Pitch+MathF.PI*.5f,Wrap(-camera.Yaw-MathF.PI*.5f));
        }

        private static float Wrap(float angle)=>MathF.IEEERemainder(angle,MathF.Tau);
    }

    /// <summary>The version-7 bookmark bank stores the route's opening camera
    /// separately from its ten slots, including their inactive payloads.</summary>
    internal sealed class SurveyorNativeBookmarks98
    {
        internal const string File="route/mapfile.bmk";
        internal const string Owner="editor-route-bookmarks";
        private const int IdentityLength=12,Prefix=40,Stride=29,Count=10,Length=Prefix+Count*Stride;
        private byte[] _bytes;
        internal long Revision { get; private set; }
        internal string Hash { get; private set; }

        private SurveyorNativeBookmarks98(byte[] data)
        {
            _bytes=(byte[])data.Clone();
            Hash=NativeBytes.Hash(_bytes);
        }

        internal static SurveyorNativeBookmarks98? Open(byte[] data)
            => data.Length==Length&&NativeBytes.U32(data,0)==7? new(data):null;

        internal static SurveyorNativeBookmarks98 Create(SurveyorNativeBookmark98 camera)
        {
            // The original v7 writer emits the invalid KUID followed by the
            // live orbit. Unused slots of a new managed route start cleared.
            var bytes = new byte[Length];
            NativeBytes.U32(bytes,0,7);
            NativeBytes.U32(bytes,4,uint.MaxValue);
            NativeBytes.U32(bytes,8,uint.MaxValue);
            WriteOrbit(bytes,IdentityLength,camera);
            ValidateNew(bytes);
            return new(bytes);
        }

        internal static void ValidateNew(byte[] bytes)
        {
            if(bytes.Length!=Length||NativeBytes.U32(bytes,0)!=7||
                NativeBytes.U32(bytes,4)!=uint.MaxValue||NativeBytes.U32(bytes,8)!=uint.MaxValue)
                throw new InvalidDataException("New route bookmark stream differs from the version-7 header.");
            _=Read(bytes,IdentityLength);
            for(int slot=0;slot<Count;slot++)
            {
                int offset=Offset(slot);
                if(bytes[offset+28]>1)throw new InvalidDataException("Invalid route bookmark presence byte.");
                if(bytes[offset+28]!=0||bytes.AsSpan(offset,28).ContainsAnyExcept((byte)0))
                    _=Read(bytes,offset);
            }
        }

        internal static bool AdmitNew(IReadOnlyDictionary<string,byte[]> original,
            IReadOnlyDictionary<string,byte[]> current,bool allow)
        {
            if(!allow||original.ContainsKey(File)||!current.TryGetValue(File,out var bytes))return false;
            ValidateNew(bytes);
            return true;
        }

        internal byte[] Encode()=>(byte[])_bytes.Clone();

        internal byte[] EncodeWithOpening(SurveyorNativeBookmark98 opening)
        {
            var bytes=Encode();
            WriteOrbit(bytes,IdentityLength,opening);
            _=Read(bytes,IdentityLength);
            return bytes;
        }

        internal SurveyorNativeBookmark98? OpeningView()
        {
            try { return Read(_bytes,IdentityLength); }
            catch(InvalidDataException) { return null; }
        }

        internal SurveyorNativeBookmark98? Slot(int slot)
        {
            int offset=Offset(slot);
            if(_bytes[offset+28]==0)return null;
            return Read(_bytes,offset);
        }

        internal bool Change(int slot,SurveyorNativeBookmark98? value)
        {
            int offset=Offset(slot);
            var next=Encode();
            if(value is { } bookmark)
            {
                WriteOrbit(next,offset,bookmark);
                next[offset+28]=1;
            }
            else next[offset+28]=0;
            if(next.AsSpan().SequenceEqual(_bytes))return false;
            Restore(next);
            return true;
        }

        internal void Restore(byte[] bytes)
        {
            ValidateEdit(_bytes,bytes);
            _bytes=(byte[])bytes.Clone();
            Hash=NativeBytes.Hash(_bytes);
            Revision++;
        }

        internal static void ValidateEdit(byte[] original,byte[] edited)
        {
            if(original.AsSpan().SequenceEqual(edited))return;
            if(original.Length!=Length||edited.Length!=Length||NativeBytes.U32(original,0)!=7||
                !original.AsSpan(0,IdentityLength).SequenceEqual(edited.AsSpan(0,IdentityLength)))
                throw new InvalidDataException("Bookmark editing changed the original stream identity or extent.");
            if(!original.AsSpan(IdentityLength,Prefix-IdentityLength).SequenceEqual(
                edited.AsSpan(IdentityLength,Prefix-IdentityLength)))
                _=Read(edited,IdentityLength);
            for(int slot=0;slot<Count;slot++)
            {
                int offset=Offset(slot);
                var before=original.AsSpan(offset,Stride);
                var after=edited.AsSpan(offset,Stride);
                if(before.SequenceEqual(after))continue;
                if(after[28]>1)throw new InvalidDataException("Invalid original bookmark presence byte.");
                // Clearing a slot can preserve any prior source payload. A
                // newly written orbit must decode even when later cleared.
                if(after[28]==0&&before[..28].SequenceEqual(after[..28]))continue;
                _=Read(edited,offset);
            }
        }

        private static SurveyorNativeBookmark98 Read(byte[] bytes,int offset)
        {
            var result=new SurveyorNativeBookmark98(SurveyorNativeCoordinate.Read(bytes,offset),
                Value(16),Value(20),Value(24));
            if(!float.IsFinite(result.Pivot.X)||!float.IsFinite(result.Pivot.Y)||!float.IsFinite(result.Pivot.Z)||
                !float.IsFinite(result.Distance)||result.Distance<=.0001f||!float.IsFinite(result.Inclination)||
                !float.IsFinite(result.NativeYaw)||MathF.Abs(result.PortPitch)>MathF.PI*.5f+.00001f)
                throw new InvalidDataException("Invalid original bookmark camera pose.");
            return result;

            float Value(int field)=>BitConverter.UInt32BitsToSingle(NativeBytes.U32(bytes,offset+field));
        }

        private static void WriteOrbit(byte[] bytes,int offset,SurveyorNativeBookmark98 bookmark)
        {
            bookmark.Pivot.Bytes().CopyTo(bytes,offset);
            NativeBytes.U32(bytes,offset+16,BitConverter.SingleToUInt32Bits(bookmark.Distance));
            NativeBytes.U32(bytes,offset+20,BitConverter.SingleToUInt32Bits(bookmark.Inclination));
            NativeBytes.U32(bytes,offset+24,BitConverter.SingleToUInt32Bits(bookmark.NativeYaw));
        }

        private static int Offset(int slot)
        {
            if((uint)slot>=Count)throw new ArgumentOutOfRangeException(nameof(slot));
            return Prefix+Stride*slot;
        }
    }
}
