using System.Text;

namespace TrainzLab.Engine;

/// <summary>Source IEditBox text/cursor state. Native offsets210/214/218/220
/// hold UTF8 storage, byte limit, byte cursor and selection anchor. Original
///711894/713428 inputs are retained in Settings18. Desktop text events provide
///Unicode strings; their encoding is a PC adapter, separate from original JNI.</summary>
public sealed class NativeSettingsEditor
{
    private readonly List<byte> _utf8=new();
    public bool Masked { get; }
    public bool ReadOnly { get; set; }
    public bool AllowLineBreaks { get; init; }
    public uint MaximumBytes { get; }
    public int Cursor { get; private set; }
    public int Anchor { get; private set; }=-1;
    public int LastNotification { get; private set; }
    public string Text=>Encoding.UTF8.GetString(_utf8.ToArray());
    public int ByteLength=>_utf8.Count;
    public bool HasSelection=>Anchor>=0&&Anchor!=Cursor;
    public int SelectionStart=>HasSelection?Math.Min(Cursor,Anchor):Cursor;
    public int SelectionEnd=>HasSelection?Math.Max(Cursor,Anchor):Cursor;
    public string DisplayText=>Masked?new string('*',Text.EnumerateRunes().Count()):Text;
    public NativeSettingsEditor(bool masked,uint maximumBytes=uint.MaxValue)
    {Masked=masked;MaximumBytes=maximumBytes;}

