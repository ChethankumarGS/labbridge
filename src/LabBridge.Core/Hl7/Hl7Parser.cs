namespace LabBridge.Core.Hl7;

public static class Hl7Parser
{
    private const char Sb = '\u000B'; // MLLP start block
    private const char Eb = '\u001C'; // MLLP end block

    /// <summary>Parses an HL7 v2 message. Accepts \r, \n or \r\n between segments and strips MLLP framing bytes.</summary>
    public static Hl7Message Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new Hl7Exception("Empty HL7 message");

        var cleaned = text.Replace(Sb.ToString(), string.Empty).Replace(Eb.ToString(), string.Empty);
        var lines = cleaned.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0 || !lines[0].StartsWith("MSH|", StringComparison.Ordinal))
            throw new Hl7Exception("Message must start with an MSH segment using '|' as field separator");

        var segments = new List<Hl7Segment>();
        foreach (var line in lines)
        {
            var raw = line.Split('|');
            var name = raw[0];
            if (name.Length != 3)
                throw new Hl7Exception($"Invalid segment name '{name}'");
            segments.Add(new Hl7Segment(name, raw));
        }

        var msg = new Hl7Message(segments);
        if (string.IsNullOrEmpty(msg.MessageType))
            throw new Hl7Exception("MSH-9 message type is missing");
        if (string.IsNullOrEmpty(msg.ControlId))
            throw new Hl7Exception("MSH-10 message control id is missing");
        return msg;
    }
}
