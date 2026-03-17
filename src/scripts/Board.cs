using System;
using System.Collections.Generic;

namespace OthelloGodot;

/// <summary>
/// Pure logic — no Godot dependencies. Represents the 8×8 Othello board.
/// </summary>
public class Board
{
    public const int Size = 8;

    // 0 = empty, 1 = black (human), 2 = white (CPU)
    private readonly int[,] _cells = new int[Size, Size];

    public static readonly (int dr, int dc)[] Directions =
    {
        (-1,-1),(-1,0),(-1,1),
        ( 0,-1),       ( 0,1),
        ( 1,-1),( 1,0),( 1,1)
    };

    public Board()
    {
        // Standard starting position
        _cells[3, 3] = 2; _cells[3, 4] = 1;
        _cells[4, 3] = 1; _cells[4, 4] = 2;
    }

    private Board(Board other)
    {
        Array.Copy(other._cells, _cells, Size * Size);
    }

    public int Get(int row, int col) => _cells[row, col];

    public void Set(int row, int col, int player) => _cells[row, col] = player;

    public Board Clone() => new Board(this);

    // ── Counts ───────────────────────────────────────────────────────────────
    public int Count(int player)
    {
        int n = 0;
        for (int r = 0; r < Size; r++)
            for (int c = 0; c < Size; c++)
                if (_cells[r, c] == player) n++;
        return n;
    }

    public int TotalPieces() => Count(1) + Count(2);

    // ── Valid move detection ─────────────────────────────────────────────────
    public bool IsValidMove(int row, int col, int player)
    {
        if (_cells[row, col] != 0) return false;
        return GetFlips(row, col, player).Count > 0;
    }

    public List<(int r, int c)> GetValidMoves(int player)
    {
        var moves = new List<(int, int)>();
        for (int r = 0; r < Size; r++)
            for (int c = 0; c < Size; c++)
                if (IsValidMove(r, c, player)) moves.Add((r, c));
        return moves;
    }

    // Returns list of cells to flip when player plays at (row,col)
    public List<(int r, int c)> GetFlips(int row, int col, int player)
    {
        int opponent = 3 - player;
        var allFlips = new List<(int, int)>();

        foreach (var (dr, dc) in Directions)
        {
            var line = new List<(int, int)>();
            int r = row + dr, c = col + dc;
            while (r >= 0 && r < Size && c >= 0 && c < Size && _cells[r, c] == opponent)
            {
                line.Add((r, c));
                r += dr; c += dc;
            }
            if (line.Count > 0 && r >= 0 && r < Size && c >= 0 && c < Size && _cells[r, c] == player)
                allFlips.AddRange(line);
        }
        return allFlips;
    }

    // Applies a move; returns the list of flipped cells
    public List<(int r, int c)> ApplyMove(int row, int col, int player)
    {
        var flips = GetFlips(row, col, player);
        _cells[row, col] = player;
        foreach (var (r, c) in flips)
            _cells[r, c] = player;
        return flips;
    }

    // ── Game-over detection ──────────────────────────────────────────────────
    public bool HasAnyMove(int player) => GetValidMoves(player).Count > 0;

    public bool IsGameOver() => !HasAnyMove(1) && !HasAnyMove(2);

    public int Winner()
    {
        int b = Count(1), w = Count(2);
        if (b > w) return 1;
        if (w > b) return 2;
        return 0; // draw
    }
}
