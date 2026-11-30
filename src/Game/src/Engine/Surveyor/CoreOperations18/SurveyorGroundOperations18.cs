#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.CoreOperations18;

/// <summary>Original GND13/14 material/palette and board membership writer.
/// Full typed sections are rebuilt with actual usage counts; opaque file-level
/// blocks, inter-section gaps and8192Btrailers retain their source bytes. New
/// board creation here is explicit duplication of an actual source board, NOT a
/// fabricated native blank-board constructor or an invented trailer.</summary>
public sealed class SurveyorGroundOperations18
{
    private sealed class Board
    {
        internal int X,Y;internal SurveyorNativeKuid?[] Palette=Array.Empty<SurveyorNativeKuid?>();
        internal SurveyorNativeGroundVertex[] Vertices=Array.Empty<SurveyorNativeGroundVertex>();
        internal byte[][] RawVertices=Array.Empty<byte[]>();internal bool[] Changed=Array.Empty<bool>();
        internal SurveyorNativeWater[] Water=Array.Empty<SurveyorNativeWater>();
        internal byte[] Trailer=Array.Empty<byte>(),Following=Array.Empty<byte>();
    }
    private byte[] _bytes;
    private readonly byte _version;private readonly byte[] _prefix;
    private List<Board> _boards;
    private readonly Dictionary<(int,int),Board>? _paintBoards15;
    public SurveyorGroundOperations18(byte[] actualOriginalGnd)
    {
        _bytes=(byte[])actualOriginalGnd.Clone();var source=new SurveyorNativeGround(_bytes);_version=_bytes[3];
        int table=8+source.Sections.Count*20,start=source.Sections.FirstOrDefault()?.VertexOffset??_bytes.Length;_prefix=_bytes.AsSpan(table,start-table).ToArray();_boards=Read(source,_bytes);
    }
    private static List<Board> Read(SurveyorNativeGround source,byte[] bytes)
    {
        var result=new List<Board>();var sections=source.Sections;
        for(int i=0;i<sections.Count;i++)
        {
            int end=i+1<sections.Count?sections[i+1].VertexOffset:bytes.Length;
            result.Add(ReadBoard98(source,bytes,sections[i],end));
        }
        return result;
    }
    private static Board ReadBoard98(SurveyorNativeGround source,byte[] bytes,SurveyorNativeGroundSection row,int end)
    {
            int after=row.TrailerOffset+8192;
            int p=row.VertexOffset,slots=NativeBytes.Size(NativeBytes.U32(bytes,p));p+=4;
            for(int n=0;n<slots;n++)p+=NativeBytes.F32(bytes,p)==0?4:12;
            p+=4+row.WaterCount*8;var raw=new byte[76*76][];
            for(int n=0;n<raw.Length;n++)
            {
                int start=p;byte op=bytes[p++];
                if(op is 0xfe or 0xfd)p+=op==0xfe?2:6;
                else{p--;while(bytes[p]!=0xff)p+=3;p+=5;}
                raw[n]=bytes.AsSpan(start,p-start).ToArray();
            }
            if(p!=row.TrailerOffset)throw new InvalidDataException("Raw source vertex extent mismatch.");
            return new(){X=row.X,Y=row.Y,Palette=source.PaletteAt(row.X,row.Y).ToArray(),Water=source.WaterAt(row.X,row.Y).ToArray(),Trailer=source.TrailerAt(row.X,row.Y),Following=bytes.AsSpan(after,end-after).ToArray(),Vertices=Enumerable.Range(0,76*76).Select(n=>source.VertexAt(row.X,row.Y,n%76,n/76)).ToArray(),RawVertices=raw,Changed=new bool[76*76]};
    }
    private Board Find(int x,int y)=>_boards.Single(b=>b.X==x&&b.Y==y);
    private static void Vertex(BinaryWriter writer,SurveyorNativeGroundVertex value)
    {
        var layers=value.Materials;
        if(layers.Length is < 1 or > 3||layers.Select(l=>l.Slot).Distinct().Count()!=layers.Length)throw new InvalidDataException("Invalid actual GND material slots.");
        if(layers.Length==1 && layers[0].Weight==255)
        {writer.Write(value.HeightBits==0?(byte)0xfe:(byte)0xfd);writer.Write(layers[0].Slot);writer.Write(layers[0].Rotation);if(value.HeightBits!=0)writer.Write(value.HeightBits);}
        else{foreach(var layer in layers){writer.Write(layer.Slot);writer.Write(layer.Weight);writer.Write(layer.Rotation);}writer.Write((byte)0xff);writer.Write(value.HeightBits);}
    }
    private byte[] Build()
    {
        using var output=new MemoryStream();using var writer=new BinaryWriter(output,System.Text.Encoding.UTF8,true);
        writer.Write(new[]{(byte)'G',(byte)'N',(byte)'D',_version});writer.Write((uint)_boards.Count);
        for(int i=0;i<_boards.Count*20;i++)writer.Write((byte)0);writer.Write(_prefix);
        var descriptors=new List<(Board Board,int Start,int Trailer)>();
        foreach(var board in _boards)
        {
            int start=checked((int)output.Position);
            int trailer=WriteBoard98(writer,board);
            descriptors.Add((board,start,trailer));
        }
        output.Position=8;
        foreach(var row in descriptors){writer.Write(row.Board.X);writer.Write(row.Board.Y);writer.Write("sceS"u8);writer.Write((uint)row.Start);writer.Write((uint)row.Trailer);}
        byte[] bytes=output.ToArray();_=new SurveyorNativeGround(bytes);return bytes;
    }
    private static int WriteBoard98(BinaryWriter writer,Board board)
    {
            var output=writer.BaseStream;
            int[] usage=new int[board.Palette.Length];
            foreach(var vertex in board.Vertices)foreach(var layer in vertex.Materials)
            {if(layer.Slot>=usage.Length||board.Palette[layer.Slot] is null)throw new InvalidDataException("GND material references a missing real resource.");usage[layer.Slot]++;}
            writer.Write((uint)board.Palette.Length);
            for(int i=0;i<board.Palette.Length;i++)
            {writer.Write((float)usage[i]);if(usage[i]>0){var key=board.Palette[i]??throw new InvalidDataException("Missing palette resource.");writer.Write(key.Content);writer.Write(key.PackedUser);}}
            writer.Write((uint)board.Water.Length);foreach(var cell in board.Water){writer.Write(cell.X);writer.Write(cell.Y);writer.Write(cell.HeightBits);}
            for(int i=0;i<board.Vertices.Length;i++){if(board.Changed[i])Vertex(writer,board.Vertices[i]);else writer.Write(board.RawVertices[i]);}int trailer=checked((int)output.Position);
            if(board.Trailer.Length!=8192)throw new InvalidDataException("Original board trailer is not complete.");
            writer.Write(board.Trailer);writer.Write(board.Following);return trailer;
    }
    private void Commit()
    {byte[] next=Build();var parsed=new SurveyorNativeGround(next);_bytes=next;_boards=Read(parsed,next);}
    public byte[] Encode()=>(byte[])_bytes.Clone();
    private SurveyorGroundOperations18(byte[] bytes,List<Board> boards)
    {
        _bytes=bytes;_boards=boards;_version=bytes[3];_prefix=Array.Empty<byte>();
        _paintBoards15=boards.ToDictionary(board=>(board.X,board.Y));
    }
    internal static SurveyorNativeGround? Paint98(SurveyorNativeGround ground,
        IReadOnlyList<(int X,int Y,int PadX,int PadY)> points,SurveyorNativeKuid material,byte rotation)
    {
        var layers = new[] { (material, (byte)255, rotation) };
        return WritePaint09(ground, points, _ => layers, exactBlend: false);
    }

