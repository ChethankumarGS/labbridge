using System.Text;

namespace LabBridge.Core.Hl7;

/// <summary>MLLP framing used to carry HL7 over TCP: 0x0B message 0x1C 0x0D.</summary>
public static class Mllp
{
    public const byte StartBlock = 0x0B;
    public const byte EndBlock = 0x1C;
    public const byte CarriageReturn = 0x0D;

    public static byte[] Frame(string message)
    {
        var body = Encoding.UTF8.GetBytes(message);
        var framed = new byte[body.Length + 3];
        framed[0] = StartBlock;
        Buffer.BlockCopy(body, 0, framed, 1, body.Length);
        framed[^2] = EndBlock;
        framed[^1] = CarriageReturn;
        return framed;
    }

    /// <summary>
    /// Extracts one complete message from a receive buffer. Returns null until the end block
    /// followed by a carriage return has arrived.
    /// </summary>
    public static string? TryUnframe(IReadOnlyList<byte> buffer)
    {
        var start = -1;
        for (var i = 0; i < buffer.Count; i++)
        {
            if (buffer[i] == StartBlock) { start = i; break; }
        }
        if (start < 0) return null;

        for (var i = start + 1; i < buffer.Count - 1; i++)
        {
            if (buffer[i] == EndBlock && buffer[i + 1] == CarriageReturn)
            {
                var bytes = new byte[i - start - 1];
                for (var j = 0; j < bytes.Length; j++) bytes[j] = buffer[start + 1 + j];
                return Encoding.UTF8.GetString(bytes);
            }
        }
        return null;
    }
}
