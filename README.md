# LabBridge

A small laboratory specimen tracker with an HL7 v2 instrument interface. Orders and results come in as HL7 v2 messages or analyzer CSV, specimens are checked by barcode, results are stored, and every step is written to a hash-chained chain-of-custody log.

Stack: C# / ASP.NET Core (.NET 8), SQL Server, React (Vite).

## What it does

- **HL7 v2 parsing.** Reads `ORM^O01` (order) and `ORU^R01` (result) messages: MSH, PID, ORC, OBR, OBX and optional SPM segments. Accepts `\r`, `\n` or MLLP-framed input.
- **ACKs.** Every message gets an HL7 `ACK`: `AA` accepted, `AE` rejected for a business reason (unknown specimen, bad barcode, patient mismatch, duplicate order), `AR` unparseable or unsupported.
- **Transports.** `POST /api/hl7` (raw HL7 body), an MLLP TCP listener (`Mllp:Port` setting, off by default), and `POST /api/instrument/csv` for analyzer CSV (`barcode,test_code,test_name,value,units,flag`).
- **Barcode validation.** Barcodes are `LB` + 8 digits + a Luhn check digit, for example `LB123456782`. Anything else is rejected.
- **Chain of custody.** Each specimen has an append-only audit log. Every entry stores the SHA-256 of the previous one, so editing or deleting an earlier entry is detected by `GET /api/specimens/{barcode}/audit` (`chainIntact`, `firstBrokenSeq`).
- **Storage.** `ISpecimenStore` has an in-memory implementation (default) and a SQL Server implementation (`db/schema.sql`, enabled by setting `ConnectionStrings:LabBridge`).
- **Web portal.** A small React page to send HL7 text, list specimens, and view results and the audit chain.

## Run it

```bash
dotnet test tests/LabBridge.Tests
dotnet run --project src/LabBridge.Api --urls http://localhost:5000

# in another terminal
curl -X POST --data-binary @samples/order.hl7  http://localhost:5000/api/hl7
curl -X POST --data-binary @samples/result.hl7 http://localhost:5000/api/hl7
curl http://localhost:5000/api/specimens/LB123456782/audit

cd web && npm install && npm run dev
```

To use SQL Server, run `db/schema.sql` on an empty database and set `ConnectionStrings__LabBridge`.

## Tests and CI

`tests/LabBridge.Tests` covers the parser, the HL7 mapper, MLLP framing, ACKs, barcode check digits, the order and result flow, rejection cases, CSV import and tamper detection on the audit chain. GitHub Actions runs those tests, builds the API and builds the web app on every push.

## Limits

- The SQL Server store is compiled in CI but is not covered by automated tests; the tests use the in-memory store.
- No authentication, no TLS on the MLLP listener, no FHIR, and only the segments listed above are read. It is a working reference build, not a certified lab system.
- Audit entries for one specimen are assumed to have one writer at a time. In SQL Server the `(Barcode, Seq)` primary key rejects a second writer that tries to reuse a sequence number.
- CSV parsing is plain comma splitting (no quoted commas).
- No performance measurements are included.
