using CardDemo.Reporting.Api.Entities;

namespace CardDemo.Reporting.Api.Dtos;

public sealed record TransactionReportItemDto(
    string TranId,
    string TypeCd,
    int CatCd,
    decimal Amt,
    string? CardNum,
    long AcctId,
    long? CustId,
    string? CustomerName,
    string? EmbossedName,
    char? AccountStatus,
    string? AccountGroupId,
    long? MerchantId,
    string? MerchantName,
    string? MerchantCity,
    string? MerchantZip,
    DateTimeOffset OrigTs,
    string EventSource)
{
    public static TransactionReportItemDto FromEntity(
        FactTransaction fact,
        DimAccount? account,
        DimCard? card,
        DimCustomer? customer)
    {
        var customerName = customer is null
            ? null
            : string.Join(' ', new[] { customer.FirstName, customer.MiddleName, customer.LastName }
                .Where(s => !string.IsNullOrWhiteSpace(s)));

        return new TransactionReportItemDto(
            fact.TranId.Trim(),
            fact.TypeCd.Trim(),
            fact.CatCd,
            fact.Amt,
            fact.CardNum?.Trim(),
            fact.AcctId,
            fact.CustId ?? card?.CustId,
            customerName,
            card?.EmbossedName,
            account?.ActiveStatus,
            account?.GroupId,
            fact.MerchantId,
            fact.MerchantName,
            fact.MerchantCity,
            fact.MerchantZip,
            fact.OrigTs,
            fact.EventSource);
    }
}

public sealed record TransactionReportGroupDto(
    string GroupKey,
    string GroupLabel,
    int TransactionCount,
    decimal TotalAmount);

public sealed record TransactionReportResponse(
    string ReportType,
    DateTimeOffset? From,
    DateTimeOffset? To,
    int Page,
    int PageSize,
    int TotalCount,
    decimal TotalAmount,
    IReadOnlyList<TransactionReportGroupDto> Groups,
    IReadOnlyList<TransactionReportItemDto> Items);

public sealed record StatementResponse(
    Guid StatementId,
    long AcctId,
    string Period,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal OpeningBal,
    decimal ClosingBal,
    decimal TotalDebits,
    decimal TotalCredits,
    int TranCount,
    string? StatementUrl,
    DateTimeOffset GeneratedAt,
    char? AccountStatus,
    string? AccountGroupId)
{
    public static StatementResponse FromEntity(Statement entity, DimAccount? account = null) =>
        new(
            entity.StatementId,
            entity.AcctId,
            entity.Period.Trim(),
            entity.PeriodStart,
            entity.PeriodEnd,
            entity.OpeningBal,
            entity.ClosingBal,
            entity.TotalDebits,
            entity.TotalCredits,
            entity.TranCount,
            entity.StatementUrl,
            entity.GeneratedAt,
            account?.ActiveStatus,
            account?.GroupId);
}
