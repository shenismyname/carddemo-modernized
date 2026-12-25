using CardDemo.Contracts.Events;
using CardDemo.Payment.Api.Entities;

namespace CardDemo.Payment.Api.Dtos;

public sealed record CreatePaymentRequest(long AcctId);

public sealed record PaymentResponse(
    Guid PaymentId,
    long AcctId,
    decimal Amount,
    string TranId,
    DateTimeOffset PaidTs)
{
    public static PaymentResponse FromEntity(Entities.Payment entity) =>
        new(
            entity.PaymentId,
            entity.AcctId,
            entity.Amount,
            entity.TranId.Trim(),
            entity.PaidTs);

    public static PaymentBillPaid ToBillPaidEvent(Entities.Payment entity) =>
        new(
            entity.AcctId,
            entity.Amount,
            entity.TranId.Trim(),
            entity.PaidTs);
}

public sealed record AccountBalanceResponse(
    long AcctId,
    char Status,
    decimal CurrBal)
{
    public static AccountBalanceResponse FromEntity(AccountProjection entity) =>
        new(entity.AcctId, entity.Status, entity.CurrBal);
}

public static class PaymentValidator
{
    public const long MaxAccountId = 99_999_999_999L;

    public static decimal RoundMoney(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static Dictionary<string, string[]> ValidateCreate(CreatePaymentRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (request.AcctId <= 0 || request.AcctId > MaxAccountId)
        {
            errors["acctId"] = ["Account ID must be a positive 11-digit number."];
        }

        return errors;
    }
}
