namespace LabBridge.Core.Specimens;

public sealed record OrderInfo(
    string ControlId,
    string PatientId,
    string PatientName,
    string SpecimenBarcode,
    string TestCode,
    string TestName);

public sealed record ObservationInfo(
    string Code,
    string Name,
    string Value,
    string Units,
    string ReferenceRange,
    string Flag,
    string Status);

public sealed record ResultInfo(
    string ControlId,
    string PatientId,
    string SpecimenBarcode,
    IReadOnlyList<ObservationInfo> Observations);

public sealed record Specimen(
    string Barcode,
    string PatientId,
    string PatientName,
    string TestCode,
    string TestName,
    string Status,
    IReadOnlyList<ObservationInfo> Observations);

public sealed record AuditEntry(
    int Seq,
    string Barcode,
    string Action,
    string Actor,
    string Detail,
    DateTime TimestampUtc,
    string PrevHash,
    string Hash);
