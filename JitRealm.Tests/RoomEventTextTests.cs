using JitRealm.Mud.AI;
using Xunit;

namespace JitRealm.Tests;

public class RoomEventTextTests
{
    [Fact]
    public void SpeechHasNoQuotesAndStartsWithACapital()
    {
        var e = new RoomEvent { Type = RoomEventType.Speech, ActorId = "x", ActorName = "a young woman", Message = "Hello" };
        Assert.Equal("A young woman says: Hello", e.Description);
    }

    [Fact]
    public void ProperNameIsKept()
    {
        var e = new RoomEvent { Type = RoomEventType.Arrival, ActorId = "x", ActorName = "Lily", Direction = "north" };
        Assert.Equal("Lily arrives from the north.", e.Description);
    }

    [Fact]
    public void AQuestionReadsAsAskingTheTarget()
    {
        var e = new RoomEvent { Type = RoomEventType.Speech, ActorId = "x", ActorName = "Mats", Message = "Who are you?", Target = "Lily", Asking = true };
        Assert.Equal("Mats asks Lily: Who are you?", e.Description);
    }
}
