using Godot;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OthelloGodot;

public partial class Main : Node2D
{
    // ── Board layout ─────────────────────────────────────────────────────────
    private const int   CellSize   = 72;   // px per cell
    private const int   BoardOfsX  = 36;   // left margin
    private const int   BoardOfsY  = 80;   // top margin (leaves room for score bar)
    private const float AiDelay    = 0.45f; // seconds before AI plays

    // ── State ─────────────────────────────────────────────────────────────────
    private Board                   _board       = new();
    private readonly Piece?[,]      _pieces      = new Piece[Board.Size, Board.Size];
    private readonly List<Node2D>   _hints       = new();
    private int                     _currentTurn = 1; // 1=human(black) 2=cpu(white)
    private bool                    _busy        = false; // blocks input during AI/animations

    // ── Resources ────────────────────────────────────────────────────────────
    private PackedScene    _pieceScene  = null!;
    private Texture2D      _hintTex     = null!;
    private AudioStreamPlayer _sndPlace = null!;
    private AudioStreamPlayer _sndFlip  = null!;
    private AudioStreamPlayer _sndWin   = null!;
    private AudioStreamPlayer _sndLose  = null!;

    // ── UI nodes ──────────────────────────────────────────────────────────────
    private Label  _blackScore   = null!;
    private Label  _whiteScore   = null!;
    private Label  _turnLabel    = null!;
    private Label  _messageLabel = null!;

    // ── Draw board colours ────────────────────────────────────────────────────
    private static readonly Color BgColor        = new(0.08f, 0.08f, 0.10f);
    private static readonly Color BoardColor      = new(0.13f, 0.53f, 0.20f);
    private static readonly Color BoardDarkColor  = new(0.11f, 0.45f, 0.17f);
    private static readonly Color LineColor       = new(0.06f, 0.35f, 0.12f);
    private static readonly Color DotColor        = new(0.06f, 0.30f, 0.10f);

    // ─────────────────────────────────────────────────────────────────────────
    public override void _Ready()
    {
        _pieceScene = GD.Load<PackedScene>("res://scenes/Piece.tscn");
        _hintTex    = GD.Load<Texture2D>("res://assets/sprites/hint.png");

        _sndPlace = GetNode<AudioStreamPlayer>("SndPlace");
        _sndFlip  = GetNode<AudioStreamPlayer>("SndFlip");
        _sndWin   = GetNode<AudioStreamPlayer>("SndWin");
        _sndLose  = GetNode<AudioStreamPlayer>("SndLose");

        _blackScore   = GetNode<Label>("UI/TopBar/BlackScore");
        _whiteScore   = GetNode<Label>("UI/TopBar/WhiteScore");
        _turnLabel    = GetNode<Label>("UI/TopBar/TurnLabel");
        _messageLabel = GetNode<Label>("UI/MessageLabel");

        SpawnInitialPieces();
        ShowHints();
        UpdateUI();
    }

