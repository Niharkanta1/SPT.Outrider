using System.Drawing;
using System.Net;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Outrider.Core;
using Outrider.Core.Recording;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Servers.Http;

namespace Outrider.Server;

/// <summary>
/// Shows the list of raids and each raid in a browser, and deletes raids. Deleting works only from the computer of the server,
/// unless the settings say otherwise, and never from a page of another site.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class RaidPages(HttpConfig http, ISptLogger<RaidPages> logger) : IHttpListener
{
    public const string Root = "/outrider";
    private const string Raids = Root + "/raids";
    private const string Maps = Root + "/maps";
    private const string Ready = Root + "/ready";
    private const string Paper = Root + "/paper";

    /// <summary>Browsers let only pages of this server send this header.</summary>
    private const string OwnHeader = "X-Outrider";
    private const int MostBytes = 1 << 20;
    private readonly MapFolder _photos = new(Path.Combine(GameFolder, "BepInEx", "Outrider", "maps"), Maps);
    private readonly MapFolder _ready = new(Path.Combine(OwnFolder, "maps"), Ready);
    private readonly MapFolder _paper = new(Path.Combine(OwnFolder, "maps-paper"), Paper);
    private RaidShelf _shelf = new([]);
    private bool _anybodyMayDelete;

    /// <summary>The server lies in SPT_Runtime of the game, this file in user/mods/Outrider.</summary>
    private static string GameFolder => Path.GetFullPath(Path.Combine(OwnFolder, "..", "..", "..", ".."));

    /// <summary>The address of the raids in the separate mod for 3D replays, or null when it is not installed.</summary>
    private static string? Replay => Directory.Exists(Path.Combine(OwnFolder, "..", "Outrider3dReplay")) ? "/outrider3dreplay/raids" : null;

    private static string OwnFolder => Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;

    public void Start(ServerSettings settings)
    {
        _anybodyMayDelete = settings.DeleteRaidsFromOtherComputers;
        _shelf = new RaidShelf([.. (settings.MoreGameFolders ?? []).Prepend(GameFolder).Select(folder => Path.Combine(folder, "BepInEx", "Outrider", "reports")).Distinct(StringComparer.OrdinalIgnoreCase)]);
        _ = Task.Run(() =>
        {
            try
            {
                (int count, long saved) = _shelf.Pack();
                if (count > 0)
                {
                    logger.Info($"[Outrider] {count} recordings compressed, {saved / 1_000_000} MB saved.");
                }
            }
            catch (Exception error)
            {
                logger.Warning($"[Outrider] Compressing old recordings failed: {error.Message}");
            }
        });
    }

    /// <summary>Tells the user where the raids are.</summary>
    public void Announce() =>
        logger.Info($"[Outrider] Raid information: open it at https://{(http.Ip is "0.0.0.0" or "::" ? "127.0.0.1" : http.Ip)}:{http.Port}{Root}");

    public bool CanHandle(HttpContext context) => context.Request.Path.StartsWithSegments(Root, StringComparison.OrdinalIgnoreCase);

    public async Task HandleAsync(MongoId sessionId, HttpContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            string path = context.Request.Path.Value!.TrimEnd('/');
            Task answer = (context.Request.Method, path) switch
            {
                ("GET", Root or Raids) => Page(context, RaidPage.MakeList(_shelf.List(), MayDelete(context), Replay, _ready, _photos), cancellationToken),
                ("GET", _) when path.StartsWith(Raids + "/", StringComparison.Ordinal) => ShowRaid(context, path[(Raids.Length + 1)..], cancellationToken),
                ("GET", _) when path.StartsWith(Maps + "/", StringComparison.Ordinal) => ShowPicture(context, _photos, path[(Maps.Length + 1)..], cancellationToken),
                ("GET", _) when path.StartsWith(Ready + "/", StringComparison.Ordinal) => ShowPicture(context, _ready, path[(Ready.Length + 1)..], cancellationToken),
                ("GET", _) when path.StartsWith(Paper + "/", StringComparison.Ordinal) => ShowPicture(context, _paper, path[(Paper.Length + 1)..], cancellationToken),
                ("POST", Raids + "/delete") => Delete(context, cancellationToken),
                _ => Refuse(context, HttpStatusCode.NotFound, "There is no such page.", cancellationToken),
            };
            await answer;
        }
        catch (Exception error) when (error is not OperationCanceledException && !context.Response.HasStarted)
        {
            bool busy = error is IOException;
            if (!busy)
            {
                logger.Error($"[Outrider] The page {context.Request.Path} failed: {error}");
            }

            await Refuse(context, busy ? HttpStatusCode.Conflict : HttpStatusCode.InternalServerError, busy ? "This raid is still being recorded. Try again after it." : "This page could not be made. The server log says why.", cancellationToken);
        }
    }

    private Task ShowRaid(HttpContext context, string raid, CancellationToken cancellationToken)
    {
        if (_shelf.Recording(raid) is { } recording)
        {
            return Page(context, RaidPage.Make(RecordingFile.Load(recording), _photos, _ready, _paper, Raids, Replay is { } replay ? $"{replay}/{raid}" : null), cancellationToken);
        }

        return _shelf.Report(raid) is { } report
            ? Send(context, "text/plain; charset=utf-8", File.ReadAllText(report), cancellationToken)
            : Refuse(context, HttpStatusCode.NotFound, "This raid does not exist any more.", cancellationToken);
    }

    /// <summary>Only files that the pictures of a map name are sent.</summary>
    private Task ShowPicture(HttpContext context, MapFolder from, string name, CancellationToken cancellationToken)
    {
        string[] parts = name.Split('/');
        if (parts is not [var map, var file] || map != MapPicture.Folder(map) || Path.GetFileName(file) != file || Path.GetExtension(file) != ".jpg"
            || new FileInfo(Path.Combine(from.Path, map, file)) is not { Exists: true } picture)
        {
            return Refuse(context, HttpStatusCode.NotFound, "There is no such picture.", cancellationToken);
        }

        context.Response.ContentType = "image/jpeg";
        context.Response.ContentLength = picture.Length;
        return context.Response.SendFileAsync(picture.FullName, cancellationToken);
    }

    private async Task Delete(HttpContext context, CancellationToken cancellationToken)
    {
        if (!MayDelete(context) || !context.Request.Headers.ContainsKey(OwnHeader))
        {
            await Refuse(context, HttpStatusCode.Forbidden, "Raids can be deleted only on the computer of the server", cancellationToken);
            return;
        }

        if (context.Request.ContentLength is not (> 0 and < MostBytes))
        {
            await Refuse(context, HttpStatusCode.BadRequest, "No raids were named", cancellationToken);
            return;
        }

        string[] raids;
        try
        {
            raids = await JsonSerializer.DeserializeAsync<string[]>(context.Request.Body, cancellationToken: cancellationToken) ?? [];
        }
        catch (JsonException)
        {
            await Refuse(context, HttpStatusCode.BadRequest, "The list of raids is not valid", cancellationToken);
            return;
        }

        RaidRemoval result = _shelf.Delete(raids.OfType<string>());
        logger.Info($"[Outrider] {result.Deleted} raids deleted in the browser, {result.Bytes / 1_000_000} MB.");
        await Send(context, "application/json", JsonSerializer.Serialize(result, RecordJson.Options), cancellationToken);
    }

    /// <summary>A browser on this computer may also use its address in the network.</summary>
    private bool MayDelete(HttpContext context) =>
        _anybodyMayDelete || (context.Connection.RemoteIpAddress is { } from && (IPAddress.IsLoopback(from) || from.Equals(context.Connection.LocalIpAddress)));

    private static Task Page(HttpContext context, string text, CancellationToken cancellationToken) => Send(context, "text/html; charset=utf-8", text, cancellationToken);

    private static Task Refuse(HttpContext context, HttpStatusCode code, string text, CancellationToken cancellationToken)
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
