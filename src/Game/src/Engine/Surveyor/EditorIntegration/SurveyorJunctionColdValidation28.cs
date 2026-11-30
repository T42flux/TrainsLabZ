#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.IO;
using System.Linq;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal static partial class SurveyorJunctionColdValidation28
{
    internal static void ValidateDirectStockRetirements98(SurveyorDirectStockJunctionRetirement98[] retirements,
        byte[] originalRoute,byte[] originalSession,byte[] currentRoute,byte[] currentSession)
    {
        if (retirements.Length==0) return;
        CheckBank(false,originalRoute,currentRoute,originalSession,currentSession);
        CheckBank(true,originalSession,currentSession,originalRoute,currentRoute);

        void CheckBank(bool session,byte[] original,byte[] current,byte[] originalPeer,byte[] currentPeer)
        {
            var bank=retirements.Where(row=>row.Session==session).ToArray();
            if (bank.Length==0) return;
            SurveyorS1Source.ValidateDirectStockJunctionRetirements98(bank,session,original,current);
            var baseline=new SurveyorNativeRecords(original,0,9).Records.ToDictionary(row=>row.Id);
            var peerBefore=new SurveyorNativeRecords(originalPeer,0,9).Records.Select(row=>row.Id).ToHashSet();
            var peerNow=new SurveyorNativeRecords(currentPeer,0,9).Records.ToDictionary(row=>row.Id);
            foreach (var receipt in bank)
                if (!peerBefore.Contains(receipt.Id) && peerNow.TryGetValue(receipt.Id,out var peer) &&
                    peer.Tag==baseline[receipt.Id].Tag && peer.Asset==baseline[receipt.Id].Asset)
                    throw new InvalidDataException("A stock junction transfer cannot also retire the same actor.");
        }
    }

    internal static void AdmitDirectStockRetirements98(SurveyorS1Source route,SurveyorS1Source session,
        byte[] originalRoute,byte[] originalSession,SurveyorDirectStockJunctionRetirement98[]? retirements)
    {
        if (retirements is not { Length:>0 }) return;
        ValidateDirectStockRetirements98(retirements,originalRoute,originalSession,route.Encode(),session.Encode());
        route.AdmitDirectStockJunctionRetirements98(retirements.Where(row=>!row.Session),false,originalRoute);
        session.AdmitDirectStockJunctionRetirements98(retirements.Where(row=>row.Session),true,originalSession);
    }

    /// <summary>Same-context preflight before retiring a live editor. The saved
    /// region/resource provider is already verified against actual loaded meshes.
    /// Bind it BEFORE ValidateSceneReference reaches the added-bOnj guard.</summary>
    internal static void Validate(byte[] savedRouteObs,byte[] savedSessionObs,byte[] actualSceneRouteObs,byte[] actualOriginalSessionObs,SurveyorS1Catalog actualResources,SurveyorJunctionResource27 provider, Func<uint,uint,bool?>? bridgeSplitProof = null, Func<uint,bool>? retiredPlainSpan = null,SurveyorDirectStockJunctionRetirement98[]? stockRetirements=null,SurveyorStockJunctionMove98[]? stockMoves=null)
    {
        ArgumentNullException.ThrowIfNull(provider);provider.RequireActive();
        using var route=new SurveyorS1Source(savedRouteObs,actualResources);
        route.BindJunctionFactory27(provider,false);
        using var session=new SurveyorS1Source(savedSessionObs,actualResources);
        session.BindJunctionFactory27(provider,true);
        if (retiredPlainSpan is not null)
        {
            route.AdmitReopenedSpliceJunctions98(actualSceneRouteObs, retiredPlainSpan);
            session.AdmitReopenedSpliceJunctions98(actualOriginalSessionObs, retiredPlainSpan);
        }
        AdmitDirectStockRetirements98(route,session,actualSceneRouteObs,actualOriginalSessionObs,stockRetirements);
        AdmitDirectStockMoves98(route,session,actualSceneRouteObs,actualOriginalSessionObs,stockMoves);
        SurveyorS1Source.ValidateLayerMergeObsReference98(route,session,actualSceneRouteObs,actualOriginalSessionObs,bridgeSplitProof);
        _=session.FactoryJunctions28(true);_=session.SceneData;
    }
}
#endif