    // ── Input ─────────────────────────────────────────────────────────────────
    public override void _Input(InputEvent e)
    {
        if (e is InputEventKey k && k.Pressed && k.Keycode == Key.R)
        {
            GetTree().ReloadCurrentScene();
            return;
        }

        if (_busy) return;
        if (_currentTurn != 1) return;

        if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            // Use viewport position directly — Main Node2D sits at (0,0) with no transform
            var (row, col) = PixelToCell(mb.Position);
            if (row < 0) return;
            if (!_board.IsValidMove(row, col, 1)) return;
            GetViewport().SetInputAsHandled();
            _ = PlayMoveAsync(row, col, 1);
        }
    }

    // ── Move execution ────────────────────────────────────────────────────────
    private async Task PlayMoveAsync(int row, int col, int player)
    {
        _busy = true;
        ClearHints();

        // Place piece
        PlacePiece(row, col, player);
        _sndPlace.Play();
        await ToSignal(GetTree().CreateTimer(0.12f), Timer.SignalName.Timeout);

        // Animate flips
        var flips = _board.GetFlips(row, col, player);
        _board.ApplyMove(row, col, player);
        foreach (var (r, c) in flips)
        {
            _pieces[r, c]?.FlipTo(player);
            _sndFlip.Play();
            await ToSignal(GetTree().CreateTimer(0.07f), Timer.SignalName.Timeout);
        }

        await ToSignal(GetTree().CreateTimer(0.15f), Timer.SignalName.Timeout);
        UpdateUI();

        if (_board.IsGameOver()) { EndGame(); return; }

        // Switch turn
        int next = 3 - player;
        if (!_board.HasAnyMove(next))
        {
            // Pass — show message briefly
            _turnLabel.Text = next == 1 ? "⬛ sem jogadas — passa!" : "⬜ sem jogadas — passa!";
            await ToSignal(GetTree().CreateTimer(1.2f), Timer.SignalName.Timeout);
            next = player; // same player continues
        }

        _currentTurn = next;
        UpdateUI();

        if (_currentTurn == 2)
            _ = AiTurnAsync();
        else
        {
            ShowHints();
            _busy = false;
        }
    }

    private async Task AiTurnAsync()
    {
        _busy = true;
        await ToSignal(GetTree().CreateTimer(AiDelay), Timer.SignalName.Timeout);

        var (row, col) = OthelloAI.GetBestMove(_board);
        if (row >= 0)
            await PlayMoveAsync(row, col, 2);
        else
        {
            // AI has no move
            _currentTurn = 1;
            ShowHints();
            _busy = false;
        }
    }

    // ── Piece management ─────────────────────────────────────────────────────
    private void SpawnInitialPieces()
    {
        for (int r = 0; r < Board.Size; r++)
            for (int c = 0; c < Board.Size; c++)
            {
                int p = _board.Get(r, c);
                if (p != 0) SpawnPiece(r, c, p);
            }
    }

    private void SpawnPiece(int row, int col, int player)
    {
        var piece = _pieceScene.Instantiate<Piece>();
        piece.Position = CellCenter(row, col);
        AddChild(piece);
        piece.Init(player);
        _pieces[row, col] = piece;
    }

    private void PlacePiece(int row, int col, int player)
    {
        SpawnPiece(row, col, player);
        // Scale-in animation
        var p = _pieces[row, col]!;
        p.Scale = Vector2.Zero;
        var tween = CreateTween();
        tween.TweenProperty(p, "scale", Vector2.One, 0.12f)
             .SetTrans(Tween.TransitionType.Back)
             .SetEase(Tween.EaseType.Out);
    }

    // ── Hints ────────────────────────────────────────────────────────────────
    private void ShowHints()
    {
        ClearHints();
        if (_currentTurn != 1) return;
        foreach (var (r, c) in _board.GetValidMoves(1))
        {
            var hint = new Sprite2D();
            hint.Texture  = _hintTex;
            hint.Position = CellCenter(r, c);
            hint.Modulate = new Color(1, 1, 1, 0.7f);
            AddChild(hint);
            _hints.Add(hint);
        }
    }

    private void ClearHints()
    {
        foreach (var h in _hints) h.QueueFree();
        _hints.Clear();
    }

    // ── UI ───────────────────────────────────────────────────────────────────
    private void UpdateUI()
    {
        _blackScore.Text = $"⬛ {_board.Count(1)}";
        _whiteScore.Text = $"⬜ {_board.Count(2)}";
        _turnLabel.Text  = _currentTurn == 1 ? "Sua vez (⬛)" : "CPU pensando…";
    }

    private void EndGame()
    {
        _busy = true;
        int winner = _board.Winner();
        int b = _board.Count(1), w = _board.Count(2);

        if (winner == 1)      { _sndWin.Play();  _messageLabel.Text = $"🎉 Você venceu!\n{b} × {w}"; }
        else if (winner == 2) { _sndLose.Play(); _messageLabel.Text = $"CPU venceu!\n{w} × {b}"; }
        else                  { _sndWin.Play();  _messageLabel.Text = $"Empate!\n{b} × {w}"; }

        _messageLabel.Visible = true;
        _turnLabel.Text = "Pressione R para reiniciar";
        _busy = false;
    }

    // ── Drawing ───────────────────────────────────────────────────────────────
    public override void _Draw()
    {
        // Checkerboard cells
        for (int r = 0; r < Board.Size; r++)
        {
            for (int c = 0; c < Board.Size; c++)
            {
                var color = (r + c) % 2 == 0 ? BoardColor : BoardDarkColor;
                var rect  = new Rect2(BoardOfsX + c * CellSize, BoardOfsY + r * CellSize, CellSize, CellSize);
                DrawRect(rect, color);
            }
        }

        // Grid lines
        for (int i = 0; i <= Board.Size; i++)
        {
            float x = BoardOfsX + i * CellSize;
            float y = BoardOfsY + i * CellSize;
            DrawLine(new Vector2(x, BoardOfsY), new Vector2(x, BoardOfsY + Board.Size * CellSize), LineColor, 1.5f);
            DrawLine(new Vector2(BoardOfsX, y), new Vector2(BoardOfsX + Board.Size * CellSize, y), LineColor, 1.5f);
        }

        // Star dots (standard Othello board dots)
        foreach (var (r, c) in new[] { (2,2),(2,6),(6,2),(6,6) })
            DrawCircle(CellCenter(r, c), 4f, DotColor);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private Vector2 CellCenter(int row, int col) =>
        new(BoardOfsX + col * CellSize + CellSize / 2f,
            BoardOfsY + row * CellSize + CellSize / 2f);

    private (int row, int col) PixelToCell(Vector2 pos)
    {
        int c = (int)((pos.X - BoardOfsX) / CellSize);
        int r = (int)((pos.Y - BoardOfsY) / CellSize);
        if (r < 0 || r >= Board.Size || c < 0 || c >= Board.Size) return (-1, -1);
        return (r, c);
    }
}
