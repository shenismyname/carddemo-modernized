using CardDemo.Account.Api.Entities;
using CardDemo.Contracts.Events;

namespace CardDemo.Account.Api.Dtos;

public static class SsnMasker
{
    public static string? Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return raw.Trim().Replace("-", string.Empty, StringComparison.Ordinal);
    }

    public static string? Mask(string? ssn)
    {
        var normalized = Normalize(ssn);
        if (string.IsNullOrEmpty(normalized))
        {
            return null;
        }

        if (normalized.Length < 4)
        {
            return new string('*', normalized.Length);
        }

        return $"***-**-{normalized[^4..]}";
    }
}

public sealed record CustomerResponse(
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
    string? Phone1,
    string? Phone2,
    string? SsnMasked,
    string? GovtId,
    DateOnly? Dob,
    string? EftAccountId,
    char? PriCardHolderInd,
    int? FicoScore)
{
    public static CustomerResponse FromEntity(Customer c) => new(
        c.CustId,
        c.FirstName,
        c.MiddleName,
        c.LastName,
        c.AddrLine1,
        c.AddrLine2,
        c.AddrLine3,
        c.StateCd,
        c.CountryCd,
        c.Zip,
        c.Phone1,
        c.Phone2,
        SsnMasker.Mask(c.Ssn),
        c.GovtId,
        c.Dob,
        c.EftAccountId,
        c.PriCardHolderInd,
        c.FicoScore);

    public static AccountCustomerUpserted ToUpsertedEvent(Customer c) => new(
        CustId: c.CustId,
        FirstName: c.FirstName,
        MiddleName: c.MiddleName,
        LastName: c.LastName,
        AddrLine1: c.AddrLine1,
        AddrLine2: c.AddrLine2,
        AddrLine3: c.AddrLine3,
        StateCd: c.StateCd,
        CountryCd: c.CountryCd,
        Zip: c.Zip,
        SsnMasked: SsnMasker.Mask(c.Ssn),
        FicoScore: c.FicoScore);
}

public sealed record CreateCustomerRequest(
    long? CustId,
    string FirstName,
    string? MiddleName,
    string LastName,
    string? AddrLine1,
    string? AddrLine2,
    string? AddrLine3,
    string? StateCd,
    string? CountryCd,
    string? Zip,
    string? Phone1,
    string? Phone2,
    string? Ssn,
    string? GovtId,
    DateOnly? Dob,
    string? EftAccountId,
    char? PriCardHolderInd,
    int? FicoScore);

public sealed record UpdateCustomerRequest(
    string FirstName,
    string? MiddleName,
    string LastName,
    string? AddrLine1,
    string? AddrLine2,
    string? AddrLine3,
    string? StateCd,
    string? CountryCd,
    string? Zip,
    string? Phone1,
    string? Phone2,
    string? Ssn,
    string? GovtId,
    DateOnly? Dob,
    string? EftAccountId,
    char? PriCardHolderInd,
    int? FicoScore);

public static class CustomerValidator
{
    public const long MaxCustId = 999_999_999L;

    public static Dictionary<string, string[]> Validate(
        long? custId,
        string? firstName,
        string? middleName,
        string? lastName,
        string? addrLine1,
        string? addrLine2,
        string? addrLine3,
        string? stateCd,
        string? countryCd,
        string? zip,
        string? phone1,
        string? phone2,
        string? ssn,
        string? govtId,
        string? eftAccountId,
        char? priCardHolderInd,
        int? ficoScore)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (custId.HasValue && (custId.Value <= 0 || custId.Value > MaxCustId))
        {
            errors["custId"] = [$"custId must be between 1 and {MaxCustId}."];
        }

        if (string.IsNullOrWhiteSpace(firstName))
        {
            errors["firstName"] = ["firstName is required."];
        }
        else if (firstName.Trim().Length > 25)
        {
            errors["firstName"] = ["firstName must be at most 25 characters."];
        }

        if (middleName is not null && middleName.Trim().Length > 25)
        {
            errors["middleName"] = ["middleName must be at most 25 characters."];
        }

        if (string.IsNullOrWhiteSpace(lastName))
        {
            errors["lastName"] = ["lastName is required."];
        }
        else if (lastName.Trim().Length > 25)
        {
            errors["lastName"] = ["lastName must be at most 25 characters."];
        }

        ValidateMaxLength(errors, "addrLine1", addrLine1, 50);
        ValidateMaxLength(errors, "addrLine2", addrLine2, 50);
        ValidateMaxLength(errors, "addrLine3", addrLine3, 50);
        ValidateMaxLength(errors, "stateCd", stateCd, 2);
        ValidateMaxLength(errors, "countryCd", countryCd, 3);
        ValidateMaxLength(errors, "zip", zip, 10);
        ValidateMaxLength(errors, "phone1", phone1, 15);
        ValidateMaxLength(errors, "phone2", phone2, 15);
        ValidateMaxLength(errors, "govtId", govtId, 20);
        ValidateMaxLength(errors, "eftAccountId", eftAccountId, 10);

        var normalizedSsn = SsnMasker.Normalize(ssn);
        if (normalizedSsn is not null)
        {
            if (normalizedSsn.Length != 9 || !normalizedSsn.All(char.IsAsciiDigit))
            {
                errors["ssn"] = ["ssn must be 9 numeric digits."];
            }
            else
            {
                var part1 = int.Parse(normalizedSsn[..3]);
                if (part1 == 0 || part1 == 666 || part1 >= 900)
                {
                    errors["ssn"] = ["ssn first 3 digits cannot be 000, 666, or 900-999."];
                }
            }
        }

        if (priCardHolderInd.HasValue)
        {
            var upper = char.ToUpperInvariant(priCardHolderInd.Value);
            if (upper is not ('Y' or 'N'))
            {
                errors["priCardHolderInd"] = ["priCardHolderInd must be 'Y' or 'N'."];
            }
        }

        if (ficoScore.HasValue && (ficoScore.Value < 300 || ficoScore.Value > 850))
        {
            errors["ficoScore"] = ["ficoScore must be between 300 and 850."];
        }

        return errors;
    }

    private static void ValidateMaxLength(
        Dictionary<string, string[]> errors,
        string field,
        string? value,
        int maxLength)
    {
        if (value is not null && value.Trim().Length > maxLength)
        {
            errors[field] = [$"{field} must be at most {maxLength} characters."];
        }
    }
}
