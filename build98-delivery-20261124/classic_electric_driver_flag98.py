"""Bind the original electric TrainCar engine flag to manual Driver ownership."""

edit("PreparedLocalVehicles98.cs",
    '''            OriginalDccDisabledByte = garratt || classicSteam || diesel''',
    '''            OriginalDccDisabledByte = powered''')
