using LabBridge.Core.Hl7;

namespace LabBridge.Core.Specimens;

public sealed record AuditReport(IReadOnlyList<AuditEntry> Entries, bool ChainIntact, int? FirstBrokenSeq);

public sealed class SpecimenService
{
    private readonly ISpecimenStore _store;
    private readonly Func<DateTime> _clock;

    public SpecimenService(ISpecimenStore store, Func<DateTime>? clock = null)
    {
        _store = store;
        _clock = clock ?? (() => DateTime.UtcNow);
    }

    /// <summary>Handles an HL7 v2 ORM^O01 or ORU^R01 message and returns the HL7 ACK text.</summary>
    public async Task<string> IngestHl7Async(string raw, string actor)
    {
        Hl7Message msg;
        try
        {
            msg = Hl7Parser.Parse(raw);
        }
        catch (Hl7Exception ex)
        {
            return Hl7Ack.Build("UNKNOWN", "AR", ex.Message, _clock());
        }

        try
        {
            switch (msg.MessageType)
            {
                case "ORM":
                    await HandleOrderAsync(Hl7Mapper.ToOrder(msg), actor);
                    break;
                case "ORU":
                    await HandleResultAsync(Hl7Mapper.ToResult(msg), actor);
                    break;
                default:
                    return Hl7Ack.Build(msg.ControlId, "AR", $"Unsupported message type {msg.MessageType}", _clock());
            }
            return Hl7Ack.Build(msg.ControlId, "AA", "Accepted", _clock());
        }
        catch (Hl7Exception ex)
        {
            return Hl7Ack.Build(msg.ControlId, "AE", ex.Message, _clock());
        }
    }

    /// <summary>Handles an analyzer CSV batch. Returns the number of specimens whose results were posted.</summary>
    public async Task<int> IngestInstrumentCsvAsync(string csv, string batchId, string actor)
    {
        var results = InstrumentCsvParser.Parse(csv, batchId);
        foreach (var r in results)
            await HandleResultAsync(r, actor);
        return results.Count;
    }

    public Task<Specimen?> GetAsync(string barcode) => _store.GetAsync(barcode);

    public Task<IReadOnlyList<Specimen>> ListAsync() => _store.ListAsync();

    public async Task<AuditReport> GetAuditAsync(string barcode)
    {
        var entries = await _store.GetAuditAsync(barcode);
        var broken = AuditChain.Verify(entries);
        return new AuditReport(entries, broken is null, broken);
    }

    private async Task HandleOrderAsync(OrderInfo order, string actor)
    {
        RequireValidBarcode(order.SpecimenBarcode);
        if (string.IsNullOrWhiteSpace(order.PatientId))
            throw new Hl7Exception("PID-3 patient id is required");
        if (await _store.GetAsync(order.SpecimenBarcode) is not null)
            throw new Hl7Exception($"Specimen {order.SpecimenBarcode} already has an order");

        await _store.SaveOrderAsync(order);
        await AppendAuditAsync(order.SpecimenBarcode, "ORDER_RECEIVED", actor, $"msg={order.ControlId} test={order.TestCode}");
    }

    private async Task HandleResultAsync(ResultInfo result, string actor)
    {
        RequireValidBarcode(result.SpecimenBarcode);
        var specimen = await _store.GetAsync(result.SpecimenBarcode)
            ?? throw new Hl7Exception($"Unknown specimen {result.SpecimenBarcode}: no order on file");
        if (!string.IsNullOrEmpty(result.PatientId) && result.PatientId != specimen.PatientId)
            throw new Hl7Exception($"Patient id mismatch for specimen {result.SpecimenBarcode}");

        await _store.SaveObservationsAsync(result.SpecimenBarcode, result.Observations);
        await AppendAuditAsync(result.SpecimenBarcode, "RESULT_POSTED", actor,
            $"msg={result.ControlId} observations={result.Observations.Count}");
    }

    private async Task AppendAuditAsync(string barcode, string action, string actor, string detail)
    {
        var existing = await _store.GetAuditAsync(barcode);
        var previous = existing.OrderBy(e => e.Seq).LastOrDefault();
        var entry = AuditChain.Next(previous, barcode, action, actor, detail, _clock());
        await _store.AppendAuditAsync(entry);
    }

    private static void RequireValidBarcode(string barcode)
    {
        if (!BarcodeValidator.IsValid(barcode))
            throw new Hl7Exception($"Invalid specimen barcode '{barcode}' (expected LB + 8 digits + Luhn check digit)");
    }
}
