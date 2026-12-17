using Microsoft.EntityFrameworkCore;
using Npgsql;

public sealed class NewsSource
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Url { get; set; }
    public bool Enabled { get; set; }
}

public sealed record SourceInput(string? Name, string? Url, bool Enabled)
{
    public NewsSource? Normalize()
    {
        var name = Name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 100 ||
            string.IsNullOrWhiteSpace(Url) || Url.Length > 1024 ||
            Url.Any(char.IsWhiteSpace) || Url.Contains('\\') ||
            !Uri.TryCreate(Url, UriKind.Absolute, out var uri) ||
            !uri.IsWellFormedOriginalString() || uri.Scheme != "https" ||
            !uri.IsDefaultPort || uri.UserInfo != "" || uri.Fragment != "" ||
            uri.HostNameType != UriHostNameType.Dns || !uri.Host.Contains('.') ||
            uri.Host.EndsWith('.') || uri.Host.EndsWith(".local") ||
            uri.Host.EndsWith(".localhost") || uri.IsLoopback)
            return null;
        var url = new UriBuilder(uri) { Host = uri.IdnHost }.Uri.AbsoluteUri;
        return url.Length <= 1024 ? new NewsSource { Name = name, Url = url, Enabled = Enabled } : null;
    }
}

public static class Sources
{
    public static void MapSources(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/sources");
        group.MapGet("/", (RadarDb db, CancellationToken ct) =>
            db.Sources.AsNoTracking().OrderBy(s => s.Name).ToListAsync(ct));
        group.MapPost("/", (SourceInput input, RadarDb db, CancellationToken ct) =>
            Save(null, input, db, ct));
        group.MapPut("/{id:int}", (int id, SourceInput input, RadarDb db, CancellationToken ct) =>
            Save(id, input, db, ct));
    }

    private static async Task<IResult> Save(int? id, SourceInput input, RadarDb db, CancellationToken ct)
    {
        var value = input.Normalize();
        if (value is null) return Results.BadRequest();
        if (id is null) db.Sources.Add(value);
        else
        {
            var existing = await db.Sources.FindAsync([id.Value], ct);
            if (existing is null) return Results.NotFound();
            existing.Name = value.Name;
            existing.Url = value.Url;
            existing.Enabled = value.Enabled;
            value = existing;
        }
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Results.Conflict();
        }
        return id is null ? Results.Created($"/api/v1/sources/{value.Id}", value) : Results.Ok(value);
    }
}
