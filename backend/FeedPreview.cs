using System.Net;
using System.Net.Sockets;
using System.Xml;

public static class FeedPreview
{
    private static readonly IPNetwork[] Restricted = new[]
    {
        "0.0.0.0/8", "10.0.0.0/8", "100.64.0.0/10", "127.0.0.0/8",
        "169.254.0.0/16", "172.16.0.0/12", "192.0.0.0/24", "192.0.2.0/24",
        "192.31.196.0/24", "192.52.193.0/24", "192.88.99.0/24", "192.168.0.0/16",
        "192.175.48.0/24", "198.18.0.0/15", "198.51.100.0/24", "203.0.113.0/24",
        "224.0.0.0/4", "240.0.0.0/4", "168.63.129.16/32"
    }.Select(IPNetwork.Parse).ToArray();

    public static bool Accepts(IPAddress ip) => ip.AddressFamily == AddressFamily.InterNetwork
        && !Restricted.Any(range => range.Contains(ip));

    public static SocketsHttpHandler Handler() => new()
    {
        AllowAutoRedirect = false, UseCookies = false, UseProxy = false,
        MaxConnectionsPerServer = 2, PooledConnectionLifetime = TimeSpan.FromMinutes(1),
        ConnectCallback = async (ctx, ct) =>
        {
            var endpoint = ctx.DnsEndPoint;
            var ips = await Dns.GetHostAddressesAsync(endpoint.Host, AddressFamily.InterNetwork, ct);
            if (endpoint.Port != 443 || ips.Length == 0 || !ips.All(Accepts))
                throw new HttpRequestException("Destino bloqueado");
            // Connect to the checked IP while retaining the hostname for TLS.
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                await socket.ConnectAsync(new IPEndPoint(ips[0], 443), ct);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch { socket.Dispose(); throw; }
        }
    };

    public static async Task<IResult> Preview(int id, RadarDb db, IHttpClientFactory clients, CancellationToken ct)
    {
        var source = await db.Sources.FindAsync([id], ct);
        if (source is null) return Results.NotFound();
        if (!source.Enabled || new SourceInput(source.Name, source.Url, true).Normalize() is null)
            return Results.BadRequest();
        try
        {
            var client = clients.CreateClient("feeds");
            using var result = await client.GetAsync(source.Url, ct);
            if (result.StatusCode != HttpStatusCode.OK) return Results.StatusCode(502);
            await using var stream = await result.Content.ReadAsStreamAsync(ct);
            return Results.Ok(FeedReader.Read(stream, new Uri(source.Url)));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return Results.StatusCode(504); }
        catch (HttpRequestException) { return Results.StatusCode(502); }
        catch (Exception ex) when (ex is XmlException or InvalidDataException) { return Results.UnprocessableEntity(); }
    }
}
