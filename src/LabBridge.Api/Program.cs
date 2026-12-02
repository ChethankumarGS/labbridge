using LabBridge.Api;
using LabBridge.Core.Hl7;
using LabBridge.Core.Specimens;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("LabBridge");
if (string.IsNullOrWhiteSpace(connectionString))
    builder.Services.AddSingleton<ISpecimenStore, InMemorySpecimenStore>();
else
    builder.Services.AddSingleton<ISpecimenStore>(_ => new SqlServerSpecimenStore(connectionString));

builder.Services.AddSingleton<SpecimenService>(sp => new SpecimenService(sp.GetRequiredService<ISpecimenStore>()));
builder.Services.AddHostedService<MllpListener>();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins("http://localhost:5173")
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();
app.UseCors();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));

// Body: raw HL7 v2 text (ORM^O01 order or ORU^R01 result). Response: HL7 ACK.
app.MapPost("/api/hl7", async (HttpRequest req, SpecimenService svc) =>
{
    using var reader = new StreamReader(req.Body);
    var body = await reader.ReadToEndAsync();
    var ack = await svc.IngestHl7Async(body, "http");
    return Results.Text(ack, "text/plain");
});

// Body: analyzer CSV (barcode,test_code,test_name,value,units,flag).
app.MapPost("/api/instrument/csv", async (HttpRequest req, SpecimenService svc) =>
{
    using var reader = new StreamReader(req.Body);
    var body = await reader.ReadToEndAsync();
    try
    {
        var batch = "CSV" + DateTime.UtcNow.ToString("yyyyMMddHHmmss");
        var count = await svc.IngestInstrumentCsvAsync(body, batch, "csv");
        return Results.Ok(new { batch, specimensUpdated = count });
    }
    catch (Hl7Exception ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapGet("/api/specimens", async (SpecimenService svc) => Results.Ok(await svc.ListAsync()));

app.MapGet("/api/specimens/{barcode}", async (string barcode, SpecimenService svc) =>
{
    var s = await svc.GetAsync(barcode);
    return s is null ? Results.NotFound() : Results.Ok(s);
});

app.MapGet("/api/specimens/{barcode}/audit", async (string barcode, SpecimenService svc) =>
    Results.Ok(await svc.GetAuditAsync(barcode)));

app.Run();
