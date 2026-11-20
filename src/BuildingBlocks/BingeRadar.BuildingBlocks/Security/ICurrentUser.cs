namespace BingeRadar.BuildingBlocks.Security;

/// <summary>
/// The user making the request. Until authentication exists this is a fixed demo user
/// (<see cref="DemoCurrentUser"/>); real auth replaces the registration, not the callers.
/// </summary>
public interface ICurrentUser
{
    Guid UserId { get; }
}

public sealed class DemoCurrentUser : ICurrentUser
{
    public static readonly Guid DemoUserId = Guid.Parse("01933b5e-0000-7000-8000-00000000d000");

    public Guid UserId => DemoUserId;
}
