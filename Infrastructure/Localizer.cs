using System.Text;
using System.Text.RegularExpressions;

namespace RentalPortal.Api.Infrastructure;

public static class Localizer
{
    public static readonly string[] Supported = ["et", "ru", "en"];
    public const string Cookie = "lang";

    // one alternation, longest phrase first, never matching inside a longer word
    private static readonly Regex Pattern = new(
        @"(?<![\p{L}\p{N}])(" + string.Join("|", Translations.Phrases.Keys.OrderByDescending(k => k.Length).Select(Regex.Escape)) + @")(?![\p{L}\p{N}])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string Current(HttpContext ctx) =>
        ctx.Request.Cookies[Cookie] is { } c && Supported.Contains(c) ? c : "et";

    public static string Translate(string html, string lang)
    {
        if (lang == "et") return html;
        var t = Pattern.Replace(html, m =>
        {
            var p = Translations.Phrases[m.Value];
            return lang == "ru" ? p.Ru : p.En;
        });
        return t.Replace("<html lang=\"et\">", $"<html lang=\"{lang}\">");
    }
}

/// <summary>Translates rendered HTML pages for the selected language (cookie "lang"). Estonian = untouched.</summary>
public class TranslationMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext ctx)
    {
        var lang = Localizer.Current(ctx);
        var path = ctx.Request.Path;
        if (lang == "et" || ctx.WebSockets.IsWebSocketRequest || path.StartsWithSegments("/api")
            || path.StartsWithSegments("/ws") || path.StartsWithSegments("/swagger") || path.StartsWithSegments("/lang"))
        {
            await next(ctx);
            return;
        }

        var original = ctx.Response.Body;
        await using var buffer = new MemoryStream();
        ctx.Response.Body = buffer;
        try { await next(ctx); }
        finally { ctx.Response.Body = original; }

        buffer.Position = 0;
        if (ctx.Response.ContentType?.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) == true)
        {
            var html = Localizer.Translate(Encoding.UTF8.GetString(buffer.ToArray()), lang);
            var bytes = Encoding.UTF8.GetBytes(html);
            ctx.Response.ContentLength = bytes.Length;
            await original.WriteAsync(bytes);
        }
        else await buffer.CopyToAsync(original);
    }
}
