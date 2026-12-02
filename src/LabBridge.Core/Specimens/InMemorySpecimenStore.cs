using System.Collections.Concurrent;

namespace LabBridge.Core.Specimens;

/// <summary>In-memory store used by tests and by the API when no SQL Server connection string is configured.</summary>
public sealed class InMemorySpecimenStore : ISpecimenStore
{
    private readonly ConcurrentDictionary<string, Specimen> _specimens = new();
    private readonly ConcurrentDictionary<string, List<AuditEntry>> _audit = new();
    private readonly object _gate = new();

    public Task<Specimen?> GetAsync(string barcode)
    {
        _specimens.TryGetValue(barcode, out var s);
        return Task.FromResult(s);
    }

    public Task<IReadOnlyList<Specimen>> ListAsync() =>
        Task.FromResult<IReadOnlyList<Specimen>>(_specimens.Values.OrderBy(s => s.Barcode).ToList());

    public Task SaveOrderAsync(OrderInfo o)
    {
        _specimens[o.SpecimenBarcode] = new Specimen(
            o.SpecimenBarcode, o.PatientId, o.PatientName, o.TestCode, o.TestName, "Ordered", new List<ObservationInfo>());
        return Task.CompletedTask;
    }

    public Task SaveObservationsAsync(string barcode, IReadOnlyList<ObservationInfo> observations)
    {
        lock (_gate)
        {
            var s = _specimens[barcode];
            var all = s.Observations.Concat(observations).ToList();
            _specimens[barcode] = s with { Status = "ResultsPosted", Observations = all };
        }
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<AuditEntry>> GetAuditAsync(string barcode)
    {
        lock (_gate)
        {
            IReadOnlyList<AuditEntry> copy = _audit.TryGetValue(barcode, out var list)
                ? list.OrderBy(e => e.Seq).ToList()
                : new List<AuditEntry>();
            return Task.FromResult(copy);
        }
    }

    public Task AppendAuditAsync(AuditEntry entry)
    {
        lock (_gate)
        {
            var list = _audit.GetOrAdd(entry.Barcode, _ => new List<AuditEntry>());
            if (list.Any(e => e.Seq == entry.Seq))
                throw new InvalidOperationException("Audit sequence already used for this specimen");
            list.Add(entry);
        }
        return Task.CompletedTask;
    }
}
