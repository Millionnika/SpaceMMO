using Microsoft.AspNetCore.Identity;
using Npgsql;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.RateLimiting;

if (OperatingSystem.IsWindows() && args is ["--create-session"] && Console.IsOutputRedirected)
{
    InternetEndpoint.CreateSession();
    return;
}
bool import = args is ["--import-pilot", _, _];
var builder = WebApplication.CreateBuilder(import ? Array.Empty<string>() : args);
var key = Environment.GetEnvironmentVariable("SPACE_SERVER_KEY");
if (string.IsNullOrEmpty(key) || key.Length < 32) throw new InvalidOperationException("Set SPACE_SERVER_KEY");
await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("SPACE_DB")
    ?? throw new InvalidOperationException("Set SPACE_DB"));
await using (var schema = db.CreateCommand("""
    CREATE TABLE IF NOT EXISTS pilots(
      id uuid PRIMARY KEY, login text UNIQUE NOT NULL, password_hash text NOT NULL,
      profile jsonb, revision bigint NOT NULL DEFAULT 0, last_write uuid);
    ALTER TABLE pilots ADD COLUMN IF NOT EXISTS nickname text;
    CREATE TABLE IF NOT EXISTS tickets(
      id uuid PRIMARY KEY, pilot uuid NOT NULL REFERENCES pilots(id), expires timestamptz NOT NULL);
    CREATE INDEX IF NOT EXISTS tickets_expiry ON tickets(expires);
    """)) await schema.ExecuteNonQueryAsync();

// Offline operator action. Never accept profile JSON from a game client.
if (import)
{
    var file = new FileInfo(args[2]);
    if (file.Length > 512 * 1024) throw new InvalidDataException("Profile too large");
    var json = await File.ReadAllTextAsync(file.FullName);
    using var doc = JsonDocument.Parse(json);
    var root = doc.RootElement;
    var hulls = new HashSet<string>();
    if (root.GetProperty("version").GetInt32() != 1 ||
        new[]{"credits","gold","experience"}.Any(k => root.GetProperty(k).GetInt32() < 0))
        throw new InvalidDataException("Invalid wallet or version");
    foreach (var hold in root.GetProperty("ships").EnumerateArray())
    {
        string? hull = hold.GetProperty("hull").GetString();
        var counts = hold.GetProperty("counts");
        if (string.IsNullOrWhiteSpace(hull) || !hulls.Add(hull) ||
            hold.GetProperty("items").GetArrayLength() != 24 || counts.GetArrayLength() != 24 ||
            counts.EnumerateArray().Any(n => !n.TryGetByte(out _)))
            throw new InvalidDataException("Invalid inventory");
    }
    if (!hulls.Contains(root.GetProperty("lastHull").GetString() ?? ""))
        throw new InvalidDataException("Missing active ship");
    await using var transfer = db.CreateCommand("""
        UPDATE pilots SET profile=$1::jsonb, revision=1
        WHERE login=$2 AND profile IS NULL AND revision=0
        """);
    transfer.Parameters.AddWithValue(json);
    transfer.Parameters.AddWithValue(args[1].ToLowerInvariant());
    if (await transfer.ExecuteNonQueryAsync()!=1)
        throw new InvalidOperationException("Requires a registered account without a profile");
    Console.WriteLine("Pilot imported");
    return;
}

