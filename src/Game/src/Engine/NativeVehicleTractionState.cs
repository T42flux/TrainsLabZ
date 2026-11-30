using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrainzLab.Engine;

/// <summary>The five original TrainCar contact/traction stores b38/b3c/b40/
/// b44/b48 and immutable source specification2d8. All physical consumers of
/// one car share this owner; obsolete Train.SetAdhesion does not write it.</summary>
public sealed class NativeVehicleTractionState
{
    public float DefaultMaximum {get;}
    public float Maximum {get;set;}
    public float Slip {get;set;}=.25f;
    public float Momentum {get;set;}=.13f;
    public float Sanded {get;set;}=1.1f;
    public float Normal {get;set;}=1f;
    public NativeVehicleTractionState(float defaultMaximum)
    {
        if(!float.IsFinite(defaultMaximum)||defaultMaximum<0)throw new InvalidDataException("Invalid source traction specification.");
        DefaultMaximum=Maximum=defaultMaximum;
    }
    public bool TrySet(string method,float value,bool permissionActive=false,bool authorised=false)
        =>Set(method,value,permissionActive,authorised)==SetResult.Applied;
    public enum SetResult {Applied,PermissionDenied,InvalidValue,UnknownMethod,MissingOwner}
    /// <summary>Preserves the original distinction: a manager permission
    /// denial returns silently before examining the value; an invalid value
    /// enters the VM error path. The script bridge owns that error delivery.</summary>
    public SetResult Set(string method,float value,bool permissionActive=false,bool authorised=false)
    {
        if(permissionActive&&!authorised)return SetResult.PermissionDenied;
        switch(method)
        {
            case "SetWheelslipMomentumMultiplier":if(!(value>0))return SetResult.InvalidValue;Momentum=value;return SetResult.Applied;
            case "SetTractionMultiplier":if(!(value>0))return SetResult.InvalidValue;Normal=value;return SetResult.Applied;
            case "SetSandingTractionMultiplier":if(!(value>=1))return SetResult.InvalidValue;Sanded=value;return SetResult.Applied;
            case "SetWheelslipTractionMultiplier":if(!(value>0&&value<=1))return SetResult.InvalidValue;Slip=value;return SetResult.Applied;
            case "SetMaximumTractiveEffort":
                if(!(value>=0))return SetResult.InvalidValue;
                Maximum=value;
                float ratio=value/DefaultMaximum;
                // ARM's generated0/0 NaN is positive canonical7fc00000,
                // whereas the host division generates negativeffc00000.
                Normal=float.IsNaN(ratio)?BitConverter.UInt32BitsToSingle(0x7fc00000):ratio;
                return SetResult.Applied;
            default:return SetResult.UnknownMethod;
        }
    }
    public float Get(string method)=>method switch
    {
        "GetWheelslipMomentumMultiplier"=>Momentum,
        "GetTractionMultiplier"=>Normal,
        "GetSandingTractionMultiplier"=>Sanded,
        "GetWheelslipTractionMultiplier"=>Slip,
        "GetMaximumTractiveEffort"=>Maximum,
        "GetDefaultMaximumTractiveEffort"=>DefaultMaximum,
        _=>throw new ArgumentException("Unknown original Vehicle traction getter.",nameof(method)),
    };
    [JsonConverter(typeof(SnapshotJsonConverter))]
    public sealed record Snapshot(float DefaultMaximum,float Maximum,float Slip,float Momentum,float Sanded,float Normal)
    {
        // SetMaximumTractiveEffort(0) on an unpowered source car has a zero
        // specification, so the unchanged ARM setter produces this exact
        // canonical0/0 word. Its continuation carries bits, not a JSON NaN.
        public bool HasSourceNormalWord()=>DefaultMaximum==0&&Maximum==0&&
            BitConverter.SingleToUInt32Bits(Normal)==0x7fc00000u;
        public bool Valid()=>float.IsFinite(DefaultMaximum)&&DefaultMaximum>=0&&float.IsFinite(Maximum)&&
            float.IsFinite(Slip)&&float.IsFinite(Momentum)&&float.IsFinite(Sanded)&&
            (float.IsFinite(Normal)||HasSourceNormalWord());
    }

