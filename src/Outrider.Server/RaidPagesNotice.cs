using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;

namespace Outrider.Server;

/// <summary>Writes the address of the raid pages after all other mods, so that it stands near the end of the server's window.</summary>
[Injectable(TypePriority = int.MaxValue)]
public sealed class RaidPagesNotice(RaidPages pages) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        pages.Announce();
        return Task.CompletedTask;
    }
}
