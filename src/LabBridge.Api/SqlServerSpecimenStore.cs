using LabBridge.Core.Specimens;
using Microsoft.Data.SqlClient;

namespace LabBridge.Api;

/// <summary>SQL Server implementation of ISpecimenStore. Schema is in db/schema.sql.</summary>
public sealed class SqlServerSpecimenStore : ISpecimenStore
{
    private readonly string _connectionString;

    public SqlServerSpecimenStore(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<Specimen?> GetAsync(string barcode)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        Specimen? specimen = null;
        await using (var cmd = new SqlCommand(
            "SELECT Barcode, PatientId, PatientName, TestCode, TestName, Status FROM dbo.Specimens WHERE Barcode = @b", conn))
        {
            cmd.Parameters.AddWithValue("@b", barcode);
            await using var r = await cmd.ExecuteReaderAsync();
            if (await r.ReadAsync())
            {
                specimen = new Specimen(
                    r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5),
                    new List<ObservationInfo>());
            }
        }
        if (specimen is null) return null;

        var observations = new List<ObservationInfo>();
        await using (var cmd = new SqlCommand(
            "SELECT Code, Name, Value, Units, ReferenceRange, Flag, Status FROM dbo.Observations WHERE Barcode = @b ORDER BY Id", conn))
        {
            cmd.Parameters.AddWithValue("@b", barcode);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                observations.Add(new ObservationInfo(
                    r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetString(6)));
            }
        }
        return specimen with { Observations = observations };
    }

    public async Task<IReadOnlyList<Specimen>> ListAsync()
    {
        var barcodes = new List<string>();
        await using (var conn = new SqlConnection(_connectionString))
        {
            await conn.OpenAsync();
            await using var cmd = new SqlCommand("SELECT Barcode FROM dbo.Specimens ORDER BY Barcode", conn);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) barcodes.Add(r.GetString(0));
        }

        var result = new List<Specimen>();
        foreach (var b in barcodes)
        {
            var s = await GetAsync(b);
            if (s is not null) result.Add(s);
        }
        return result;
    }

    public async Task SaveOrderAsync(OrderInfo o)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(
            "INSERT INTO dbo.Specimens (Barcode, PatientId, PatientName, TestCode, TestName, Status) " +
            "VALUES (@b, @pid, @pn, @tc, @tn, 'Ordered')", conn);
        cmd.Parameters.AddWithValue("@b", o.SpecimenBarcode);
        cmd.Parameters.AddWithValue("@pid", o.PatientId);
        cmd.Parameters.AddWithValue("@pn", o.PatientName);
        cmd.Parameters.AddWithValue("@tc", o.TestCode);
        cmd.Parameters.AddWithValue("@tn", o.TestName);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task SaveObservationsAsync(string barcode, IReadOnlyList<ObservationInfo> observations)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

        foreach (var o in observations)
        {
            await using var cmd = new SqlCommand(
                "INSERT INTO dbo.Observations (Barcode, Code, Name, Value, Units, ReferenceRange, Flag, Status) " +
                "VALUES (@b, @c, @n, @v, @u, @r, @f, @s)", conn, tx);
            cmd.Parameters.AddWithValue("@b", barcode);
            cmd.Parameters.AddWithValue("@c", o.Code);
            cmd.Parameters.AddWithValue("@n", o.Name);
            cmd.Parameters.AddWithValue("@v", o.Value);
            cmd.Parameters.AddWithValue("@u", o.Units);
            cmd.Parameters.AddWithValue("@r", o.ReferenceRange);
            cmd.Parameters.AddWithValue("@f", o.Flag);
            cmd.Parameters.AddWithValue("@s", o.Status);
            await cmd.ExecuteNonQueryAsync();
        }

        await using (var upd = new SqlCommand("UPDATE dbo.Specimens SET Status = 'ResultsPosted' WHERE Barcode = @b", conn, tx))
        {
            upd.Parameters.AddWithValue("@b", barcode);
            await upd.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
    }

    public async Task<IReadOnlyList<AuditEntry>> GetAuditAsync(string barcode)
    {
        var list = new List<AuditEntry>();
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(
            "SELECT Seq, Barcode, Action, Actor, Detail, TimestampUtc, PrevHash, Hash " +
            "FROM dbo.AuditLog WHERE Barcode = @b ORDER BY Seq", conn);
        cmd.Parameters.AddWithValue("@b", barcode);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new AuditEntry(
                r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4),
                DateTime.SpecifyKind(r.GetDateTime(5), DateTimeKind.Utc), r.GetString(6), r.GetString(7)));
        }
        return list;
    }

    public async Task AppendAuditAsync(AuditEntry e)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(
            "INSERT INTO dbo.AuditLog (Barcode, Seq, Action, Actor, Detail, TimestampUtc, PrevHash, Hash) " +
            "VALUES (@b, @s, @a, @ac, @d, @t, @p, @h)", conn);
        cmd.Parameters.AddWithValue("@b", e.Barcode);
        cmd.Parameters.AddWithValue("@s", e.Seq);
        cmd.Parameters.AddWithValue("@a", e.Action);
        cmd.Parameters.AddWithValue("@ac", e.Actor);
        cmd.Parameters.AddWithValue("@d", e.Detail);
        cmd.Parameters.AddWithValue("@t", e.TimestampUtc);
        cmd.Parameters.AddWithValue("@p", e.PrevHash);
        cmd.Parameters.AddWithValue("@h", e.Hash);
        await cmd.ExecuteNonQueryAsync();
    }
}
