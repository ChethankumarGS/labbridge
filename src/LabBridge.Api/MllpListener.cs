using System.Net;
using System.Net.Sockets;
using LabBridge.Core.Hl7;
using LabBridge.Core.Specimens;

namespace LabBridge.Api;

/// <summary>
/// Minimal MLLP server so an instrument or interface engine can push HL7 over TCP.
/// One message per frame; each frame gets an ACK frame back. Set Mllp:Port to 0 to disable.
/// </summary>
public sealed class MllpListener : BackgroundService
{
    private readonly SpecimenService _service;
    private readonly int _port;
    private readonly ILogger<MllpListener> _log;

    public MllpListener(SpecimenService service, IConfiguration config, ILogger<MllpListener> log)
    {
        _service = service;
        _port = config.GetValue<int>("Mllp:Port");
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_port <= 0)
        {
            _log.LogInformation("MLLP listener disabled (Mllp:Port not set)");
            return;
        }

        var listener = new TcpListener(IPAddress.Any, _port);
        listener.Start();
        _log.LogInformation("MLLP listener on port {Port}", _port);
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(stoppingToken);
                _ = Task.Run(() => HandleClientAsync(client, stoppingToken), stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // shutting down
        }
        finally
        {
            listener.Stop();
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        {
            var stream = client.GetStream();
            var buffer = new List<byte>();
            var chunk = new byte[4096];
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    var read = await stream.ReadAsync(chunk, 0, chunk.Length, ct);
                    if (read == 0) break;
                    for (var i = 0; i < read; i++) buffer.Add(chunk[i]);

                    string? message;
                    while ((message = Mllp.TryUnframe(buffer)) is not null)
                    {
                        var ack = await _service.IngestHl7Async(message, "mllp");
                        var framed = Mllp.Frame(ack);
                        await stream.WriteAsync(framed, 0, framed.Length, ct);

                        var end = buffer.IndexOf(Mllp.EndBlock);
                        buffer.RemoveRange(0, Math.Min(buffer.Count, end + 2));
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException)
            {
                _log.LogDebug(ex, "MLLP client disconnected");
            }
        }
    }
}
