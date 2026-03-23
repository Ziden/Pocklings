using Pocklings.GameLogic;
using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Tests;

public class StateHasherTests
{
    [Fact]
    public void Hash_SameState_ReturnsSameHash()
    {
        var data1 = GameData.CreateNew("player1");
        var data2 = GameData.CreateNew("player1");

        Assert.Equal(StateHasher.Hash(data1), StateHasher.Hash(data2));
    }

    [Fact]
    public void Hash_DifferentAccountId_ReturnsDifferentHash()
    {
        var data1 = GameData.CreateNew("player1");
        var data2 = GameData.CreateNew("player2");

        Assert.NotEqual(StateHasher.Hash(data1), StateHasher.Hash(data2));
    }

    [Fact]
    public void Hash_GoldChanged_ReturnsDifferentHash()
    {
        var data1 = GameData.CreateNew("player1");
        var data2 = GameData.CreateNew("player1");
        data2.Set(data2.Get<PlayerState>() with { Gold = 100 });

        Assert.NotEqual(StateHasher.Hash(data1), StateHasher.Hash(data2));
    }

    [Fact]
    public void Hash_IsHexString32Chars()
    {
        var data = GameData.CreateNew("player1");
        var hash = StateHasher.Hash(data);

        Assert.Equal(64, hash.Length);   // SHA-256 = 32 bytes = 64 hex chars
        Assert.Matches("^[0-9a-f]{64}$", hash);
    }

    [Fact]
    public void Hash_IsDeterministic_AcrossMultipleCalls()
    {
        var data = GameData.CreateNew("abc");
        var results = Enumerable.Range(0, 10).Select(_ => StateHasher.Hash(data)).ToList();
        Assert.Single(results.Distinct());
    }
}
