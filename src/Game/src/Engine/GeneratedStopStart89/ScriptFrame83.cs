#if !TRAINZLAB_PLAYER
namespace TrainzLab.Engine.GeneratedStopStart89;

internal sealed record ClassValue(string Name);
internal sealed record Message(string Major,string Minor,Obj? Source);
internal sealed record WaitCase(string Major,string Minor,int Target);
internal sealed class Obj(string id,string cls)
{
    public string Id=id,Class=cls;
    public Dictionary<int,object?> Fields=new();
    public Dictionary<string,object?> Data=new();
    public object? Field(int key)=>Fields.GetValueOrDefault(key);
}
internal static class Values
{
    public static int Int(object? value)=>value switch{null=>0,int n=>n,bool b=>b?1:0,_=>throw new InvalidDataException("Generated GSL expected i32.")};
    public static bool Truth(object? value)=>value switch{null=>false,int n=>n!=0,bool b=>b,string s=>s.Length>0,_=>true};
    public static string Text(object? value)=>value switch{string s=>s,null=>"",_=>throw new InvalidDataException("Generated GSL expected string.")};
    public static List<object?> Array(object? value)=>value as List<object?>??throw new InvalidDataException("Generated GSL expected array.");
    public static object? Member(object? value,int key)=>value switch{Obj o=>o.Field(key),Message m when key==3=>m.Minor,Message m when key==4=>m.Source,null=>throw new InvalidDataException("ER_NullReference"),_=>throw new InvalidDataException("Unknown generated GSL member ABI.")};
    public static object? Pack(object? value)=>value switch{
        Obj o=>new Dictionary<string,object?>{{"ref",o.Id}},ClassValue c=>new Dictionary<string,object?>{{"class",c.Name}},
        Message m=>new Dictionary<string,object?>{{"message",new object?[]{m.Major,m.Minor,m.Source?.Id}}},
        List<object?> a=>a.Select(Pack).ToArray(),_=>value};
}
internal abstract class Host
{
    public virtual bool CanCast(string cls,string target)=>IsA(cls,target);
    public static bool IsA(string cls,string target)
    {
        var seen=new HashSet<string>();
        while(seen.Add(cls)){if(cls==target)return true;if(!Lifted.Parents.TryGetValue(cls,out var next)||next is null)return false;cls=next;}return false;
    }
    public abstract object? Invoke(object? receiver,int slot,object?[] arguments);
    public abstract void Hit(int method,int offset);
}
internal sealed class Frame(string signature,Obj self,object?[] args)
{
    public string Signature=signature;
    public Obj Self=self;
    public List<object?> Locals=new object?[]{self}.Concat(args).ToList(),Stack=new();
    public List<WaitCase> Waiting=new();
    public int Pc;
    public bool Done;
    public object? Result;
    public object? Pop(){if(Stack.Count==0)throw new InvalidDataException("Generated GSL stack underflow.");var v=Stack[^1];Stack.RemoveAt(Stack.Count-1);return v;}
    public object? Peek()=>Stack.Count==0?throw new InvalidDataException("Generated GSL stack underflow."):Stack[^1];
    public void Push(object? value)=>Stack.Add(value);
    public object? Local(int key)=>key<Locals.Count?Locals[key]:null;
    public void SetLocal(int key,object? value){while(Locals.Count<=key)Locals.Add(null);Locals[key]=value;}
    public void Subtract(){int b=Values.Int(Pop()),a=Values.Int(Pop());Push(unchecked(a-b));}
    public void Concat(){string b=Values.Text(Pop()),a=Values.Text(Pop());Push(a+b);}
    public void CompareStrings(){var b=Pop();var a=Pop();Push(a is null||b is null?a is null&&b is null?0:a is null?-1:1:Math.Sign(string.CompareOrdinal(Values.Text(a),Values.Text(b))));}
    public void LoadArray(){int n=Values.Int(Pop());Push(Values.Array(Pop())[n]);}
    public void Cast(string cls){if(Peek()is Obj o&&!Host.IsA(o.Class,cls))Stack[^1]=null;}
    public void Cast(Host host,string cls){if(Peek()is Obj o&&!host.CanCast(o.Class,cls))Stack[^1]=null;}
    public void NewArray(){int n=Values.Int(Pop());if(n<0||n>1048576)throw new InvalidDataException("Invalid generated array length.");Push(Enumerable.Repeat<object?>(null,n).ToList());}
    public void StoreArray(){var value=Pop();int n=Values.Int(Pop());var a=Values.Array(Pop());if(n<0||n>1048576)throw new InvalidDataException("Invalid generated array index.");while(a.Count<=n)a.Add(null);a[n]=value;}
    public void ReferenceCast(){/* GSL ref_cast materializes a reference view; CLR preserves the same referenced value. */}
    public void Invoke(Host host,int arity,int slot){var a=new object?[arity];for(int i=arity-1;i>=0;i--)a[i]=Pop();Push(host.Invoke(Pop(),slot,a));}
}

#endif
