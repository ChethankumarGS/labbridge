using LabBridge.Core.Hl7;
using Xunit;

namespace LabBridge.Tests;

public class Hl7Tests
{
    [Fact]
    public void Parse_reads_msh_fields_with_hl7_numbering()
    {
        var msg = Hl7Parser.Parse(Samples.Order());
        Assert.Equal("ORM", msg.MessageType);
        Assert.Equal("O01", msg.TriggerEvent);
        Assert.Equal("MSG0001", msg.ControlId);
        Assert.Equal("LIS", msg.SendingApplication);
        Assert.Equal("^~\\&", msg.Msh.Get(2));
    }

    [Fact]
    public void Parse_accepts_newline_separators_and_mllp_bytes()
    {
        var text = "\u000B" + Samples.Order().Replace("\r", "\n") + "\u001C\r";
        var msg = Hl7Parser.Parse(text);
        Assert.Equal("MSG0001", msg.ControlId);
        Assert.Equal(4, msg.Segments.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("PID|1||P1")]
    [InlineData("MSH|^~\\&|A|B|C|D|2026||ORM^O01||P|2.5")]
    public void Parse_rejects_bad_input(string text)
    {
        Assert.Throws<Hl7Exception>(() => Hl7Parser.Parse(text));
    }

    [Fact]
    public void ToOrder_maps_patient_and_test()
    {
        var order = Hl7Mapper.ToOrder(Hl7Parser.Parse(Samples.Order()));
        Assert.Equal("P1001", order.PatientId);
        Assert.Equal("Asha Kumar", order.PatientName);
        Assert.Equal(Samples.Barcode, order.SpecimenBarcode);
        Assert.Equal("GLU", order.TestCode);
        Assert.Equal("Glucose Fasting", order.TestName);
    }

    [Fact]
    public void ToResult_maps_every_obx()
    {
        var result = Hl7Mapper.ToResult(Hl7Parser.Parse(Samples.Result()));
        Assert.Equal(2, result.Observations.Count);
        Assert.Equal("GLU", result.Observations[0].Code);
        Assert.Equal("92", result.Observations[0].Value);
        Assert.Equal("mg/dL", result.Observations[0].Units);
        Assert.Equal("4.0-5.6", result.Observations[1].ReferenceRange);
    }

    [Fact]
    public void ToResult_prefers_spm_barcode_when_present()
    {
        var text = Samples.Result() + "SPM|1|LB202600011^LAB\r";
        var result = Hl7Mapper.ToResult(Hl7Parser.Parse(text));
        Assert.Equal("LB202600011", result.SpecimenBarcode);
    }

    [Fact]
    public void ToResult_requires_observations()
    {
        var text = "MSH|^~\\&|A|B|C|D|2026||ORU^R01|M1|P|2.5\rPID|1||P1\rOBR|1||LB123456782|X^Y\r";
        Assert.Throws<Hl7Exception>(() => Hl7Mapper.ToResult(Hl7Parser.Parse(text)));
    }

    [Fact]
    public void Mllp_round_trips_and_waits_for_complete_frame()
    {
        var framed = Mllp.Frame(Samples.Order());
        var partial = framed.Take(framed.Length - 2).ToList();
        Assert.Null(Mllp.TryUnframe(partial));
        Assert.Equal(Samples.Order(), Mllp.TryUnframe(framed));
    }

    [Fact]
    public void Ack_carries_original_control_id()
    {
        var ack = Hl7Ack.Build("MSG0001", "AA", "Accepted", new DateTime(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc));
        var parsed = Hl7Parser.Parse(ack);
        Assert.Equal("ACK", parsed.MessageType);
        var msa = parsed.First("MSA")!;
        Assert.Equal("AA", msa.Get(1));
        Assert.Equal("MSG0001", msa.Get(2));
    }
}
