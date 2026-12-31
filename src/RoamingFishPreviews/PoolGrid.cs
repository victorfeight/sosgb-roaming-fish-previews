using System;
using System.Collections.Generic;
using System.Numerics;

namespace RoamingFishPreviews;

// FieldData uses row-major grid indices and a reversed world X axis.
// Copy the four scalars once per layer instead of crossing IL2CPP for each cell.
internal readonly record struct PoolGrid(int Width, float Size, float CenterX, float CenterY)
{
    internal HashSet<(int X, int Y)> Cells(ReadOnlySpan<uint> bits)
    {
        if (Width <= 0 || !(Size > 0f) || !float.IsFinite(Size))
            throw new InvalidOperationException("Fishing grid is not loaded yet.");
        // One population count per word avoids growing and rehashing the
        // set repeatedly during a map transition.
        int count = 0;
        foreach (uint word in bits) count += BitOperations.PopCount(word);
        var cells = new HashSet<(int X, int Y)>(count);
        for (int i = 0; i < bits.Length; i++)
        {
            uint word = bits[i];
            while (word != 0)
            {
                int index = i * 32 + BitOperations.TrailingZeroCount(word);
                int row = Math.DivRem(index, Width, out int col);
                cells.Add((col, row));
                word &= word - 1;
            }
        }
        return cells;
    }

    internal (float X, float Z) Center(int x, int y) =>
        (CenterX - (x * Size + Size * 0.5f), y * Size + Size * 0.5f - CenterY);
}
