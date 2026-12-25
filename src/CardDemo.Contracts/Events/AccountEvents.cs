namespace CardDemo.Contracts.Events;

[EventType("account.customer.upserted")]
public sealed record AccountCustomerUpserted(
    long CustId,
    string FirstName,
    string? MiddleName,
    string LastName,
    string? AddrLine1,
    string? AddrLine2,
    string? AddrLine3,
    string? StateCd,
    string? CountryCd,
    string? Zip,
    string? SsnMasked,
    int? FicoScore) : EventBase;

[EventType("account.account.upserted")]
public sealed record AccountUpserted(
    long AcctId,
    char Status,
    decimal CurrBal,
    decimal CreditLimit,
    string? GroupId,
    string? LastPaymentTranId = null) : EventBase;
