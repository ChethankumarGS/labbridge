using System.Security.Cryptography;
using System.Text;

namespace LabBridge.Core.Specimens;

/// <summary>
/// Append-only chain-of-custody log. Each entry stores the hash of the previous entry, so editing
/// or deleting an earlier row breaks every hash after it and Verify reports the first broken sequence number.
/// </summary>
public static class AuditChain
{
    public const string GenesisHash = "0000000000000000000000000000000000000000000000000000000000000000";

    public static AuditEntry Next(
        AuditEntry? previous,
        string barcode,
        string action,
        string actor,
        string detail,
        DateTime timestampUtc)
    {
        var seq = previous is null ? 1 : previous.Seq + 1;
        var prevHash = previous?.Hash ?? GenesisHash;
        // Store timestamps at second precision so the value round-trips through any database column.
        var ts = new DateTime(timestampUtc.Ticks - timestampUtc.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
        var hash = ComputeHash(prevHash, seq, barcode, action, actor, detail, ts);
        return new AuditEntry(seq, barcode, action, actor, detail, ts, prevHash, hash);
    }

    public static string ComputeHash(
        string prevHash, int seq, string barcode, string action, string actor, string detail, DateTime timestampUtc)
    {
        var payload = string.Join("|", prevHash, seq, barcode, action, actor, detail, timestampUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture));
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    /// <summary>Returns null when the chain is intact, otherwise the sequence number of the first bad entry.</summary>
    public static int? Verify(IReadOnlyList<AuditEntry> entries)
    {
        var prevHash = GenesisHash;
        var expectedSeq = 1;
        foreach (var e in entries.OrderBy(x => x.Seq))
        {
            if (e.Seq != expectedSeq || e.PrevHash != prevHash)
                return e.Seq;
            var recomputed = ComputeHash(e.PrevHash, e.Seq, e.Barcode, e.Action, e.Actor, e.Detail, e.TimestampUtc);
            if (recomputed != e.Hash)
                return e.Seq;
            prevHash = e.Hash;
            expectedSeq++;
        }
        return null;
    }
}
