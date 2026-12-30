using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Outrider.Core;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Servers.Http;

namespace Outrider.Server;

/// <summary>
/// Shows config.json in the browser and changes it. Saving works only from the computer of the server and never from a page of
/// another site.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class SettingsPage(HttpConfig http, ISptLogger<SettingsPage> logger) : IHttpListener
{
    public const string Root = "/outrider";
    private const string Save = Root + "/save";

    /// <summary>Browsers let only pages of this server send this header.</summary>
    private const string OwnHeader = "X-Outrider";
    private const int MostBytes = 1 << 18;
    private readonly SemaphoreSlim _one = new(1, 1);

    private static string ConfigFile => Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!, "config.json");

    public void Announce() =>
        logger.Info($"[Outrider] Settings: https://{(http.Ip is "0.0.0.0" or "::" ? "127.0.0.1" : http.Ip)}:{http.Port}{Root}");

    public bool CanHandle(HttpContext context) => context.Request.Path.StartsWithSegments(Root, StringComparison.OrdinalIgnoreCase);

    public async Task HandleAsync(MongoId sessionId, HttpContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await ((context.Request.Method, context.Request.Path.Value!.TrimEnd('/')) switch
            {
                ("GET", Root) => Show(context, cancellationToken),
                ("POST", Save) => Store(context, cancellationToken),
                _ => Answer(context, HttpStatusCode.NotFound, "There is no such page.", cancellationToken),
            });
        }
        catch (Exception error) when (error is not OperationCanceledException && !context.Response.HasStarted)
        {
            logger.Error($"[Outrider] The settings page failed: {error}");
            await Answer(context, HttpStatusCode.InternalServerError, "That did not work. The server log says why.", cancellationToken);
        }
    }

    private static Task Show(HttpContext context, CancellationToken cancellationToken)
    {
        string? problem = null;
        var settings = new ServerSettings();
        try
        {
            settings = ServerSettings.Read(ConfigFile);
        }
        catch (JsonException error)
        {
            problem = $"config.json is not valid, so the page shows the defaults and cannot save: {error.Message}";
        }

        using Stream stream = typeof(SettingsPage).Assembly.GetManifestResourceStream("settings.html")!;
        using var reader = new StreamReader(stream);

        // The serializer escapes angle brackets, so no text can end the script block.
        string data = new JsonObject
        {
            ["version"] = ModInfo.Version, ["settings"] = settings.ToJson(), ["defaults"] = new ServerSettings().ToJson(), ["maySave"] = problem is null && IsNear(context), ["problem"] = problem,
        }.ToJsonString();
        return Send(context, "text/html; charset=utf-8", reader.ReadToEnd().Replace("__DATA__", data), cancellationToken);
    }

    private async Task Store(HttpContext context, CancellationToken cancellationToken)
    {
        if (!IsNear(context) || !context.Request.Headers.ContainsKey(OwnHeader))
        {
            await Answer(context, HttpStatusCode.Forbidden, "Settings can be saved only on the computer of the server.", cancellationToken);
            return;
        }

        if (context.Request.ContentLength is not (> 0 and < MostBytes))
        {
            await Answer(context, HttpStatusCode.BadRequest, "No settings were sent.", cancellationToken);
            return;
        }

        await _one.WaitAsync(cancellationToken);
        try
        {
            if (await JsonNode.ParseAsync(context.Request.Body, cancellationToken: cancellationToken) is not JsonObject sent || sent.Any(entry => entry.Value is null))
            {
                throw new JsonException("a value is missing");
            }

            JsonObject known = new ServerSettings().ToJson();
            string before = File.Exists(ConfigFile) ? await File.ReadAllTextAsync(ConfigFile, cancellationToken) : "{\n}\n";
            string after = ConfigText.Change(before, sent.Where(entry => known.ContainsKey(entry.Key)));
            if (ServerSettings.Parse(after).Fault() is { } fault)
            {
                await Answer(context, HttpStatusCode.BadRequest, fault, cancellationToken);
                return;
            }

            if (after != before)
            {
                await File.WriteAllTextAsync(ConfigFile + ".new", after, cancellationToken);
                if (File.Exists(ConfigFile))
                {
                    File.Copy(ConfigFile, ConfigFile + ".bak", true);
                }

                File.Move(ConfigFile + ".new", ConfigFile, true);
                logger.Info("[Outrider] config.json was changed in the browser. It counts when the server starts again; the old file is config.json.bak.");
            }

            await Answer(context, HttpStatusCode.OK, after == before ? "Nothing was different." : "Saved. Restart the server, then it counts.", cancellationToken);
        }
        catch (JsonException error)
        {
            await Answer(context, HttpStatusCode.BadRequest, $"These settings are not valid: {error.Message}", cancellationToken);
        }
        finally
        {
            _one.Release();
        }
    }

    /// <summary>A browser on this computer may also use its address in the network.</summary>
    private static bool IsNear(HttpContext context) =>
        context.Connection.RemoteIpAddress is { } from && (IPAddress.IsLoopback(from) || from.Equals(context.Connection.LocalIpAddress));

    private static Task Answer(HttpContext context, HttpStatusCode code, string text, CancellationToken cancellationToken)
    {
        context.Response.StatusCode = (int)code;
        return Send(context, "text/plain; charset=utf-8", text, cancellationToken);
    }

    private static Task Send(HttpContext context, string type, string text, CancellationToken cancellationToken)
    {
        context.Response.ContentType = type;
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.XFrameOptions = "DENY";
        return context.Response.WriteAsync(text, cancellationToken);
    }
}

/// <summary>Writes the address after all other mods, so that it stands near the end of the server's window.</summary>
[Injectable(TypePriority = int.MaxValue)]
public sealed class SettingsPageNotice(SettingsPage page) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        page.Announce();
        return Task.CompletedTask;
    }
}
