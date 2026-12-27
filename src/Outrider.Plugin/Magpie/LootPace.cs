using EFT.InventoryLogic;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>Makes the game's own looting take as long as it would take a player. Moves no items itself.</summary>
internal sealed class LootPace(LootTime time)
{
    private readonly Dictionary<IntPtr, LootWait> _waits = [];

    /// <summary>Seconds that Outrider added at containers and items, and the full times at bodies.</summary>
    public SampleStats Points { get; } = new();

    public SampleStats Bodies { get; } = new();

    /// <summary>The game calls this on every brain update of a bot that stands at a loot point.</summary>
    /// <returns>False while the bot still searches.</returns>
    public bool MayTake(PatrolLootPointsData work)
    {
        if (!time.IsOn || work._atPointNow || work._cachedLootPoint is not { } point)
        {
            return true;
        }

        if (!_waits.TryGetValue(work.Pointer, out LootWait? wait))
        {
            _waits.Add(work.Pointer, wait = new LootWait());
        }

        float seconds = 0;
        bool ready = wait.Ask(point.Id, Time.time, () => seconds = time.BeforePoint(CellsAt(point)));
        if (wait.Began)
        {
            Points.Add(seconds);
        }

        return ready;
    }

    /// <summary>The bot has just knelt down at a body. The game's own pause is nearly the same for every body.</summary>
    public void Kneel(BotDeadBodyWork work, DeadBody body)
    {
        if (!time.IsOn || body?.Player is not { } dead || dead == null || dead.Inventory?.Equipment is not { } equipment)
        {
            return;
        }

        int cells = 0;
        foreach (EquipmentSlot slot in new[] { EquipmentSlot.Backpack, EquipmentSlot.TacticalVest, EquipmentSlot.Pockets })
        {
            cells += Cells(equipment.GetSlot(slot)?.ContainedItem);
        }

        float seconds = time.AtBody(cells);
        work._unpauseTime = Math.Max(work._unpauseTime, Time.time + seconds);
        Bodies.Add(seconds);
    }

    private static int CellsAt(AILootPoint point) =>
        point.LootableContainer != null ? Cells(point.LootableContainer.ItemOwner?.RootItem) : 0;

    /// <summary>Size of the grids of one item, without what lies in them.</summary>
    private static int Cells(Item? item)
    {
        int cells = 0;
        if (item?.TryCast<CompoundItem>()?.Grids is { } grids)
        {
            foreach (Grid grid in grids)
            {
                cells += grid is null ? 0 : grid.GridWidth * grid.GridHeight;
            }
        }

        return cells;
    }
}
