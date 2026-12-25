using CardDemo.Card.Api.Entities;
using CardDemo.Contracts.Events;

namespace CardDemo.Card.Api.Dtos;

public sealed record CardResponse(
    string CardNum,
    long AcctId,
    string EmbossedName,
    DateOnly ExpirationDate,
    char ActiveStatus)
{
    public static CardResponse FromEntity(Entities.Card c) => new(
        c.CardNum,
        c.AcctId,
        c.EmbossedName,
        c.ExpirationDate,
        c.ActiveStatus);

    public static CardUpserted ToUpsertedEvent(Entities.Card c) => new(
        CardNum: c.CardNum,
        AcctId: c.AcctId,
        EmbossedName: c.EmbossedName,
        ExpDate: c.ExpirationDate,
        Status: c.ActiveStatus);
}

public sealed record CardXrefResponse(
    string CardNum,
    long CustId,
    long AcctId)
{
    public static CardXrefResponse FromEntity(CardXref x) => new(
        x.CardNum,
        x.CustId,
        x.AcctId);

    public static CardXrefUpserted ToUpsertedEvent(CardXref x) => new(
        CardNum: x.CardNum,
        CustId: x.CustId,
        AcctId: x.AcctId);
}

public sealed record AccountProjectionResponse(
    long AcctId,
    char Status,
    string? GroupId)
{
    public static AccountProjectionResponse FromEntity(AccountProjection p) => new(
        p.AcctId,
        p.Status,
        p.GroupId);
}

public sealed record CreateCardRequest(
    string CardNum,
    long AcctId,
    short? CvvCd,
    string EmbossedName,
    DateOnly ExpirationDate,
    char ActiveStatus,
    long? CustId = null);

public sealed record UpdateCardRequest(
    string EmbossedName,
    DateOnly ExpirationDate,
    char ActiveStatus,
    short? CvvCd = null);

public sealed record UpsertCardXrefRequest(
    long CustId,
    long AcctId);

public static class CardValidator
{
    public const int CardNumLength = 16;
    public const long MaxAcctId = 99_999_999_999L;
    public const long MaxCustId = 999_999_999L;
    public const short MinCvvCd = 0;
    public const short MaxCvvCd = 999;
    public const int MaxEmbossedNameLength = 50;
    public const int MinExpiryYear = 1950;
    public const int MaxExpiryYear = 2099;

    public static Dictionary<string, string[]> ValidateCreate(CreateCardRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        ValidateCardNum(request.CardNum, errors);
        ValidateAcctId(request.AcctId, errors);
        if (!request.CvvCd.HasValue)
        {
            errors["cvvCd"] = ["cvvCd is required."];
        }
        else
        {
            ValidateCvv(request.CvvCd.Value, errors);
        }
        ValidateEmbossedName(request.EmbossedName, errors);
        ValidateExpirationDate(request.ExpirationDate, errors);
        ValidateActiveStatus(request.ActiveStatus, errors);

        if (request.CustId.HasValue)
        {
            ValidateCustId(request.CustId.Value, errors);
        }

        return errors;
    }

    public static Dictionary<string, string[]> ValidateUpdate(UpdateCardRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        ValidateEmbossedName(request.EmbossedName, errors);
        ValidateExpirationDate(request.ExpirationDate, errors);
        ValidateActiveStatus(request.ActiveStatus, errors);

        if (request.CvvCd.HasValue)
        {
            ValidateCvv(request.CvvCd.Value, errors);
        }

        return errors;
    }

    public static Dictionary<string, string[]> ValidateXref(string cardNum, UpsertCardXrefRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        ValidateCardNum(cardNum, errors);
        ValidateCustId(request.CustId, errors);
        ValidateAcctId(request.AcctId, errors);

        return errors;
    }

    public static bool IsValidCardNum(string? cardNum)
    {
        if (string.IsNullOrWhiteSpace(cardNum))
        {
            return false;
        }

        var trimmed = cardNum.Trim();
        if (trimmed.Length != CardNumLength)
        {
            return false;
        }

        var allZeros = true;
        foreach (var ch in trimmed)
        {
            if (!char.IsAsciiDigit(ch))
            {
                return false;
            }

            if (ch != '0')
            {
                allZeros = false;
            }
        }

        return !allZeros;
    }

    private static void ValidateCardNum(string? cardNum, Dictionary<string, string[]> errors)
    {
        if (!IsValidCardNum(cardNum))
        {
            errors["cardNum"] = ["Card number must be a non-zero 16 digit number."];
        }
    }

    private static void ValidateAcctId(long acctId, Dictionary<string, string[]> errors)
    {
        if (acctId <= 0 || acctId > MaxAcctId)
        {
            errors["acctId"] = [$"Account number must be a non-zero number between 1 and {MaxAcctId}."];
        }
    }

    private static void ValidateCustId(long custId, Dictionary<string, string[]> errors)
    {
        if (custId <= 0 || custId > MaxCustId)
        {
            errors["custId"] = [$"Customer ID must be between 1 and {MaxCustId}."];
        }
    }

    private static void ValidateCvv(short cvvCd, Dictionary<string, string[]> errors)
    {
        if (cvvCd < MinCvvCd || cvvCd > MaxCvvCd)
        {
            errors["cvvCd"] = [$"cvvCd must be between {MinCvvCd} and {MaxCvvCd}."];
        }
    }

    private static void ValidateEmbossedName(string? embossedName, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(embossedName))
        {
            errors["embossedName"] = ["Card name not provided."];
            return;
        }

        var trimmed = embossedName.Trim();
        if (trimmed.Length > MaxEmbossedNameLength)
        {
            errors["embossedName"] = [$"Card name must be at most {MaxEmbossedNameLength} characters."];
            return;
        }

        // Matches legacy COCRDUPC 1230-EDIT-NAME: only alphabets and spaces allowed.
        foreach (var ch in trimmed)
        {
            if (!char.IsAsciiLetter(ch) && ch != ' ')
            {
                errors["embossedName"] = ["Card name can only contain alphabets and spaces."];
                return;
            }
        }
    }

    private static void ValidateActiveStatus(char activeStatus, Dictionary<string, string[]> errors)
    {
        var normalized = char.ToUpperInvariant(activeStatus);
        if (normalized is not ('Y' or 'N'))
        {
            errors["activeStatus"] = ["Card Active Status must be Y or N."];
        }
    }

    private static void ValidateExpirationDate(DateOnly expirationDate, Dictionary<string, string[]> errors)
    {
        // Matches legacy COCRDUPC 1250-EDIT-EXPIRY-MON (1..12, enforced by DateOnly)
        // and 1260-EDIT-EXPIRY-YEAR (VALID-YEAR VALUES 1950 THRU 2099).
        if (expirationDate.Year < MinExpiryYear || expirationDate.Year > MaxExpiryYear)
        {
            errors["expirationDate"] = [$"Invalid card expiry year; must be between {MinExpiryYear} and {MaxExpiryYear}."];
        }
    }
}
