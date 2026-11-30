#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;

namespace TrainzLab.Engine.Surveyor.Backend21;

/// <summary>Concrete IDisposable ownership, not a publication callback/ACK.
/// Reverse retirement attempts every owner exactly once and keeps every error.</summary>
public sealed class SurveyorOwnedResources21 : IDisposable
{
    private readonly List<IDisposable> _owned=new();
    private readonly HashSet<IDisposable> _identities=new(ReferenceEqualityComparer.Instance);
    private bool _closed;
    public T Own<T>(T resource)where T:class,IDisposable
    {
        ArgumentNullException.ThrowIfNull(resource);if(_closed)throw new ObjectDisposedException(nameof(SurveyorOwnedResources21));
        if(!_identities.Add(resource))throw new InvalidOperationException("An actual resource owner was registered twice.");_owned.Add(resource);return resource;
    }
    public void TransferAll()
    {if(_closed)throw new ObjectDisposedException(nameof(SurveyorOwnedResources21));_owned.Clear();_identities.Clear();_closed=true;}
    private List<Exception> Retire()
    {
        var errors=new List<Exception>();if(_closed)return errors;_closed=true;
        for(int i=_owned.Count-1;i>=0;i--)try{_owned[i].Dispose();}catch(Exception failure){errors.Add(failure);}
        _owned.Clear();_identities.Clear();return errors;
    }
    public void Abort(Exception original)
    {
        var errors=Retire();if(errors.Count==0)return;errors.Insert(0,original);
        throw new AggregateException("Original construction/publication failure and actual owner cleanup failures.",errors);
    }
    public void Dispose(){var errors=Retire();if(errors.Count>0)throw new AggregateException("Actual owner retirement failed.",errors);}
}
#endif
