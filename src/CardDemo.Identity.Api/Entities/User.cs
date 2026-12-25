namespace CardDemo.Identity.Api.Entities;

public sealed class User
{
    public string UserId { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public char UserType { get; set; } = 'U';
}
