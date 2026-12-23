namespace LoveChronicle.Api;

internal static class GameUpdateEndpoints
{
    public static void MapGameUpdates(this WebApplication app)
    {
        var root = Path.GetFullPath(Environment.GetEnvironmentVariable("LOVECHRONICLE_UPDATES_DIR") ??
            Path.Combine(app.Environment.ContentRootPath, "..", "Updates"));

        app.MapGet("/api/v1/updates/Android/{baseId}/manifest", (string baseId, HttpContext context) =>
        {
            if (!ValidBaseId(baseId)) return Results.NotFound();
            var path = Path.Combine(root, "Android", baseId, "manifest.json");
            context.Response.Headers.CacheControl = "no-store";
            return File.Exists(path) ? Results.File(path, "application/json") : Results.NotFound();
        });

        app.MapGet("/api/v1/updates/Android/{baseId}/files/{hash}", (string baseId, string hash, HttpContext context) =>
        {
            if (!ValidBaseId(baseId) || hash.Length != 64 || !hash.All(Uri.IsHexDigit)) return Results.NotFound();
            var path = Path.Combine(root, "Android", baseId, "files", hash.ToLowerInvariant());
            context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            return File.Exists(path) ? Results.File(path, "application/octet-stream", enableRangeProcessing: true) : Results.NotFound();
        });
    }

    private static bool ValidBaseId(string id) => Guid.TryParseExact(id, "N", out _);
}
