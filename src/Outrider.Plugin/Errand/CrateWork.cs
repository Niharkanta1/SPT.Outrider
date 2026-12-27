using EFT.Interactive;
using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>
/// One bot searches one container that the game's bots ignore, such as an airdrop. The game's own code chooses and moves the items,
/// so that inventories stay correct.
/// </summary>
internal sealed class CrateWork(BotHandle bot, LootableContainer crate, float kneelUntil)
{
    private const float LongestSearch = 30;
    private Il2CppSystem.Threading.CancellationTokenSource? _cancel;
    private Il2CppSystem.Threading.Tasks.Task<bool>? _task;
    private float _deadline;
    private int _items;

    /// <returns>How it ended, or null while it goes on.</returns>
    public string? Tick(float now)
    {
        if (now < kneelUntil)
        {
            return null;
        }

        if (_task is null)
        {
            if (crate == null || crate.ItemOwner?.RootItem is not { } root)
            {
                return "nothing to search";
            }

            _items = BotHandle.CountItems(root);
            _cancel = new Il2CppSystem.Threading.CancellationTokenSource();
            _task = bot.TakeFrom(root, _cancel.Token);
            _deadline = now + LongestSearch;
            return null;
        }

        if (!_task.IsCompleted)
        {
            if (now < _deadline)
            {
                return null;
            }

            Cancel();
            return "took too long";
        }

        return _task.IsFaulted ? "failed: " + (_task.Exception?.Message ?? "no reason given") : _task.IsCanceled ? "cancelled" : _task.Result || HasFewerItems() ? "took something" : "took nothing";
    }

    /// <summary>The game's answer is no whenever its last move failed, also after it took other things.</summary>
    private bool HasFewerItems() => crate != null && crate.ItemOwner?.RootItem is { } root && BotHandle.CountItems(root) < _items;

    /// <summary>Lets a move that is under way end cleanly.</summary>
    public void Cancel()
    {
        if (_task is { IsCompleted: false })
        {
            _cancel?.Cancel();
        }
    }
}