    internal static SurveyorNativeGround? PasteMaterials09(SurveyorNativeGround ground,
        IReadOnlyList<(int X,int Y,int PadX,int PadY)> points,
        IReadOnlyList<(SurveyorNativeKuid Resource,byte Weight,byte Rotation)[]> layers)
        => WritePaint09(ground, points, index => layers[index], exactBlend: true);

    private static SurveyorNativeGround? WritePaint09(SurveyorNativeGround ground,
        IReadOnlyList<(int X,int Y,int PadX,int PadY)> points,
        Func<int, IReadOnlyList<(SurveyorNativeKuid Resource,byte Weight,byte Rotation)>> layers, bool exactBlend)
    {
        byte[] bytes=ground.Encode();
        var sections=ground.Sections;
        var touched=new List<Board>();
        var covered=new HashSet<(int,int)>();
        foreach (var point in points)
        {
            long x=point.X*72L+point.PadX-2, y=point.Y*72L+point.PadY-2;
            var (west,east,south,north)=PaintSectors15(x,y);
            for (long by=south;by<=north;by++)
                for (long bx=west;bx<=east;bx++)
                    covered.Add(((int)bx,(int)by));
        }
        for(int i=0;i<sections.Count;i++)
        {
            var row=sections[i];
            if (!covered.Contains((row.X,row.Y))) continue;
            int end=i+1<sections.Count?sections[i+1].VertexOffset:bytes.Length;
            touched.Add(ReadBoard98(ground,bytes,row,end));
        }

        var editor=new SurveyorGroundOperations18(bytes,touched);
        for (int i = 0; i < points.Count; i++)
        {
            var point = points[i];
            editor.SetMaterialsUncommitted(point.X, point.Y, point.PadX, point.PadY, layers(i), exactBlend);
        }
        var changed=touched.Where(board=>board.Changed.Any(value=>value)).ToDictionary(board=>(board.X,board.Y));
        if(changed.Count==0)return null;

        using var output=new MemoryStream(bytes.Length);
        using var writer=new BinaryWriter(output);
        writer.Write(bytes,0,sections[0].VertexOffset);
        var offsets=new (int Start,int Trailer)[sections.Count];
        for (int i=0;i<sections.Count;i++)
        {
            var row=sections[i];
            int start=checked((int)output.Position),trailer;
            if(changed.TryGetValue((row.X,row.Y),out var board))
                trailer=WriteBoard98(writer,board);
            else
            {
                int end=i+1<sections.Count?sections[i+1].VertexOffset:bytes.Length;
                writer.Write(bytes,row.VertexOffset,end-row.VertexOffset);
                trailer=start+row.TrailerOffset-row.VertexOffset;
            }
            offsets[i]=(start,trailer);
        }
        for(int i=0;i<offsets.Length;i++)
        {
            output.Position=8+i*20+12;
            writer.Write((uint)offsets[i].Start);writer.Write((uint)offsets[i].Trailer);
        }
        return new SurveyorNativeGround(output.ToArray());
    }
    public void SetMaterialsWithPeers(int sx,int sy,int x,int y,IReadOnlyList<(SurveyorNativeKuid Resource,byte Weight,byte Rotation)> actualMaterials)
        =>SetMaterialsBatch(new[]{(sx,sy,x,y)},actualMaterials);
    public void SetMaterialsBatch(IEnumerable<(int SectorX,int SectorY,int X,int Y)> actualPoints,IReadOnlyList<(SurveyorNativeKuid Resource,byte Weight,byte Rotation)> actualMaterials)
    {
        var before=_bytes;var rollback=Read(new SurveyorNativeGround(before),before);
        try{foreach(var point in actualPoints)SetMaterialsUncommitted(point.SectorX,point.SectorY,point.X,point.Y,actualMaterials);if(_boards.Any(b=>b.Changed.Any(c=>c)))Commit();}
        catch{_bytes=before;_boards=rollback;throw;}
    }
    private void SetMaterialsUncommitted(int sx,int sy,int x,int y,IReadOnlyList<(SurveyorNativeKuid Resource,byte Weight,byte Rotation)> actualMaterials,
        bool exactBlend = false)
    {
        if(x<0||x>=76||y<0||y>=76||actualMaterials.Count==0||actualMaterials.Count>3||
            !exactBlend && (actualMaterials.Select(m=>m.Resource).Distinct().Count()!=actualMaterials.Count||
                actualMaterials.Sum(m=>(int)m.Weight)!=255))
            throw new ArgumentException("Provide one to three admitted ground materials.");
        long worldX=sx*72L+x-2,worldY=sy*72L+y-2;
        if (_paintBoards15 is { } paintBoards)
        {
            _=paintBoards[(sx,sy)];
            var (west,east,south,north)=PaintSectors15(worldX,worldY);
            for (long by=south;by<=north;by++)
                for (long bx=west;bx<=east;bx++)
                    if (paintBoards.TryGetValue(((int)bx,(int)by),out var board)) Apply(board);
        }
        else
        {
            _=Find(sx,sy);
            foreach (var board in _boards) Apply(board);
        }

        void Apply(Board board)
        {
                long px=worldX-board.X*72L+2,py=worldY-board.Y*72L+2;
                if(px<0||px>=76||py<0||py>=76)return;
                var layers=new List<SurveyorNativeMaterial>();
                int index=checked((int)py*76+(int)px);
                var previous=board.Vertices[index].Materials;
                foreach(var material in actualMaterials)
                {
                    int slot;
                    if (exactBlend)
                    {
                        slot=-1;
                        // Keep an existing matching slot where possible,
                        // including distinct rotations of the same resource.
                        if (layers.Count<previous.Length)
                        {
                            int prior=previous[layers.Count].Slot;
                            if (board.Palette[prior]==material.Resource && !layers.Any(layer=>layer.Slot==prior))
                                slot=prior;
                        }
                        if (slot<0)
                            for (int p=0;p<board.Palette.Length;p++)
                                if (board.Palette[p]==material.Resource && !layers.Any(layer=>layer.Slot==p))
                                { slot=p; break; }
                    }
                    else slot=Array.FindIndex(board.Palette,k=>k is {} key&&key==material.Resource);
                    if(slot<0)
                    {
                        var used=board.Vertices.SelectMany(v=>v.Materials).Select(l=>(int)l.Slot).Concat(layers.Select(l=>(int)l.Slot)).ToHashSet();slot=Enumerable.Range(0,board.Palette.Length).FirstOrDefault(n=>!used.Contains(n),-1);
                        if(slot<0){if(board.Palette.Length>=250)throw new InvalidOperationException("Original board palette is full.");slot=board.Palette.Length;Array.Resize(ref board.Palette,slot+1);}
                        board.Palette[slot]=material.Resource;
                    }
                    layers.Add(new((byte)slot,material.Weight,material.Rotation));
                }
                if(!previous.SequenceEqual(layers)){board.Vertices[index]=board.Vertices[index] with{Materials=layers.ToArray()};board.Changed[index]=true;}
            }
    }
    internal static (int West,int East,int South,int North) PaintSectors15(long x,long y)
    {
        static int Sector(long vertex) =>
            (int)Math.Clamp(Math.Floor(vertex/72d),int.MinValue,int.MaxValue);
        return (Sector(x-2),Sector(x+2),Sector(y-2),Sector(y+2));
    }

