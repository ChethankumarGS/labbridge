namespace LabBridge.Core.Specimens;

public interface ISpecimenStore
{
    Task<Specimen?> GetAsync(string barcode);
    Task<IReadOnlyList<Specimen>> ListAsync();
    Task SaveOrderAsync(OrderInfo order);
    Task SaveObservationsAsync(string barcode, IReadOnlyList<ObservationInfo> observations);
    Task<IReadOnlyList<AuditEntry>> GetAuditAsync(string barcode);
    Task AppendAuditAsync(AuditEntry entry);
}
