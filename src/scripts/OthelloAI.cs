using System;
using System.Collections.Generic;

namespace OthelloGodot;

/// <summary>
/// Othello AI using Minimax with Alpha-Beta pruning and positional heuristics.
/// Player 2 = CPU (White).
/// </summary>
public static class OthelloAI
{
    private const int MaxDepth = 6;
    private const int Inf      = 1_000_000;

    // ── Positional weight table (classic Othello weights) ────────────────────
    private static readonly int[,] Weights = {
        { 100, -20,  10,  5,  5,  10, -20, 100 },
        { -20, -40,  -5, -5, -5,  -5, -40, -20 },
        {  10,  -5,   1,  1,  1,   1,  -5,  10 },
        {   5,  -5,   1,  0,  0,   1,  -5,   5 },
        {   5,  -5,   1,  0,  0,   1,  -5,   5 },
        {  10,  -5,   1,  1,  1,   1,  -5,  10 },
        { -20, -40,  -5, -5, -5,  -5, -40, -20 },
        { 100, -20,  10,  5,  5,  10, -20, 100 },
    };

    /// <summary>Returns the best move for the CPU (player 2).</summary>
    public static (int r, int c) GetBestMove(Board board)
    {
        var moves = board.GetValidMoves(2);
        if (moves.Count == 0) return (-1, -1);
        if (moves.Count == 1) return moves[0];

        (int r, int c) best = moves[0];
        int bestScore = -Inf;

        foreach (var move in moves)
        {
            var clone = board.Clone();
            clone.ApplyMove(move.r, move.c, 2);
            int score = Minimax(clone, MaxDepth - 1, -Inf, Inf, false);
            if (score > bestScore)
            {
                bestScore = score;
                best = move;
            }
        }
        return best;
    }

    // ── Minimax + Alpha-Beta ─────────────────────────────────────────────────
    private static int Minimax(Board board, int depth, int alpha, int beta, bool maximizing)
    {
        int currentPlayer = maximizing ? 2 : 1;

        if (depth == 0 || board.IsGameOver())
            return Evaluate(board);

        var moves = board.GetValidMoves(currentPlayer);

        // No moves → pass turn
        if (moves.Count == 0)
            return Minimax(board, depth - 1, alpha, beta, !maximizing);

        if (maximizing)
        {
            int value = -Inf;
            foreach (var move in moves)
            {
                var clone = board.Clone();
                clone.ApplyMove(move.r, move.c, 2);
                value = Math.Max(value, Minimax(clone, depth - 1, alpha, beta, false));
                alpha = Math.Max(alpha, value);
                if (alpha >= beta) break; // β cut-off
            }
            return value;
        }
        else
        {
            int value = Inf;
            foreach (var move in moves)
            {
                var clone = board.Clone();
                clone.ApplyMove(move.r, move.c, 1);
                value = Math.Min(value, Minimax(clone, depth - 1, alpha, beta, true));
                beta = Math.Min(beta, value);
                if (beta <= alpha) break; // α cut-off
            }
            return value;
        }
    }

    // ── Heuristic evaluation (positive = good for CPU/White) ─────────────────
    private static int Evaluate(Board board)
    {
        if (board.IsGameOver())
        {
            int winner = board.Winner();
            if (winner == 2) return Inf;
            if (winner == 1) return -Inf;
            return 0;
        }

        int total = board.TotalPieces();

        // ── 1. Positional score
        int posScore = 0;
        for (int r = 0; r < Board.Size; r++)
            for (int c = 0; c < Board.Size; c++)
            {
                int cell = board.Get(r, c);
                if (cell == 2)      posScore += Weights[r, c];
                else if (cell == 1) posScore -= Weights[r, c];
            }

        // ── 2. Mobility (number of available moves)
        int cpuMoves    = board.GetValidMoves(2).Count;
        int playerMoves = board.GetValidMoves(1).Count;
        int mobility = 0;
        if (cpuMoves + playerMoves > 0)
            mobility = 100 * (cpuMoves - playerMoves) / (cpuMoves + playerMoves);

        // ── 3. Parity (piece count) — only important near end-game
        int cpuCount    = board.Count(2);
        int playerCount = board.Count(1);
        int parity = 0;
        if (total > 50) // weight parity heavily in end-game
            parity = 200 * (cpuCount - playerCount);
        else
            parity = 10  * (cpuCount - playerCount);

        // ── 4. Corner capture bonus
        int corners = 0;
        foreach (var (r, c) in new[] { (0,0),(0,7),(7,0),(7,7) })
        {
            int cell = board.Get(r, c);
            if (cell == 2) corners += 300;
            else if (cell == 1) corners -= 300;
        }

        return posScore * 2 + mobility * 3 + parity + corners;
    }
}
