namespace CardDemo.Contracts;

public static class CardDemoRoles
{
    public const string Admin = "Admin";
    public const string User = "User";

    public static string FromLegacyUserType(char userType) =>
        char.ToUpperInvariant(userType) == 'A' ? Admin : User;
}

public static class CardDemoPolicies
{
    public const string AdminOnly = "AdminOnly";
    public const string AuthenticatedUser = "AuthenticatedUser";
}