    public void DuplicateBoard(int sourceX,int sourceY,int destinationX,int destinationY)
        => DuplicateBoardCore09(sourceX, sourceY, destinationX, destinationY, copyWater: true);

    internal void ExtendBoard09(int sourceX,int sourceY,int destinationX,int destinationY)
        => DuplicateBoardCore09(sourceX, sourceY, destinationX, destinationY, copyWater: false);

    private void DuplicateBoardCore09(int sourceX,int sourceY,int destinationX,int destinationY,bool copyWater)
    {
        if(destinationX<short.MinValue||destinationX>short.MaxValue||destinationY<short.MinValue||destinationY>short.MaxValue||_boards.Any(b=>b.X==destinationX&&b.Y==destinationY))throw new ArgumentException("Original destination board is out of range or occupied.");
        var source=Find(sourceX,sourceY);var before=_bytes;var rollback=Read(new SurveyorNativeGround(before),before);
        if(_boards[^1].Following.Length!=0)throw new NotSupportedException("Appending a board would relocate an original opaque end block; its actual owner is required.");
        try
        {
            _boards.Add(new(){X=destinationX,Y=destinationY,Palette=(SurveyorNativeKuid?[])source.Palette.Clone(),Vertices=source.Vertices.Select(v=>v with{Materials=(SurveyorNativeMaterial[])v.Materials.Clone()}).ToArray(),RawVertices=source.RawVertices.Select(v=>(byte[])v.Clone()).ToArray(),Changed=(bool[])source.Changed.Clone(),Water=copyWater?(SurveyorNativeWater[])source.Water.Clone():[],Trailer=(byte[])source.Trailer.Clone(),Following=Array.Empty<byte>()});Commit();
        }
        catch{_bytes=before;_boards=rollback;throw;}
    }
    public void RemoveBoard(int x,int y,IReadOnlyCollection<(int X,int Y)> actualReferencedBoards)
    {
        if(actualReferencedBoards.Contains((x,y)))throw new InvalidOperationException("Actual scenery/track/train data still references this original board.");
        if(_boards.Count<=1)throw new InvalidOperationException("Keep at least one real original terrain board.");var source=Find(x,y);
        if(source.Following.Length!=0)throw new NotSupportedException("Retiring this section would orphan an original opaque inter-section block.");
        var before=_bytes;var rollback=Read(new SurveyorNativeGround(before),before);
        try{_boards.Remove(source);Commit();}catch{_bytes=before;_boards=rollback;throw;}
    }
}
#endif
