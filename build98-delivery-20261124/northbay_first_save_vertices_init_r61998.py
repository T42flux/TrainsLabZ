"""Keep the exact DAT4 point bypass independent of scene construction order."""

edit("SurveyorProfileJunctions98.cs", """        private byte[] StripOpenedProfileJunctions98(byte[] profile)
            => _actualScene18.Assets.NorthbayFirstSave98 is not null ? profile :
                NativeProfileJunctions98.RequireAndStrip(_originalTrainProfile93,profile,_openedProfileJunctions98);""", """        private byte[] StripOpenedProfileJunctions98(byte[] profile)
            => NorthbayFirstSaveEditor98.ExactDat(profile) ? profile :
                NativeProfileJunctions98.RequireAndStrip(_originalTrainProfile93,profile,_openedProfileJunctions98);""")
