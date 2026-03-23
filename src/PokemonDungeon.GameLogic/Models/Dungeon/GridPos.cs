using System.Text.Json.Serialization;

namespace Pocklings.GameLogic.Models;

/// <summary>
/// An integer grid coordinate on a dungeon floor.
/// (0,0) is top-left. X increases right, Y increases down.
/// </summary>
public readonly record struct GridPos(int X, int Y)
{
    public static readonly GridPos Zero = new(0, 0);

    // JsonIgnore prevents the serializer following these computed neighbours
    // into an infinite cycle (North.North.North… → stack overflow / depth limit).
    [JsonIgnore] public GridPos North => new(X, Y - 1);
    [JsonIgnore] public GridPos South => new(X, Y + 1);
    [JsonIgnore] public GridPos West  => new(X - 1, Y);
    [JsonIgnore] public GridPos East  => new(X + 1, Y);

    public GridPos Step(MoveDir dir) => dir switch
    {
        MoveDir.North => North,
        MoveDir.South => South,
        MoveDir.West  => West,
        MoveDir.East  => East,
        _             => this
    };

    /// <summary>Chebyshev (king-move) distance — 1 step diagonally still = 1.</summary>
    public int ChebyshevTo(GridPos other)
        => Math.Max(Math.Abs(X - other.X), Math.Abs(Y - other.Y));

    /// <summary>Manhattan distance.</summary>
    public int ManhattanTo(GridPos other)
        => Math.Abs(X - other.X) + Math.Abs(Y - other.Y);

    public override string ToString() => $"({X},{Y})";
}

/// <summary>Cardinal movement directions on the floor grid.</summary>
public enum MoveDir { North, South, West, East }
