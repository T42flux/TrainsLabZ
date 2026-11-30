using System.Text;

namespace TrainzLab.Engine;

/// <summary>DriverMode observer3d56a4: newest formatted text plus newline is
/// prepended, one oldest line is erased beyond20, then bytes beyond8192 are
/// erased. The retained counter counts notifications, not newline characters.</summary>
public sealed class NativeDriverMessageHistory
{
    public sealed record Snapshot(uint Lines,byte[] Utf8);
    private byte[] utf8=[];
    public uint Lines {get;private set;}
    public string Text=>Encoding.UTF8.GetString(utf8);
    public void Append(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        int terminator=text.IndexOf('\0');if(terminator>=0)text=text[..terminator];
        byte[] next=Encoding.UTF8.GetBytes(text+"\n");
        int length=checked(next.Length+utf8.Length);
        byte[] joined=new byte[length];next.CopyTo(joined,0);utf8.CopyTo(joined,next.Length);
        Lines=unchecked(Lines+1);
        if(Lines>=21)
        {
            for(int i=length-2;i>=0;i--)
                if(joined[i]==10){length=i+1;Lines--;break;}
        }
        if(length>8192)length=8192;
        utf8=joined.AsSpan(0,length).ToArray();
    }
    public Snapshot Capture()=>new(Lines,(byte[])utf8.Clone());
    public void Restore(Snapshot saved)
    {
        Validate(saved);Lines=saved.Lines;utf8=(byte[])saved.Utf8.Clone();
    }
    public static void Validate(Snapshot saved)
    {
        if(saved is null||saved.Utf8 is null||saved.Utf8.Length>8192||saved.Utf8.Contains((byte)0))
            throw new InvalidDataException("Invalid source driver-message history.");
    }
}
