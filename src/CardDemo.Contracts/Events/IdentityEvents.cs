namespace CardDemo.Contracts.Events;

[EventType("identity.user.created")]
public sealed record IdentityUserCreated(
    string UserId,
    string FirstName,
    string LastName,
    char UserType) : EventBase;

[EventType("identity.user.updated")]
public sealed record IdentityUserUpdated(
    string UserId,
    string FirstName,
    string LastName,
    char UserType) : EventBase;

[EventType("identity.user.deleted")]
public sealed record IdentityUserDeleted(
    string UserId) : EventBase;
