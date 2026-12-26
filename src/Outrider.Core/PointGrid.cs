namespace Outrider.Core;

/// <summary>Finds points near a place without looking at all of them. The points never change.</summary>
public sealed class PointGrid
{
    private const float Cell = 10;
    private readonly IReadOnlyList<Vec3> _points;
    private readonly Dictionary<(int X, int Z), List<int>> _cells = [];

    public PointGrid(IReadOnlyList<Vec3> points)
    {
        _points = points;
        for (int i = 0; i < points.Count; i++)
        {
            (int, int) cell = (CellOf(points[i].X), CellOf(points[i].Z));
            if (!_cells.TryGetValue(cell, out List<int>? members))
            {
                _cells.Add(cell, members = []);
            }

            members.Add(i);
        }
    }

    /// <summary>Fills <paramref name="found"/> with the numbers of all points within the distance, in no order.</summary>
    public void Near(Vec3 centre, float distance, List<int> found)
    {
        found.Clear();
        for (int x = CellOf(centre.X - distance); x <= CellOf(centre.X + distance); x++)
        {
            for (int z = CellOf(centre.Z - distance); z <= CellOf(centre.Z + distance); z++)
            {
                if (!_cells.TryGetValue((x, z), out List<int>? members))
                {
                    continue;
                }

                foreach (int index in members)
                {
                    if (_points[index].DistanceTo(centre) <= distance)
                    {
                        found.Add(index);
                    }
                }
            }
        }
    }

    private static int CellOf(float value) => (int)MathF.Floor(value / Cell);
}
