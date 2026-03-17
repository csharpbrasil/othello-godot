using Godot;

namespace OthelloGodot;

/// <summary>
/// Visual piece node: shows black or white disc and plays a flip animation via Tween.
/// </summary>
public partial class Piece : Node2D
{
    private Sprite2D _sprite = null!;

    private static Texture2D? _blackTex;
    private static Texture2D? _whiteTex;

    public int Player { get; private set; } // 1 = black, 2 = white

    public override void _Ready()
    {
        _blackTex ??= GD.Load<Texture2D>("res://assets/sprites/piece_black.png");
        _whiteTex ??= GD.Load<Texture2D>("res://assets/sprites/piece_white.png");
        _sprite = GetNode<Sprite2D>("Sprite2D");
    }

    public void Init(int player)
    {
        Player = player;
        _sprite.Texture = player == 1 ? _blackTex : _whiteTex;
    }

    /// <summary>Flip piece to the other colour with a squish-scale animation.</summary>
    public void FlipTo(int newPlayer)
    {
        Player = newPlayer;

        // Squish on X to zero then back, swapping texture at mid-point
        var tween = CreateTween();
        tween.TweenProperty(this, "scale:x", 0.0f, 0.08f)
             .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.In);
        tween.TweenCallback(Callable.From(() =>
        {
            _sprite.Texture = newPlayer == 1 ? _blackTex : _whiteTex;
        }));
        tween.TweenProperty(this, "scale:x", 1.0f, 0.08f)
             .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
    }
}
