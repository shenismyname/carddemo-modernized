namespace CardDemo.Identity.Api.Dtos;

public sealed record UserDto(
    string UserId,
    string FirstName,
    string LastName,
    string UserType,
    string Role,
    bool IsLocked = false,
    DateTimeOffset? LockoutUntil = null);

public sealed record CreateUserRequest(
    string UserId,
    string FirstName,
    string LastName,
    string Password,
    string UserType);

public sealed record UpdateUserRequest(
    string FirstName,
    string LastName,
    string? Password,
    string UserType);

public sealed record PagedUsersResponse(
    IReadOnlyList<UserDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    bool HasPreviousPage,
    bool HasNextPage);
