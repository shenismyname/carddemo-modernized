using CardDemo.BuildingBlocks.Caching;
using CardDemo.Contracts;
using CardDemo.Identity.Api.Dtos;

namespace CardDemo.Identity.Api.Services;

public interface IMenuService
{
    Task<MenuResponse> GetMenuForRoleAsync(string role, CancellationToken cancellationToken = default);
}

public sealed class MenuService(ICacheService cache) : IMenuService
{
    private static readonly TimeSpan SessionMenuTtl = TimeSpan.FromHours(1);

    private static readonly MenuResponse AdminMenu = new(
        Role: CardDemoRoles.Admin,
        Title: "Admin Menu",
        LegacyScreen: "COADM01",
        Items:
        [
            new(1, "User List (Security)", "COUSR00C", "/admin/users", "Browse, search, and paginate security users"),
            new(2, "User Add (Security)", "COUSR01C", "/admin/users/new", "Register a new Admin or Regular user"),
            new(3, "User Update (Security)", "COUSR02C", "/admin/users", "Select a user to update details or role"),
            new(4, "User Delete (Security)", "COUSR03C", "/admin/users", "Select a user to remove from security store")
        ]);

    private static readonly MenuResponse UserMenu = new(
        Role: CardDemoRoles.User,
        Title: "Main Menu",
        LegacyScreen: "COMEN01",
        Items:
        [
            new(1, "Account View", "COACTVWC", "/accounts", "View account balances and customer profile"),
            new(2, "Account Update", "COACTUPC", "/accounts", "Update account and customer details"),
            new(3, "Credit Card List", "COCRDLIC", "/cards", "List credit cards by account or card number"),
            new(4, "Credit Card View", "COCRDSLC", "/cards", "Inspect credit card details"),
            new(5, "Credit Card Update", "COCRDUPC", "/cards", "Update credit card embossed name, status, or expiry"),
            new(6, "Transaction List", "COTRN00C", "/transactions", "Browse posted card transactions"),
            new(7, "Transaction View", "COTRN01C", "/transactions", "Inspect individual transaction details"),
            new(8, "Transaction Add", "COTRN02C", "/transactions/new", "Post a new transaction"),
            new(9, "Transaction Reports", "CORPT00C", "/reports", "Generate monthly, yearly, or custom transaction reports"),
            new(10, "Bill Payment", "COBIL00C", "/billpay", "Pay full account balance")
        ]);

    public async Task<MenuResponse> GetMenuForRoleAsync(string role, CancellationToken cancellationToken = default)
    {
        var normalizedRole = string.Equals(role, CardDemoRoles.Admin, StringComparison.OrdinalIgnoreCase)
            ? CardDemoRoles.Admin
            : CardDemoRoles.User;

        var cacheKey = CacheKeys.Menu(normalizedRole);
        var cached = await cache.GetOrSetAsync(
            cacheKey,
            _ => Task.FromResult<MenuResponse?>(normalizedRole == CardDemoRoles.Admin ? AdminMenu : UserMenu),
            SessionMenuTtl,
            cancellationToken);

        return cached ?? (normalizedRole == CardDemoRoles.Admin ? AdminMenu : UserMenu);
    }
}
