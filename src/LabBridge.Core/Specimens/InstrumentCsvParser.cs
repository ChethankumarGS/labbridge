using LabBridge.Core.Hl7;

namespace LabBridge.Core.Specimens;

/// <summary>
/// Parses analyzer CSV output with the header: barcode,test_code,test_name,value,units,flag
/// Rows are grouped by barcode into one ResultInfo per specimen. Quoted fields with commas are not supported.
/// </summary>
public static class InstrumentCsvParser
{
    public static IReadOnlyList<ResultInfo> Parse(string csv, string batchId)
    {
        var lines = csv.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 2)
            throw new Hl7Exception("CSV needs a header row and at least one data row");

        var header = lines[0].Split(',').Select(h => h.Trim().ToLowerInvariant()).ToArray();
        var expected = new[] { "barcode", "test_code", "test_name", "value", "units", "flag" };
        if (!header.SequenceEqual(expected))
            throw new Hl7Exception("CSV header must be: " + string.Join(",", expected));

        var byBarcode = new Dictionary<string, List<ObservationInfo>>();
        for (var i = 1; i < lines.Length; i++)
        {
            var cols = lines[i].Split(',').Select(c => c.Trim()).ToArray();
            if (cols.Length != expected.Length)
                throw new Hl7Exception($"Line {i + 1}: expected {expected.Length} columns, found {cols.Length}");
            if (!byBarcode.TryGetValue(cols[0], out var list))
            {
                list = new List<ObservationInfo>();
                byBarcode[cols[0]] = list;
            }
            list.Add(new ObservationInfo(cols[1], cols[2], cols[3], cols[4], string.Empty, cols[5], "F"));
        }

        return byBarcode
            .Select(kv => new ResultInfo(batchId, string.Empty, kv.Key, kv.Value))
            .ToList();
    }
}
