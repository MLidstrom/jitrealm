using JitRealm.Mud.Network;
using Xunit;

namespace JitRealm.Tests;

public sealed class AddressCounterTests
{
    [Fact]
    public void OneAddressGetsOnlySoManyPlaces()
    {
        var counter = new AddressCounter(2);

        Assert.True(counter.TryAdd("203.0.113.5"));
        Assert.True(counter.TryAdd("203.0.113.5"));
        Assert.False(counter.TryAdd("203.0.113.5"));
        Assert.True(counter.TryAdd("203.0.113.6"));

        counter.Remove("203.0.113.5");
        Assert.True(counter.TryAdd("203.0.113.5"));
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("::ffff:127.0.0.1")]
    [InlineData(null)]
    public void ThisMachineIsNotCounted(string? address)
    {
        var counter = new AddressCounter(1);

        Assert.True(counter.TryAdd(address));
        Assert.True(counter.TryAdd(address));
    }
}
