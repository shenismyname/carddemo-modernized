using CardDemo.Contracts.Events;
using CardDemo.Transaction.Api.Entities;

namespace CardDemo.Transaction.Api.Dtos;

public sealed record TransactionResponse(
    string TranId,
    string TypeCd,
    int CatCd,
    string? Source,
    string? Description,
    decimal Amt,
    long? MerchantId,
    string? MerchantName,
    string? MerchantCity,
    string? MerchantZip,
    string CardNum,
    long? AcctId,
    DateTimeOffset OrigTs,
    DateTimeOffset ProcTs,
    string? TypeDescription = null,
    string? CategoryDescription = null)
{
    public static TransactionResponse FromEntity(
        Entities.Transaction entity,
        long? acctId = null,
        string? typeDescription = null,
        string? categoryDescription = null) =>
        new(
            entity.TranId.Trim(),
            entity.TypeCd.Trim(),
            entity.CatCd,
            entity.Source,
            entity.Description,
            entity.Amt,
            entity.MerchantId,
            entity.MerchantName,
            entity.MerchantCity,
            entity.MerchantZip,
            entity.CardNum.Trim(),
            acctId,
            entity.OrigTs,
            entity.ProcTs,
            typeDescription,
            categoryDescription);

    public static TransactionPosted ToPostedEvent(Entities.Transaction entity, long acctId) =>
        new(
            entity.TranId.Trim(),
            entity.TypeCd.Trim(),
            entity.CatCd,
            entity.Amt,
            entity.CardNum.Trim(),
            acctId,
            entity.MerchantId,
            entity.MerchantName,
            entity.MerchantCity,
            entity.MerchantZip,
            entity.OrigTs);
}

public sealed record CreateTransactionRequest(
    string? TranId,
    string? CardNum,
    long? AcctId,
    string TypeCd,
    int CatCd,
    string Source,
    string Description,
    decimal? Amt,
    long? MerchantId,
    string? MerchantName,
    string? MerchantCity,
    string? MerchantZip,
    DateTimeOffset? OrigTs,
    DateTimeOffset? ProcTs);

public sealed record TranCatBalResponse(
    long AcctId,
    string TypeCd,
    int CatCd,
    decimal Balance)
{
    public static TranCatBalResponse FromEntity(TranCatBal entity) =>
        new(entity.AcctId, entity.TypeCd.Trim(), entity.CatCd, entity.Balance);
}

public sealed record TranTypeResponse(
    string TypeCd,
    string Description)
{
    public static TranTypeResponse FromEntity(TranType entity) =>
        new(entity.TypeCd.Trim(), entity.Description);
}

public sealed record UpsertTranTypeRequest(string Description);

public sealed record TranCategoryResponse(
    string TypeCd,
    int CatCd,
    string Description)
{
    public static TranCategoryResponse FromEntity(TranCategory entity) =>
        new(entity.TypeCd.Trim(), entity.CatCd, entity.Description);
}

public sealed record UpsertTranCategoryRequest(string Description);

public static class TransactionValidator
{
    public const decimal MaxAmount = 999_999_999.99m;
    public const decimal MinAmount = -999_999_999.99m;

    private static readonly HashSet<string> ReservedTranIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "types",
        "categories",
        "category-balances"
    };

    public static decimal RoundMoney(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static string NormalizeTypeCd(string typeCd) =>
        typeCd.Trim().ToUpperInvariant();

    public static Dictionary<string, string[]> ValidateCreate(CreateTransactionRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (!string.IsNullOrWhiteSpace(request.TranId))
        {
            var trimmedTranId = request.TranId.Trim();
            if (trimmedTranId.Length > 16 || !trimmedTranId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            {
                errors["tranId"] = ["Transaction ID must be at most 16 characters and contain only ASCII letters, digits, hyphens, or underscores."];
            }
            else if (ReservedTranIds.Contains(trimmedTranId))
            {
                errors["tranId"] = [$"Transaction ID '{trimmedTranId}' is reserved."];
            }
        }

        var hasCard = !string.IsNullOrWhiteSpace(request.CardNum);
        var hasAcct = request.AcctId.HasValue;
        if (!hasCard && !hasAcct)
        {
            errors["cardNum"] = ["Either cardNum or acctId must be provided."];
        }

        if (hasCard)
        {
            var trimmedCard = request.CardNum!.Trim();
            if (trimmedCard.Length > 16 || !trimmedCard.All(char.IsAsciiDigit))
            {
                errors["cardNum"] = ["Card number must be numeric and at most 16 digits."];
            }
        }

        if (hasAcct && (request.AcctId!.Value <= 0 || request.AcctId.Value > 99_999_999_999L))
        {
            errors["acctId"] = ["Account ID must be a positive 11-digit number."];
        }

        if (string.IsNullOrWhiteSpace(request.TypeCd) || request.TypeCd.Trim().Length != 2)
        {
            errors["typeCd"] = ["Transaction type code must be exactly 2 characters."];
        }

        if (request.CatCd is < 1 or > 9999)
        {
            errors["catCd"] = ["Transaction category code must be between 1 and 9999."];
        }

        if (string.IsNullOrWhiteSpace(request.Source) || request.Source.Trim().Length > 10)
        {
            errors["source"] = ["Transaction source is required and must be at most 10 characters."];
        }

        if (string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length > 100)
        {
            errors["description"] = ["Transaction description is required and must be at most 100 characters."];
        }

        if (!request.Amt.HasValue)
        {
            errors["amt"] = ["Transaction amount is required."];
        }
        else if (request.Amt.Value < MinAmount || request.Amt.Value > MaxAmount)
        {
            errors["amt"] = [$"Transaction amount must be between {MinAmount:F2} and {MaxAmount:F2}."];
        }

        if (request.MerchantId.HasValue && (request.MerchantId.Value < 0 || request.MerchantId.Value > 999_999_999L))
        {
            errors["merchantId"] = ["Merchant ID must be between 0 and 999999999."];
        }

        if (request.MerchantName?.Trim().Length > 50)
        {
            errors["merchantName"] = ["Merchant name must be at most 50 characters."];
        }

        if (request.MerchantCity?.Trim().Length > 50)
        {
            errors["merchantCity"] = ["Merchant city must be at most 50 characters."];
        }

        if (request.MerchantZip?.Trim().Length > 10)
        {
            errors["merchantZip"] = ["Merchant ZIP must be at most 10 characters."];
        }

        return errors;
    }

    public static Dictionary<string, string[]> ValidateType(string typeCd, string description)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(typeCd) || typeCd.Trim().Length != 2)
        {
            errors["typeCd"] = ["Transaction type code must be exactly 2 characters."];
        }

        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length > 50)
        {
            errors["description"] = ["Description is required and must be at most 50 characters."];
        }

        return errors;
    }

    public static Dictionary<string, string[]> ValidateCategory(string typeCd, int catCd, string description)
    {
        var errors = ValidateType(typeCd, description);

        if (catCd is < 1 or > 9999)
        {
            errors["catCd"] = ["Transaction category code must be between 1 and 9999."];
        }

        return errors;
    }
}
