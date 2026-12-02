using LabBridge.Core.Specimens;

namespace LabBridge.Core.Hl7;

/// <summary>Maps parsed HL7 v2 ORM^O01 (order) and ORU^R01 (result) messages to LabBridge records.</summary>
public static class Hl7Mapper
{
    public static OrderInfo ToOrder(Hl7Message msg)
    {
        if (msg.MessageType != "ORM")
            throw new Hl7Exception($"Expected ORM message, got {msg.MessageType}");

        var pid = msg.First("PID") ?? throw new Hl7Exception("PID segment is required");
        var obr = msg.First("OBR") ?? throw new Hl7Exception("OBR segment is required");

        return new OrderInfo(
            msg.ControlId,
            pid.GetComponent(3, 1),
            FormatName(pid.Get(5)),
            SpecimenBarcode(msg, obr),
            obr.GetComponent(4, 1),
            obr.GetComponent(4, 2));
    }

    public static ResultInfo ToResult(Hl7Message msg)
    {
        if (msg.MessageType != "ORU")
            throw new Hl7Exception($"Expected ORU message, got {msg.MessageType}");

        var pid = msg.First("PID") ?? throw new Hl7Exception("PID segment is required");
        var obr = msg.First("OBR") ?? throw new Hl7Exception("OBR segment is required");

        var observations = msg.Find("OBX")
            .Select(o => new ObservationInfo(
                o.GetComponent(3, 1),
                o.GetComponent(3, 2),
                o.Get(5),
                o.Get(6),
                o.Get(7),
                o.Get(8),
                o.Get(11)))
            .ToList();

        if (observations.Count == 0)
            throw new Hl7Exception("ORU message has no OBX segments");

        return new ResultInfo(msg.ControlId, pid.GetComponent(3, 1), SpecimenBarcode(msg, obr), observations);
    }

    // Specimen barcode: SPM-2 when the message carries an SPM segment, otherwise the OBR-3 filler order number.
    private static string SpecimenBarcode(Hl7Message msg, Hl7Segment obr)
    {
        var spm = msg.First("SPM");
        var fromSpm = spm?.GetComponent(2, 1) ?? string.Empty;
        var code = !string.IsNullOrWhiteSpace(fromSpm) ? fromSpm : obr.GetComponent(3, 1);
        if (string.IsNullOrWhiteSpace(code))
            throw new Hl7Exception("Specimen barcode missing (SPM-2 or OBR-3)");
        return code.Trim();
    }

    // HL7 XPN is family^given; render as "given family".
    private static string FormatName(string xpn)
    {
        var parts = xpn.Split('^');
        var family = parts.Length > 0 ? parts[0] : string.Empty;
        var given = parts.Length > 1 ? parts[1] : string.Empty;
        return $"{given} {family}".Trim();
    }
}
