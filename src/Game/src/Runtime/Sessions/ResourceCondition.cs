using System.Text.Json;
using TrainzLab.Engine;

namespace TrainzLab.Runtime.Sessions;

public sealed class ResourceCondition
{
    private readonly SourceAuthoredProductQueueInput83? _queue;
    private readonly string _product;
    private readonly int _amount;
    private readonly bool _atLeast;
    private readonly Func<string,string?> _productName;

    public ResourceCondition(JsonElement properties,Func<string,string,SourceAuthoredProductQueueInput83?> readQueue)
        : this(properties,readQueue,_=>null) { }

    public ResourceCondition(JsonElement properties,Func<string,string,SourceAuthoredProductQueueInput83?> readQueue,
        Func<string,string?> productName)
    {
        _productName=productName;
        var info=CompiledSessionProperties83.Find(properties,"queueinfo/")??properties;
        string target=CompiledSessionProperties83.Text(info,"target-object"),queue=CompiledSessionProperties83.Text(info,"queue");
        double amount=CompiledSessionProperties83.Number(info,"amount");
        if(!double.IsFinite(amount)||amount<int.MinValue||amount>int.MaxValue||Math.Truncate(amount)!=amount)
            throw new InvalidDataException("Resource amount must be an integer.");
        _amount=(int)amount;_atLeast=CompiledSessionProperties83.Flag(info,"queue-exceed",true);
        _product=CompiledSessionProperties83.Text(info,"product");_queue=readQueue(target,queue);
    }

    public bool Evaluate()
    {
        if(_queue is null)return false;
        if(_queue.Count==0&&!_atLeast&&_amount>0)return true;
        // Original DoesMatch compares the product Asset and selected KUID names.
        // The filter still reads the count of the particular admitted asset.
        string name=_productName(_product)??_product;
        foreach(var product in _queue.Products)
        {
            if((_productName(product.Key)??product.Key)!=name)continue;
            if(_atLeast?product.Value>=_amount:product.Value<_amount)return true;
        }
        return false;
    }
}