    /// <summary>Finite legacy snapshots retain their six numeric fields.
    /// The sole designated source0/0 case replaces normal with normalWord;
    /// all other nonfinite state and ambiguous carriers remain rejected.</summary>
    public sealed class SnapshotJsonConverter : JsonConverter<Snapshot>
    {
        private static string Name(string value,JsonSerializerOptions options)
            =>options.PropertyNamingPolicy?.ConvertName(value)??value;
        public override Snapshot Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)
        {
            using var document=JsonDocument.ParseValue(ref reader);var root=document.RootElement;
            if(root.ValueKind!=JsonValueKind.Object)throw new JsonException("Invalid vehicle traction snapshot.");
            bool Find(string name,out JsonElement value)
            {
                name=Name(name,options);value=default;int count=0;
                foreach(var property in root.EnumerateObject())
                    if(string.Equals(property.Name,name,options.PropertyNameCaseInsensitive?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal))
                    {value=property.Value;count++;}
                if(count>1)throw new JsonException("Duplicate vehicle traction field: "+name);
                return count==1;
            }
            float Number(string name)
            {
                if(!Find(name,out var element)||element.ValueKind!=JsonValueKind.Number||
                    !element.TryGetSingle(out float value)||!float.IsFinite(value))
                    throw new JsonException("Invalid finite vehicle traction field: "+name);
                return value;
            }
            float maximumDefault=Number(nameof(Snapshot.DefaultMaximum)),maximum=Number(nameof(Snapshot.Maximum)),
                slip=Number(nameof(Snapshot.Slip)),momentum=Number(nameof(Snapshot.Momentum)),sanded=Number(nameof(Snapshot.Sanded));
            bool hasNormal=Find(nameof(Snapshot.Normal),out _),hasWord=Find("NormalWord",out var word);
            if(hasNormal==hasWord)throw new JsonException("Vehicle traction needs exactly one normal carrier.");
            float normal;
            if(hasWord)
            {
                if(word.ValueKind!=JsonValueKind.Number||!word.TryGetUInt32(out uint bits)||bits!=0x7fc00000u||
                    maximumDefault!=0||maximum!=0)
                    throw new JsonException("Invalid original vehicle traction normal word.");
                normal=BitConverter.UInt32BitsToSingle(bits);
            }
            else normal=Number(nameof(Snapshot.Normal));
            var result=new Snapshot(maximumDefault,maximum,slip,momentum,sanded,normal);
            if(!result.Valid())throw new JsonException("Invalid source vehicle traction continuation.");
            return result;
        }
        public override void Write(Utf8JsonWriter writer,Snapshot value,JsonSerializerOptions options)
        {
            if(!value.Valid())throw new JsonException("Invalid source vehicle traction continuation.");
            writer.WriteStartObject();
            writer.WriteNumber(Name(nameof(Snapshot.DefaultMaximum),options),value.DefaultMaximum);
            writer.WriteNumber(Name(nameof(Snapshot.Maximum),options),value.Maximum);
            writer.WriteNumber(Name(nameof(Snapshot.Slip),options),value.Slip);
            writer.WriteNumber(Name(nameof(Snapshot.Momentum),options),value.Momentum);
            writer.WriteNumber(Name(nameof(Snapshot.Sanded),options),value.Sanded);
            if(value.HasSourceNormalWord())writer.WriteNumber(Name("NormalWord",options),0x7fc00000u);
            else writer.WriteNumber(Name(nameof(Snapshot.Normal),options),value.Normal);
            writer.WriteEndObject();
        }
    }
    public Snapshot Capture()=>new(DefaultMaximum,Maximum,Slip,Momentum,Sanded,Normal);
    internal void ValidateContinuation98(Snapshot saved)
    {
        // Preserve the designated source 0/0 word through its explicit carrier.
        if(!saved.Valid()||BitConverter.SingleToUInt32Bits(saved.DefaultMaximum)!=BitConverter.SingleToUInt32Bits(DefaultMaximum))
            throw new InvalidDataException("Invalid or changed source vehicle traction continuation.");
    }
    public void Restore(Snapshot saved)
    {
        ValidateContinuation98(saved);
        Maximum=saved.Maximum;Slip=saved.Slip;Momentum=saved.Momentum;Sanded=saved.Sanded;Normal=saved.Normal;
    }
}
