"""Uninstall a Driver world when a late source binding refuses it."""

edit("NativeNormalSession.cs",
    '''            if(request.DetachedPublication86)
            {
                try{session.Dispose();}
                catch(Exception cleanupFailure){throw new AggregateException("Detached native preparation and cleanup failed.",preparationFailure,cleanupFailure);}
                throw;
            }
            //Only this new owner is released; a failed candidate cannot keep
            //the host's permission callback or its retained render policy.
            session._releaseSignalPermission83?.Invoke();session._releaseSignalPermission83=null;
            world.ClearLegacySignalLighting83();
            throw;''',
    '''            // Dispose the partially installed world and its callbacks on either entry path.
            // The failed TrainSim keeps its retired geometry and cannot be reused for composition.
            try { session.Dispose(); }
            catch (Exception cleanupFailure)
            {
                throw new AggregateException("Native session preparation and cleanup failed.", preparationFailure, cleanupFailure);
            }
            throw;''')
