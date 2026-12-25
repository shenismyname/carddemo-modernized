namespace CardDemo.Identity.Api.Dtos;

public sealed record LoginRequest(string UserId, string Password);

public sealed record RefreshRequest(string RefreshToken);

public sealed record LogoutRequest(string RefreshToken);

public sealed record UserProfileDto(
    string UserId,
    string FirstName,
    string LastName,
    string UserType,
    string Role);

public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    UserProfileDto User);

public sealed record MenuItemDto(
    int OptionNumber,
    string Name,
    string LegacyProgram,
    string Route,
    string Description);

public sealed record MenuResponse(
    string Role,
    string Title,
    string LegacyScreen,
    IReadOnlyList<MenuItemDto> Items);
