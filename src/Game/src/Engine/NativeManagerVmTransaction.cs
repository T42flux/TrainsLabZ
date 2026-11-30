using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Ordered duplex VM calls, separate from Frame. A VM native request
/// executes against current C# owners before the compiled caller resumes.</summary>
public sealed class NativeManagerVmTransaction
{
    private readonly TextReader input;
    private readonly TextWriter output;
    private readonly Func<string,uint,IReadOnlyList<JsonElement>,JsonElement> native;
    private long sequence;
    private readonly Stack<long> active=[];
    private bool broken;
    private readonly int simulationThread=Environment.CurrentManagedThreadId;
    public NativeManagerVmTransaction(TextReader input,TextWriter output,
        Func<string,uint,IReadOnlyList<JsonElement>,JsonElement> native)
    {this.input=input;this.output=output;this.native=native;}

    public JsonElement Call(long worldSequence,uint receiver,string className,string method,
        string signature,IReadOnlyList<JsonElement> arguments)
    {
        if(Environment.CurrentManagedThreadId!=simulationThread)
            throw new InvalidOperationException("Native VM transactions require their owning simulation thread.");
        if(broken)throw new InvalidOperationException("Native VM transaction stream is broken.");
        long id=checked(++sequence);long? parent=active.Count==0?null:active.Peek();active.Push(id);
        try
        {
            Write(new{kind="call",sequence=id,parent,worldSequence,receiver,className,method,signature,arguments});
            while(true)
            {
                var line=input.ReadLine()??throw new EndOfStreamException("VM closed during synchronous native transaction.");
                using var document=JsonDocument.Parse(line);var root=document.RootElement;
                if(root.GetProperty("sequence").GetInt64()!=id||root.GetProperty("worldSequence").GetInt64()!=worldSequence)
                    throw new InvalidDataException("Stale or reordered native VM transaction.");
                switch(root.GetProperty("kind").GetString())
                {
                    case "native":
                        long call=root.GetProperty("call").GetInt64();
                        try
                        {
                            var result=native(root.GetProperty("service").GetString()!,root.GetProperty("receiver").GetUInt32(),
                                root.GetProperty("arguments").EnumerateArray().Select(v=>v.Clone()).ToArray());
                            Write(new{kind="nativeResult",sequence=id,worldSequence,call,result});
                        }
                        catch(Exception error)
                        {
                            Write(new{kind="nativeFault",sequence=id,worldSequence,call,error=error.ToString()});
                        }
                        break;
                    case "done":return root.GetProperty("result").Clone();
                    case "fault":throw new NativeVmServiceException(root.GetProperty("error").GetString()!);
                    default:throw new InvalidDataException("Unknown native VM transaction response.");
                }
            }
        }
        catch(NativeVmServiceException){throw;}
        catch{broken=true;throw;}
        finally{active.Pop();}
    }
    private void Write(object value){output.WriteLine(JsonSerializer.Serialize(value));output.Flush();}
    public static JsonElement U32(uint value)=>JsonSerializer.SerializeToElement(new{type="u32",bits=value});
    public static JsonElement I32(int value)=>JsonSerializer.SerializeToElement(new{type="i32",bits=unchecked((uint)value)});
    public static JsonElement F32(float value)=>JsonSerializer.SerializeToElement(new{type="f32",bits=BitConverter.SingleToUInt32Bits(value)});
    public static JsonElement F64(double value)=>JsonSerializer.SerializeToElement(new{type="f64",bits=BitConverter.DoubleToUInt64Bits(value)});
    public static JsonElement Node(uint value)=>JsonSerializer.SerializeToElement(new{type="node",identity=value});
    public static JsonElement Null()=>JsonSerializer.SerializeToElement(new{type="null"});
    public static float ReadF32(JsonElement value)=>value.GetProperty("type").GetString()=="f32"
        ?BitConverter.UInt32BitsToSingle(value.GetProperty("bits").GetUInt32()):throw new InvalidDataException("Expected binary32 VM value.");
    public sealed class NativeVmServiceException(string message) : Exception(message);
}
