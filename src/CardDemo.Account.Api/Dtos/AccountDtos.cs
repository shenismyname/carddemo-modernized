using CardDemo.Contracts.Events;

namespace CardDemo.Account.Api.Dtos;

public sealed record AccountResponse(
    long AcctId,
    char ActiveStatus,
    decimal CurrBal,
    decimal CreditLimit,
    decimal CashCreditLimit,
    DateOnly? OpenDate,
    DateOnly? ExpirationDate,
    DateOnly? ReissueDate,
    decimal CurrCycCredit,
    decimal CurrCycDebit,
    string? AddrZip,
    string? GroupId)
{
    public static AccountResponse FromEntity(Entities.Account a) => new(
        a.AcctId,
        a.ActiveStatus,
        a.CurrBal,
        a.CreditLimit,
        a.CashCreditLimit,
        a.OpenDate,
        a.ExpirationDate,
        a.ReissueDate,
        a.CurrCycCredit,
        a.CurrCycDebit,
        a.AddrZip,
        a.GroupId);

    public static AccountUpserted ToUpsertedEvent(Entities.Account a) => new(
        AcctId: a.AcctId,
        Status: a.ActiveStatus,
        CurrBal: a.CurrBal,
        CreditLimit: a.CreditLimit,
        GroupId: a.GroupId);
}

public sealed record CreateAccountRequest(
    long? AcctId,
    char ActiveStatus,
    decimal CurrBal,
    decimal CreditLimit,
    decimal CashCreditLimit,
    DateOnly? OpenDate,
    DateOnly? ExpirationDate,
    DateOnly? ReissueDate,
    decimal CurrCycCredit,
    decimal CurrCycDebit,
    string? AddrZip,
    string? GroupId);

public sealed record UpdateAccountRequest(
    char ActiveStatus,
    decimal CurrBal,
    decimal CreditLimit,
    decimal CashCreditLimit,
    DateOnly? OpenDate,
    DateOnly? ExpirationDate,
    DateOnly? ReissueDate,
    decimal CurrCycCredit,
    decimal CurrCycDebit,
    string? AddrZip,
    string? GroupId);

public static class AccountValidator
{
    public const long MaxAcctId = 99_999_999_999L;

    public static decimal RoundMoney(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public static Dictionary<string, string[]> Validate(
        long? acctId,
        char activeStatus,
        decimal creditLimit,
        decimal cashCreditLimit,
        string? addrZip,
        string? groupId)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (acctId.HasValue && (acctId.Value <= 0 || acctId.Value > MaxAcctId))
        {
            errors["acctId"] = [$"acctId must be between 1 and {MaxAcctId}."];
        }

        var normalizedStatus = char.ToUpperInvariant(activeStatus);
        if (normalizedStatus is not ('Y' or 'N'))
        {
            errors["activeStatus"] = ["activeStatus must be 'Y' or 'N'."];
        }

        if (creditLimit < 0)
        {
            errors["creditLimit"] = ["creditLimit must be non-negative."];
        }

        if (cashCreditLimit < 0)
        {
            errors["cashCreditLimit"] = ["cashCreditLimit must be non-negative."];
        }

        if (addrZip is not null && addrZip.Trim().Length > 10)
        {
            errors["addrZip"] = ["addrZip must be at most 10 characters."];
        }

        if (groupId is not null && groupId.Trim().Length > 10)
        {
            errors["groupId"] = ["groupId must be at most 10 characters."];
        }

        return errors;
    }
}
