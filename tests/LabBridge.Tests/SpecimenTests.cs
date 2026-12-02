using LabBridge.Core.Hl7;
using LabBridge.Core.Specimens;
using Xunit;

namespace LabBridge.Tests;

public class SpecimenTests
{
    private static SpecimenService NewService(out InMemorySpecimenStore store)
    {
        store = new InMemorySpecimenStore();
        var tick = 0;
        return new SpecimenService(store, () => new DateTime(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc).AddMinutes(tick++));
    }

    [Fact]
    public void Barcode_check_digit_is_validated()
    {
        Assert.True(BarcodeValidator.IsValid("LB123456782"));
        Assert.False(BarcodeValidator.IsValid("LB123456783"));
        Assert.False(BarcodeValidator.IsValid("XX123456782"));
        Assert.False(BarcodeValidator.IsValid("LB12345"));
        Assert.False(BarcodeValidator.IsValid(null));
        Assert.Equal("LB202600011", BarcodeValidator.Create("20260001"));
    }

    [Fact]
    public async Task Order_then_result_updates_specimen_and_audit_trail()
    {
        var svc = NewService(out _);

        var ack1 = await svc.IngestHl7Async(Samples.Order(), "test");
        Assert.Equal("AA", Hl7Parser.Parse(ack1).First("MSA")!.Get(1));

        var ack2 = await svc.IngestHl7Async(Samples.Result(), "test");
        Assert.Equal("AA", Hl7Parser.Parse(ack2).First("MSA")!.Get(1));

        var specimen = await svc.GetAsync(Samples.Barcode);
        Assert.NotNull(specimen);
        Assert.Equal("ResultsPosted", specimen!.Status);
        Assert.Equal(2, specimen.Observations.Count);

        var audit = await svc.GetAuditAsync(Samples.Barcode);
        Assert.True(audit.ChainIntact);
        Assert.Equal(new[] { "ORDER_RECEIVED", "RESULT_POSTED" }, audit.Entries.Select(e => e.Action).ToArray());
    }

    [Fact]
    public async Task Result_for_unknown_specimen_is_rejected_with_AE()
    {
        var svc = NewService(out _);
        var ack = await svc.IngestHl7Async(Samples.Result(), "test");
        Assert.Equal("AE", Hl7Parser.Parse(ack).First("MSA")!.Get(1));
    }

    [Fact]
    public async Task Result_with_wrong_patient_is_rejected()
    {
        var svc = NewService(out _);
        await svc.IngestHl7Async(Samples.Order(), "test");
        var ack = await svc.IngestHl7Async(Samples.Result(patient: "P9999"), "test");
        Assert.Equal("AE", Hl7Parser.Parse(ack).First("MSA")!.Get(1));
    }

    [Fact]
    public async Task Bad_barcode_and_duplicate_order_are_rejected()
    {
        var svc = NewService(out _);
        var bad = await svc.IngestHl7Async(Samples.Order(barcode: "LB123456789"), "test");
        Assert.Equal("AE", Hl7Parser.Parse(bad).First("MSA")!.Get(1));

        await svc.IngestHl7Async(Samples.Order(), "test");
        var dup = await svc.IngestHl7Async(Samples.Order(control: "MSG0003"), "test");
        Assert.Equal("AE", Hl7Parser.Parse(dup).First("MSA")!.Get(1));
    }

    [Fact]
    public async Task Garbage_input_gets_AR()
    {
        var svc = NewService(out _);
        var ack = await svc.IngestHl7Async("not hl7", "test");
        Assert.Equal("AR", Hl7Parser.Parse(ack).First("MSA")!.Get(1));
    }

    [Fact]
    public async Task Instrument_csv_posts_results_per_specimen()
    {
        var svc = NewService(out _);
        await svc.IngestHl7Async(Samples.Order(), "test");
        var csv = "barcode,test_code,test_name,value,units,flag\n" +
                  Samples.Barcode + ",GLU,Glucose,92,mg/dL,N\n" +
                  Samples.Barcode + ",CHOL,Cholesterol,180,mg/dL,N\n";
        var count = await svc.IngestInstrumentCsvAsync(csv, "BATCH1", "csv");
        Assert.Equal(1, count);
        var specimen = await svc.GetAsync(Samples.Barcode);
        Assert.Equal(2, specimen!.Observations.Count);
    }

    [Fact]
    public void Instrument_csv_rejects_wrong_header()
    {
        Assert.Throws<Hl7Exception>(() => InstrumentCsvParser.Parse("a,b\n1,2\n", "B"));
    }

    [Fact]
    public async Task Tampering_with_an_audit_entry_is_detected()
    {
        var svc = NewService(out var store);
        await svc.IngestHl7Async(Samples.Order(), "test");
        await svc.IngestHl7Async(Samples.Result(), "test");

        var entries = (await store.GetAuditAsync(Samples.Barcode)).ToList();
        Assert.Null(AuditChain.Verify(entries));

        var tampered = entries.ToList();
        tampered[0] = tampered[0] with { Actor = "someone-else" };
        Assert.Equal(1, AuditChain.Verify(tampered));

        var deleted = entries.Skip(1).ToList();
        Assert.Equal(2, AuditChain.Verify(deleted));
    }
}
