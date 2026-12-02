"""Keep newer route-owned profile banks out of the legacy stock donor scan."""

edit("NativeTrainStockBroker93.cs",
    """                byte[] bytes = File.ReadAllBytes(file);
                string sha = NativeTrainAuthoringBank93.Hash(bytes);""",
    """                byte[] bytes = File.ReadAllBytes(file);
                // Profile4 owners bind to their own route, queues and placement
                // tables in HighlandTrainAuthoring98. This shared donor broker
                // takes the distinct profile3 train blocks and route TRCs.
                if (name == "profile.dat" && bytes.Length >= sizeof(uint) &&
                    System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes) == 4)
                    continue;
                string sha = NativeTrainAuthoringBank93.Hash(bytes);""")
