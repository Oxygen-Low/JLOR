using System;

namespace JLOR.Performance;

// Half-open card indices. Padding is counted in complete rows (or columns).
internal readonly struct ManifestRange
{
    public readonly int Start, End, Before, After;

    private ManifestRange(int start, int end, int before, int after) =>
        (Start, End, Before, After) = (start, end, before, after);

    public static ManifestRange Visible(int count, int columns, float pitch, float offset, float viewport)
    {
        int rows = (count + columns - 1) / columns;
        offset = Math.Max(0, Math.Min(offset, rows * pitch - viewport));
        int first = Math.Max(0, (int)Math.Floor(offset / pitch) - 1);
        int end = Math.Min(rows, (int)Math.Ceiling((offset + viewport) / pitch) + 1);
        return new ManifestRange(first * columns, Math.Min(end * columns, count), first, rows - end);
    }
}
