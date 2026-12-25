namespace CardDemo.Contracts.Events;

[EventType("transaction.posted")]
public sealed record TransactionPosted(
    string TranId,
    string TypeCd,
    int CatCd,
    decimal Amt,
    string CardNum,
    long AcctId,
    long? MerchantId,
    string? MerchantName,
    string? MerchantCity,
    string? MerchantZip,
    DateTimeOffset OrigTs) : EventBase;
