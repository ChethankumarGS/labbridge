namespace LabBridge.Core.Hl7;

public static class Hl7Ack
{
    /// <summary>Builds an ACK. Code is AA (accepted), AE (application error) or AR (rejected).</summary>
    public static string Build(string incomingControlId, string code, string text, DateTime? nowUtc = null)
    {
        var ts = (nowUtc ?? DateTime.UtcNow).ToString("yyyyMMddHHmmss");
        var safeText = text.Replace('|', '/').Replace('\r', ' ').Replace('\n', ' ');
        return $"MSH|^~\\&|LABBRIDGE|LAB|||{ts}||ACK|ACK{ts}|P|2.5\rMSA|{code}|{incomingControlId}|{safeText}\r";
    }
}
