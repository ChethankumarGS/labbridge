namespace LabBridge.Core.Hl7;

public class Hl7Exception : Exception
{
    public Hl7Exception(string message) : base(message) { }
}

/// <summary>One HL7 v2 segment. Field numbers follow the HL7 spec (1-based).</summary>
public sealed class Hl7Segment
{
    private readonly string[] _raw;

    public Hl7Segment(string name, string[] raw)
    {
        Name = name;
        _raw = raw;
    }

    public string Name { get; }

    /// <summary>
    /// Returns HL7 field n. For MSH, field 1 is the field separator itself,
    /// so MSH-2 is the encoding characters and MSH-9 is the message type.
    /// Missing fields return an empty string.
    /// </summary>
    public string Get(int n)
    {
        if (Name == "MSH")
        {
            if (n == 1) return "|";
            var i = n - 1;
            return i < _raw.Length ? _raw[i] : string.Empty;
        }
        return n < _raw.Length ? _raw[n] : string.Empty;
    }

    /// <summary>Returns component c (1-based) of field n.</summary>
    public string GetComponent(int n, int c)
    {
        var parts = Get(n).Split('^');
        return c - 1 < parts.Length ? parts[c - 1] : string.Empty;
    }
}

public sealed class Hl7Message
{
    public Hl7Message(IReadOnlyList<Hl7Segment> segments)
    {
        Segments = segments;
    }

    public IReadOnlyList<Hl7Segment> Segments { get; }

    public Hl7Segment Msh => Segments[0];

    public string MessageType => Msh.GetComponent(9, 1);

    public string TriggerEvent => Msh.GetComponent(9, 2);

    public string ControlId => Msh.Get(10);

    public string SendingApplication => Msh.Get(3);

    public IEnumerable<Hl7Segment> Find(string name) => Segments.Where(s => s.Name == name);

    public Hl7Segment? First(string name) => Segments.FirstOrDefault(s => s.Name == name);
}