    private bool Continuation(int index)=>index<ByteLength&&(_utf8[index]&0xc0)==0x80;
    private int Previous(int at){if(at<=0)return 0;do{at--;}while(at>0&&Continuation(at));return at;}
    private int Next(int at){if(at>=ByteLength)return at;do{at++;}while(at<ByteLength&&Continuation(at));return at;}
    private bool White(int at)=>at<ByteLength&&_utf8[at] is 9 or 10 or 11 or 12 or 13 or 32;
    private int PreviousWord(int at)
    {
        while(at>0&&White(Previous(at)))at=Previous(at);
        while(at>0&&!White(Previous(at)))at=Previous(at);
        return at;
    }
    private int NextWord(int at)
    {
        while(at<ByteLength&&!White(at))at=Next(at);
        while(at<ByteLength&&White(at))at=Next(at);
        return at;
    }
    public void SetCaret(int byteIndex,bool extend=false)
    {
        int next=Math.Clamp(byteIndex,0,ByteLength);
        while(next>0&&next<ByteLength&&Continuation(next))next--;
        if(extend){if(Anchor<0)Anchor=Cursor;}else Anchor=next;
        Cursor=next;
    }
    public string PrefixAt(int byteIndex)
        =>Masked?new string('*',Encoding.UTF8.GetString(_utf8.Take(Math.Clamp(byteIndex,0,ByteLength)).ToArray()).EnumerateRunes().Count())
            :Encoding.UTF8.GetString(_utf8.Take(Math.Clamp(byteIndex,0,ByteLength)).ToArray());
    public IReadOnlyList<int> Boundaries()
    {
        var result=new List<int>{0};for(int at=0;at<ByteLength;){at=Next(at);result.Add(at);}return result;
    }
    private bool DeleteSelection()
    {
        if(!HasSelection)return false;
        int first=Math.Min(SelectionStart,ByteLength),last=Math.Min(SelectionEnd,ByteLength);
        _utf8.RemoveRange(first,last-first);Cursor=first;Anchor=-1;LastNotification=0x6c;return true;
    }
    /// <summary>Bounded711998/711894 character consumer. Executed original
    ///ASCII input inserts at the cursor without consuming an unequal anchor;
    ///the preceding printable key event owns selected-range replacement.</summary>
    public bool InsertSourceAscii(byte character)
    {
        LastNotification=0;
        if(character==0||character>0x7f||ReadOnly||ByteLength>=MaximumBytes)return false;
        Cursor=Math.Min(Cursor,ByteLength);if(Anchor==Cursor)Anchor=-1;
        _utf8.Insert(Cursor,character);Cursor++;LastNotification=0x6c;return true;
    }
    public bool InsertText(string text)
    {
        LastNotification=0;if(ReadOnly)return false;Cursor=Math.Min(Cursor,ByteLength);
        // The desktop composed-text event replaces a selected range before
        //insertion, matching the source key handler's printable-key phase.
        bool changed=false;
        if(AllowLineBreaks&&text.Contains('\r'))text=text.Replace("\r\n","\n").Replace('\r','\n');
        foreach(Rune rune in text.EnumerateRunes())
        {
            if(Rune.IsControl(rune)&&!(AllowLineBreaks&&rune.Value=='\n'))continue;
            byte[] bytes=Encoding.UTF8.GetBytes(rune.ToString());
            int selectedBytes=!changed&&HasSelection?SelectionEnd-SelectionStart:0;
            if((ulong)(ByteLength-selectedBytes)+(uint)bytes.Length>MaximumBytes)break;
            if(selectedBytes>0)DeleteSelection();
            if(Anchor==Cursor)Anchor=-1;
            _utf8.InsertRange(Cursor,bytes);Cursor+=bytes.Length;changed=true;
        }
        if(changed)LastNotification=0x6c;return changed;
    }
    public bool ApplySourceKey(byte code,byte flags=0x80)
    {
        LastNotification=0;if((flags&0x80)==0)return false;
        bool shift=(flags&4)!=0,control=(flags&2)!=0;
        if(code==0x1f&&control){Anchor=0;Cursor=ByteLength;return true;}
        if(code==0x1d){LastNotification=0x6d;return true;}
        if(code is not(0x61 or 0x62 or 0x5e or 0x63 or 0x0f or 0x67))return false;
        if(code is 0x0f or 0x67)
        {
            if(!control&&Anchor>=0)
            {
                int spanStart=SelectionStart,spanEnd=SelectionEnd;Cursor=spanEnd;
                if(!ReadOnly&&spanEnd>spanStart)
                {
                    int removeStart=Math.Min(spanStart,ByteLength),removeEnd=Math.Min(spanEnd,ByteLength);
                    if(removeEnd>removeStart)_utf8.RemoveRange(removeStart,removeEnd-removeStart);
                    Cursor=spanStart;
                }
                Anchor=-1;
            }
            if(ReadOnly)return true;
            // Source713428 continues the actual Backspace/Delete operation
            //after normalizing/removing a selected span. Ctrl skips that phase
            //and preserves the raw anchor, even when it differs from Cursor.
            int first=code==0x0f?Previous(Cursor):Cursor,last=code==0x0f?Cursor:Next(Cursor);
            if(last>first)
            {
                int removeStart=Math.Min(first,ByteLength),removeEnd=Math.Min(last,ByteLength);
                if(removeEnd>removeStart)_utf8.RemoveRange(removeStart,removeEnd-removeStart);
                Cursor=first;LastNotification=0x6c;
            }
            else if(code==0x67)LastNotification=0x6c;
            return true;
        }
        if(control&&code is 0x61 or 0x62)
        {
            // Original word-motion helpers retain the raw selection anchor.
            //Do not substitute the desktop convention of clearing it here.
            //With no anchor, their first ordinary byte-boundary step supplies
            //the anchor before the helper scans the remainder of the word.
            if(Anchor<0)
            {
                int first=code==0x61?Previous(Cursor):Next(Cursor);
                if(shift)Anchor=Cursor;else if(first!=Cursor)Anchor=first;
            }
            Cursor=code==0x61?PreviousWord(Cursor):NextWord(Cursor);return true;
        }
        if(control&&code is 0x5e or 0x63)
        {
            if(shift&&Anchor<0)Anchor=Cursor;
            Cursor=code==0x5e?0:ByteLength;return true;
        }
        if(shift){if(Anchor<0)Anchor=Cursor;}
        else
        {
            // The original normalizes an existing selection to its upper byte
            //index before ordinary movement. This is observable before Draw.
            if(HasSelection)Cursor=SelectionEnd;
            Anchor=-1;
        }
        int prior=Cursor;
        Cursor=code switch{0x61=>Previous(Cursor),0x62=>Next(Cursor),0x5e=>0,_=>Math.Max(prior,ByteLength)};
        if(!shift&&(code==0x61||(code==0x62&&prior<ByteLength)))Anchor=Cursor;
        return true;
    }
    public void Clear(){_utf8.Clear();Cursor=0;Anchor=-1;LastNotification=0;}

    /// <summary>Actual28cffc uses the global float clock, twice its value,
    ///integer truncation and odd parity. There is no focus-triggered phase reset.</summary>
    public static bool CaretVisible(float clock)=>(int)(clock+clock)%2>0;
}
