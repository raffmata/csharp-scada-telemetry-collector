namespace ScadaCollector.Core.Protocol;

public static class ModbusFrameCodec
{
    public const byte FunctionReadHoldingRegisters = 0x03;

    public static ushort ComputeCrc16(ReadOnlySpan<byte> data)
    {
        ushort crc = 0xFFFF;
        for (int i = 0; i < data.Length; i++)
        {
            crc ^= data[i];
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 0x0001) != 0
                    ? (ushort)((crc >> 1) ^ 0xA001)
                    : (ushort)(crc >> 1);
            }
        }
        return crc;
    }

    public static byte[] BuildReadHoldingRegistersRtu(byte unitId, ushort startAddress, ushort registerCount)
    {
        byte[] frame = new byte[8];
        frame[0] = unitId;
        frame[1] = FunctionReadHoldingRegisters;
        frame[2] = (byte)(startAddress >> 8);
        frame[3] = (byte)(startAddress & 0xFF);
        frame[4] = (byte)(registerCount >> 8);
        frame[5] = (byte)(registerCount & 0xFF);

        ushort crc = ComputeCrc16(frame.AsSpan(0, 6));
        frame[6] = (byte)(crc & 0xFF);        // CRC low byte first per Modbus RTU
        frame[7] = (byte)((crc >> 8) & 0xFF); // CRC high byte
        return frame;
    }

    public static bool TryParseReadHoldingRegistersResponseRtu(
        ReadOnlySpan<byte> frame,
        out byte unitId,
        out ushort[] registers)
    {
        unitId = 0;
        registers = Array.Empty<ushort>();

        // Minimum: unit(1) + func(1) + byteCount(1) + 1 reg(2) + crc(2) = 7 bytes
        if (frame.Length < 7 || frame[1] != FunctionReadHoldingRegisters)
        {
            return false;
        }

        byte byteCount = frame[2];
        if (byteCount == 0 || (byteCount % 2) != 0 || frame.Length != 3 + byteCount + 2)
        {
            return false;
        }

        ushort expectedCrc = ComputeCrc16(frame.Slice(0, frame.Length - 2));
        ushort actualCrc = (ushort)(frame[^2] | (frame[^1] << 8));
        if (expectedCrc != actualCrc)
        {
            return false;
        }

        unitId = frame[0];
        int regCount = byteCount / 2;
        registers = new ushort[regCount];
        for (int i = 0; i < regCount; i++)
        {
            int offset = 3 + (i * 2);
            registers[i] = (ushort)((frame[offset] << 8) | frame[offset + 1]);
        }
        return true;
    }

    public static byte[] BuildTcpReadHoldingRegisters(
        ushort transactionId,
        byte unitId,
        ushort startAddress,
        ushort registerCount)
    {
        return new byte[]
        {
            (byte)(transactionId >> 8),
            (byte)(transactionId & 0xFF),
            0x00, 0x00, // Protocol ID = 0 (Modbus)
            0x00, 0x06, // Remaining length = 6 bytes
            unitId,
            FunctionReadHoldingRegisters,
            (byte)(startAddress >> 8),
            (byte)(startAddress & 0xFF),
            (byte)(registerCount >> 8),
            (byte)(registerCount & 0xFF)
        };
    }
}