builder.Logging.ClearProviders().AddConsole();
if (OperatingSystem.IsWindows()) InternetEndpoint.Configure(builder);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 1024 * 1024);
builder.Services.AddRateLimiter(o => {
    o.RejectionStatusCode = 429;
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 24, Window = TimeSpan.FromMinutes(1) }));
});
var app = builder.Build();
app.UseRateLimiter();
var hasher = new PasswordHasher<string>();
app.MapGet("/health", () => Results.Ok());
var heartbeats = new System.Collections.Concurrent.ConcurrentDictionary<ushort, long>();
app.MapGet("/status/{port:int}", (int port, HttpResponse response) => {
    response.Headers.CacheControl = "no-store";
    return port is > 0 and <= ushort.MaxValue && heartbeats.TryGetValue((ushort)port, out var seen)
        && Environment.TickCount64 - seen < 8000 ? Results.NoContent() : Results.StatusCode(503);
});
app.MapPost("/account/{action}", async Task<IResult> (string action, Credentials input) => {
    if (action is not ("register" or "login") || input.Login is null ||
        !Regex.IsMatch(input.Login, @"\A[a-zA-Z0-9_]{3,32}\z") || input.Password?.Length is not (>= 5 and <= 128))
        return Results.BadRequest();
    string name = input.Login.ToLowerInvariant();
    if (action == "register")
    {
        await using var create = db.CreateCommand("INSERT INTO pilots(id,login,password_hash,nickname) VALUES ($1,$2,$3,$4) ON CONFLICT DO NOTHING");
        create.Parameters.AddWithValue(Guid.NewGuid());
        create.Parameters.AddWithValue(name);
        create.Parameters.AddWithValue(hasher.HashPassword(name,input.Password));
        create.Parameters.AddWithValue(input.Login);
        if (await create.ExecuteNonQueryAsync() == 0) return Results.Conflict();
    }
    await using var cmd = db.CreateCommand("SELECT id,password_hash,profile::text FROM pilots WHERE login=$1");
    cmd.Parameters.AddWithValue(name);
    Guid id;
    string[] hulls = [];
    await using (var reader = await cmd.ExecuteReaderAsync())
    {
        if (!await reader.ReadAsync() || hasher.VerifyHashedPassword(name,reader.GetString(1),input.Password)
            == PasswordVerificationResult.Failed) return Results.Unauthorized();
        id = reader.GetGuid(0);
        if (!reader.IsDBNull(2))
        {
            using var doc = JsonDocument.Parse(reader.GetString(2));
            hulls = doc.RootElement.GetProperty("ships").EnumerateArray().Select(x=>x.GetProperty("hull").GetString()!).ToArray();
        }
    }
    if (action == "login")
    {
        await using var adopt = db.CreateCommand("UPDATE pilots SET nickname=$1 WHERE id=$2 AND nickname IS NULL");
        adopt.Parameters.AddWithValue(input.Login);
        adopt.Parameters.AddWithValue(id);
        await adopt.ExecuteNonQueryAsync();
    }
    var ticket = Guid.NewGuid();
    await using var issue = db.CreateCommand("""
        WITH expired AS (DELETE FROM tickets WHERE expires <= now())
        INSERT INTO tickets(id,pilot,expires) VALUES($1,$2,now()+interval '2 minutes')
        """);
    issue.Parameters.AddWithValue(ticket);
    issue.Parameters.AddWithValue(id);
    await issue.ExecuteNonQueryAsync();
    return Results.Ok(new {ticket,hulls,certificate=Environment.GetEnvironmentVariable("SPACE_CA_PEM")});
}).RequireRateLimiting("login");

app.MapPost("/account/logout", async (Ticket t) => {
    await using var cmd = db.CreateCommand("DELETE FROM tickets WHERE id=$1");
    cmd.Parameters.AddWithValue(t.TicketId);
    await cmd.ExecuteNonQueryAsync();
    return Results.NoContent();
});

var server = app.MapGroup("/internal").AddEndpointFilter(async (ctx,next) => {
    var http = ctx.HttpContext;
    if (http.Connection.LocalPort != 5087 || http.Connection.RemoteIpAddress is not {} ip || !System.Net.IPAddress.IsLoopback(ip)
        || http.Request.Headers["X-Space-Server"] != key) return Results.Unauthorized();
    return await next(ctx);
});
server.MapPost("/heartbeat/{port:int}", (int port) => {
    if (port is < 1 or > ushort.MaxValue) return Results.BadRequest();
    heartbeats[(ushort)port] = Environment.TickCount64;
    return Results.NoContent();
});
server.MapPost("/redeem", async Task<IResult> (Ticket t) => {
    await using var cmd = db.CreateCommand("""
        DELETE FROM tickets t USING pilots p WHERE t.id=$1 AND t.pilot=p.id AND t.expires>now()
        RETURNING p.id,p.profile::text,p.revision,COALESCE(p.nickname,p.login)
        """);
    cmd.Parameters.AddWithValue(t.TicketId);
    await using var r = await cmd.ExecuteReaderAsync();
    if (!await r.ReadAsync()) return Results.Unauthorized();
    return Results.Ok(new { id=r.GetGuid(0), profile=r.IsDBNull(1)?"":r.GetString(1), revision=r.GetInt64(2), nickname=r.GetString(3) });
});
server.MapPost("/save", async Task<IResult> (Save save) => {
    await using var cmd=db.CreateCommand("""
        UPDATE pilots SET profile=$1::jsonb, revision=$2+1, last_write=$3
        WHERE id=$4 AND (revision=$2 OR (revision=$2+1 AND last_write=$3))
        """);
    cmd.Parameters.AddWithValue(save.Profile);
    cmd.Parameters.AddWithValue(save.Revision);
    cmd.Parameters.AddWithValue(save.Operation);
    cmd.Parameters.AddWithValue(save.Id);
    return await cmd.ExecuteNonQueryAsync()==1 ? Results.NoContent() : Results.Conflict();
});
await app.RunAsync();
record Credentials(string Login,string Password);
record Ticket(Guid TicketId);
record Save(Guid Id,long Revision,Guid Operation,string Profile);
