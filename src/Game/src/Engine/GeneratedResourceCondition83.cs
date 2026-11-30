#if TRAINZLAB_PLAYER
using System.Text.Json;
namespace TrainzLab.Engine;
internal sealed class GeneratedResourceCondition83
{
    private readonly Runtime.Sessions.ResourceCondition _condition;
    public GeneratedResourceCondition83(JsonElement properties,Func<string,string,SourceAuthoredProductQueueInput83?> readQueue,
        Func<string,string?> productName)
    {_condition=new(properties,readQueue,productName);}
    public bool Evaluate()=>_condition.Evaluate();
}
#else
using System.Text.Json;
using TrainzLab.Engine.GeneratedScript83;
using ResourceBody=TrainzLab.Engine.GeneratedResource83.Lifted;

namespace TrainzLab.Engine;

/// <summary>Original ResourceCheckInfo.DoesMatch body bound to the current
/// native queue readback. Product filters retain their actual asset receiver.</summary>
internal sealed class GeneratedResourceCondition83:Host
{
    private readonly SourceAuthoredProductQueueInput83? queue;
    private readonly Obj self=new("resource-check","ResourceCheckInfo"),target=new("target","MapObject"),queueObject=new("queue","ProductQueue"),productKuid=new("kuid","KUID");
    private readonly Dictionary<string,Obj> products=new(StringComparer.Ordinal);
    private readonly string targetName,queueName;
    private int steps;
    public GeneratedResourceCondition83(JsonElement properties,Func<string,string,SourceAuthoredProductQueueInput83?> readQueue,
        Func<string,string?> productName)
    {
        var info=CompiledSessionProperties83.Find(properties,"queueinfo/")??properties;
        targetName=CompiledSessionProperties83.Text(info,"target-object");queueName=CompiledSessionProperties83.Text(info,"queue");
        double number=CompiledSessionProperties83.Number(info,"amount");
        if(number<int.MinValue||number>int.MaxValue||Math.Truncate(number)!=number)throw new InvalidDataException("Original ResourceCheck amount is not int32.");
        self.Fields[8]=queueName;self.Fields[9]=productKuid;self.Fields[10]=(int)number;
        self.Fields[14]=CompiledSessionProperties83.Flag(info,"queue-exceed",true)?1:0;self.Fields[15]=targetName;
        string product=CompiledSessionProperties83.Text(info,"product");
        productKuid.Data["name"]=productName(product)??product;
        queue=readQueue(targetName,queueName);
        if(queue is not null)
            foreach(string key in queue.Products.Keys)
            {
                var asset=new Obj("product:"+key,"Asset");
                asset.Data["name"]=productName(key)??key;
                asset.Data["kuid"]=key;
                products.Add(key,asset);
            }
    }
    public bool Evaluate()
    {
        var f=new Frame("$bool@ResourceCheckInfo::DoesMatch()",self,[]);
        ResourceBody.Run(f,this);if(!f.Done)throw new InvalidDataException("Unexpected resource predicate suspension.");return Values.Truth(f.Result);
    }
    public override void Hit(int method,int offset){if(++steps>100000)throw new InvalidDataException("Generated resource execution budget exceeded.");}
    public override object? Invoke(object? receiver,int slot,object?[] arguments)
    {
        string cls=receiver switch{Obj o=>o.Class,ClassValue c=>c.Name,_=>throw new InvalidDataException("Generated resource receiver is null.")};
        if(!ResourceBody.Tables.TryGetValue(cls,out var table)||!table.TryGetValue(slot,out var signature))throw new InvalidDataException("Unknown original resource slot.");
        var obj=receiver as Obj;
        switch(signature[(signature.IndexOf('@')+1)..])
        {
            case "Router::GetGameObject(string)":return Values.Text(arguments[0])==targetName&&queue is not null?target:null;
            case "MapObject::GetQueue(string)":return ReferenceEquals(obj,target)&&Values.Text(arguments[0])==queueName&&queue is not null?queueObject:null;
            case "ProductQueue::GetQueueCount()":return queue?.Count??throw new InvalidDataException("Missing native queue.");
            case "ProductQueue::GetProductList()":return products.Values.Cast<object?>().ToList();
            case "Asset::GetName()":case "KUID::GetName()":return obj!.Data["name"];
            case "Constructors::NewProductFilter()":return new Obj("filter","ProductFilter");
            case "ProductFilter::AddProduct(Asset)":obj!.Data["asset"]=arguments[0];return null;
            case "ProductQueue::CountProductMatching(ProductFilter)":
                var filter=arguments[0]as Obj??throw new InvalidDataException("No source ProductFilter.");
                var asset=filter.Data.GetValueOrDefault("asset")as Obj??throw new InvalidDataException("No original filter product.");
                return queue!.Products[Values.Text(asset.Data["kuid"])];
            case "Interface::Log(string)":return null; // Original diagnostic text has no gameplay effect.
            default:throw new InvalidDataException("No live generated resource binding: "+signature);
        }
    }
}

#endif
