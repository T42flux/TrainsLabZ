namespace TrainzLab.Engine
{
    using System;
    using System.IO;
    using System.Security.Cryptography;
    using System.Text.Json;

    /// <summary>A NEW source participant begins observing after acceptance.
    /// These fields are explicitly not recovered historical activity/counters.
    /// The external committed progress ledger is never embedded or rolled back.</summary>
    public sealed class LegacyAchievementUpgrade83
    {
        public const string Policy="legacy-v2/new-achievements-from-acceptance-boundary/1";
        public sealed record State83(string Policy,string OriginalSnapshotSha256,string OriginalNativeSha256,
            string ExternalStorePath,string ExternalStoreOriginSha256,double BornAtClock,ulong NativeObservedPrefix,
            bool DccObserved,bool CabObserved,double LastInputClock,bool ExternalStoreWasAbsent=false);
        public State83 State {get;private set;}
        public LegacyAchievementUpgrade83(State83 state)
        {
            if(state.Policy!=Policy||state.OriginalSnapshotSha256.Length!=64||state.OriginalNativeSha256.Length!=64||state.ExternalStoreOriginSha256.Length!=64||
                !Path.IsPathFullyQualified(state.ExternalStorePath)||!double.IsFinite(state.BornAtClock)||state.BornAtClock<0||
                !double.IsFinite(state.LastInputClock)||state.LastInputClock<state.BornAtClock)
                throw new InvalidDataException("Legacy new-participant epoch identity/boundary differs.");
            State=state;
        }
        public static LegacyAchievementUpgrade83 Begin(string policy,string originalSha,string nativeSha,
            string externalStorePath,string expectedStoreSha,double acceptedClock,ulong nativeObservedPrefix)
        {
            if(policy!=Policy)throw new InvalidDataException("Explicit version-upgrade policy required.");
            string path=Path.GetFullPath(externalStorePath);
            ValidateExternalStore(path,expectedStoreSha);
            return new(new(Policy,originalSha,nativeSha,path,expectedStoreSha,acceptedClock,nativeObservedPrefix,false,false,acceptedClock));
        }
        public static LegacyAchievementUpgrade83 BeginWithAuthoritativeAbsence(string policy,string originalSha,string nativeSha,string externalStorePath,double acceptedClock,ulong nativeObservedPrefix)
        {
            if(policy!=Policy)throw new InvalidDataException("Explicit version-upgrade policy required.");
            string path=Path.GetFullPath(externalStorePath);ValidateAuthoritativeAbsence(path);
            return new(new(Policy,originalSha,nativeSha,path,AbsenceReceipt(path),acceptedClock,nativeObservedPrefix,false,false,acceptedClock,true));
        }
        public static string AbsenceReceipt(string path)=>Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("authoritative-absence-local-soup78/1:"+Path.GetFullPath(path)))).ToLowerInvariant();
        public static void ValidateAuthoritativeAbsence(string path)
        {
            try{_=File.GetAttributes(path);}
            catch(FileNotFoundException){return;}
            catch(DirectoryNotFoundException){return;}
            // Permission/IO errors are not absence and intentionally propagate.
            throw new InvalidDataException("The authoritative achievement store is present; it cannot be replaced with an absent/empty ledger.");
        }
        public static void ValidateInitialAuthority(State83 state)
        {
            if(state.ExternalStoreWasAbsent)
            {if(state.ExternalStoreOriginSha256!=AbsenceReceipt(state.ExternalStorePath))throw new InvalidDataException("Authoritative absence receipt differs.");ValidateAuthoritativeAbsence(state.ExternalStorePath);}
            else ValidateExternalStore(state.ExternalStorePath,state.ExternalStoreOriginSha256);
        }
        public static void ValidateExternalStore(string path,string expectedSha)
        {
            // No DirectAchievementStore constructed here: even its lock file
            // belongs to the real adopting host. This gate is read-only.
            byte[] bytes=File.ReadAllBytes(path);
            if(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()!=expectedSha)throw new InvalidDataException("Authoritative global achievement store changed; reprepare, never reset it.");
            using var document=JsonDocument.Parse(bytes);var root=document.RootElement;
            if(root.GetProperty("schema").GetString()!=DirectAchievementStore83.Schema||root.GetProperty("kuid").GetString()!=DirectAchievementStore83.Owner||
                root.GetProperty("values").ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Explicit authoritative global achievement store required.");
        }
        /// <returns>True on this mode's first accepted NEW input. The actual
        /// source runtime must move its observation-clock baseline to now so
        /// idle time before that first input cannot become driving progress.</returns>
        public bool Activity(bool cab,double now)
        {
            if(!double.IsFinite(now)||now<State.BornAtClock||now<State.LastInputClock)throw new InvalidDataException("New achievement activity predates its accepted epoch.");
            bool first=cab?!State.CabObserved:!State.DccObserved;
            State=State with{CabObserved=State.CabObserved||cab,DccObserved=State.DccObserved||!cab,LastInputClock=now};return first;
        }
        public bool AllowsDriving(int physicsModel)=>physicsModel==2?State.CabObserved:State.DccObserved;
        public DirectAchievementRuntime83.RuntimeState83 NewRuntimeState(string exactProviderSha)
        {
            float clock=(float)State.BornAtClock;if(!float.IsFinite(clock))throw new InvalidDataException("Upgrade clock cannot enter the source f32 observation owner.");
            // The literals are the pinned current constructor's new UI/queue
            // defaults. They are never labelled recovered historical values.
            return new("trainzlab-direct-achievements/2",exactProviderSha,clock,0,0,null,1258,600,0,Array.Empty<DirectAchievementRuntime83.PendingGrant83>());
        }
    }
}
