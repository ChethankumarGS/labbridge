namespace LabBridge.Tests;

internal static class Samples
{
    public const string Barcode = "LB123456782";

    public static string Order(string barcode = Barcode, string control = "MSG0001") =>
        "MSH|^~\\&|LIS|HOSP|LABBRIDGE|LAB|20261202101500||ORM^O01|" + control + "|P|2.5\r" +
        "PID|1||P1001^^^HOSP||Kumar^Asha||19900101|F\r" +
        "ORC|NW|ORD77\r" +
        "OBR|1|ORD77|" + barcode + "|GLU^Glucose Fasting\r";

    public static string Result(string barcode = Barcode, string control = "MSG0002", string patient = "P1001") =>
        "MSH|^~\\&|ANALYZER|LAB|LABBRIDGE|LAB|20261202111500||ORU^R01|" + control + "|P|2.5\r" +
        "PID|1||" + patient + "^^^HOSP||Kumar^Asha\r" +
        "OBR|1|ORD77|" + barcode + "|GLU^Glucose Fasting\r" +
        "OBX|1|NM|GLU^Glucose||92|mg/dL|70-99|N|||F\r" +
        "OBX|2|NM|HBA1C^HbA1c||5.4|%|4.0-5.6|N|||F\r";
}
