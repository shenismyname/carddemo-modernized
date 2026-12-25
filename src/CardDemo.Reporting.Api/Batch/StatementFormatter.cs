using System.Globalization;
using System.Net;
using System.Text;
using CardDemo.Reporting.Api.Entities;

namespace CardDemo.Reporting.Api.Batch;

public static class StatementFormatter
{
    private static readonly string Separator80 = new('-', 80);

    public static (string PlainText, string Html) Format(
        DimAccount account,
        DimCustomer? customer,
        IReadOnlyList<FactTransaction> orderedTransactions)
    {
        var customerName = FormatCustomerName(customer);
        var addr1 = customer?.AddrLine1?.Trim() ?? string.Empty;
        var addr2 = customer?.AddrLine2?.Trim() ?? string.Empty;
        var addr3 = FormatAddressLine3(customer);
        var fico = customer?.FicoScore?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        var totalExp = Math.Round(orderedTransactions.Sum(t => t.Amt), 2, MidpointRounding.AwayFromZero);

        var plainText = BuildPlainText(account, customerName, addr1, addr2, addr3, fico, orderedTransactions, totalExp);
        var html = BuildHtml(account, customerName, addr1, addr2, addr3, fico, orderedTransactions, totalExp);

        return (plainText, html);
    }

    private static string BuildPlainText(
        DimAccount account,
        string customerName,
        string addr1,
        string addr2,
        string addr3,
        string fico,
        IReadOnlyList<FactTransaction> transactions,
        decimal totalExp)
    {
        var sb = new StringBuilder();
        sb.AppendLine("*******************************START OF STATEMENT*******************************");
        sb.AppendLine(PadOrTruncate(customerName, 80));
        sb.AppendLine(PadOrTruncate(addr1, 80));
        sb.AppendLine(PadOrTruncate(addr2, 80));
        sb.AppendLine(PadOrTruncate(addr3, 80));
        sb.AppendLine(Separator80);
        sb.AppendLine("                                 Basic Details                                  ");
        sb.AppendLine(Separator80);
        sb.AppendLine(PadOrTruncate($"Account ID         :{account.AcctId}", 80));
        sb.AppendLine(PadOrTruncate($"Current Balance    :{FormatCobolAmount(account.CurrBal)}", 80));
        sb.AppendLine(PadOrTruncate($"FICO Score         :{fico}", 80));
        sb.AppendLine(Separator80);
        sb.AppendLine("                              TRANSACTION SUMMARY                               ");
        sb.AppendLine(Separator80);
        sb.AppendLine("Tran ID         Tran Details                                         Tran Amount");
        sb.AppendLine(Separator80);

        foreach (var tx in transactions)
        {
            var tranId = PadOrTruncate(tx.TranId.Trim(), 16);
            var details = PadOrTruncate(FormatTranDetails(tx), 49);
            var amt = FormatCobolAmount(tx.Amt).PadLeft(13);
            sb.AppendLine($"{tranId} {details}${amt}");
        }

        sb.AppendLine(Separator80);
        sb.AppendLine($"Total EXP:{new string(' ', 56)}${FormatCobolAmount(totalExp).PadLeft(13)}");
        sb.AppendLine("********************************END OF STATEMENT********************************");
        return sb.ToString();
    }

    private static string BuildHtml(
        DimAccount account,
        string customerName,
        string addr1,
        string addr2,
        string addr3,
        string fico,
        IReadOnlyList<FactTransaction> transactions,
        decimal totalExp)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"en\">");
        sb.AppendLine("<head><meta charset=\"utf-8\"><title>HTML Table Layout</title></head>");
        sb.AppendLine("<body style=\"margin:0px;\">");
        sb.AppendLine("<table align=\"center\" frame=\"box\" style=\"width:70%; font:12px Segoe UI,sans-serif;\">");
        sb.AppendLine($"<tr><td colspan=\"3\" style=\"padding:0px 5px;background-color:#1d1d96b3;\"><h3>Statement for Account Number: {account.AcctId}</h3></td></tr>");
        sb.AppendLine("<tr><td colspan=\"3\" style=\"padding:0px 5px;background-color:#FFAF33;\"><p style=\"font-size:16px\">Bank of XYZ</p><p>410 Terry Ave N</p><p>Seattle WA 99999</p></td></tr>");
        sb.AppendLine($"<tr><td colspan=\"3\" style=\"padding:0px 5px;background-color:#f2f2f2;\"><p style=\"font-size:16px\">{Encode(customerName)}</p><p>{Encode(addr1)}</p><p>{Encode(addr2)}</p><p>{Encode(addr3)}</p></td></tr>");
        sb.AppendLine("<tr><td colspan=\"3\" style=\"padding:0px 5px;background-color:#33FFD1; text-align:center;\"><p style=\"font-size:16px\">Basic Details</p></td></tr>");
        sb.AppendLine($"<tr><td colspan=\"3\" style=\"padding:0px 5px;background-color:#f2f2f2;\"><p>Account ID         : {account.AcctId}</p><p>Current Balance    : {FormatCobolAmount(account.CurrBal)}</p><p>FICO Score         : {Encode(fico)}</p></td></tr>");
        sb.AppendLine("<tr><td colspan=\"3\" style=\"padding:0px 5px;background-color:#33FFD1; text-align:center;\"><p style=\"font-size:16px\">Transaction Summary</p></td></tr>");
        sb.AppendLine("<tr><td style=\"width:25%; padding:0px 5px; background-color:#33FF5E; text-align:left;\"><p style=\"font-size:16px\">Tran ID</p></td><td style=\"width:55%; padding:0px 5px; background-color:#33FF5E; text-align:left;\"><p style=\"font-size:16px\">Tran Details</p></td><td style=\"width:20%; padding:0px 5px; background-color:#33FF5E; text-align:right;\"><p style=\"font-size:16px\">Amount</p></td></tr>");

        foreach (var tx in transactions)
        {
            sb.AppendLine(
                $"<tr><td style=\"width:25%; padding:0px 5px; background-color:#f2f2f2; text-align:left;\"><p>{Encode(tx.TranId.Trim())}</p></td>" +
                $"<td style=\"width:55%; padding:0px 5px; background-color:#f2f2f2; text-align:left;\"><p>{Encode(FormatTranDetails(tx))}</p></td>" +
                $"<td style=\"width:20%; padding:0px 5px; background-color:#f2f2f2; text-align:right;\"><p>{FormatCobolAmount(tx.Amt)}</p></td></tr>");
        }

        sb.AppendLine($"<tr><td colspan=\"2\" style=\"padding:0px 5px; background-color:#f2f2f2; text-align:left;\"><p>Total EXP:</p></td><td style=\"padding:0px 5px; background-color:#f2f2f2; text-align:right;\"><p>${FormatCobolAmount(totalExp)}</p></td></tr>");
        sb.AppendLine("<tr><td colspan=\"3\" style=\"padding:0px 5px;background-color:#1d1d96b3;\"><h3>End of Statement</h3></td></tr>");
        sb.AppendLine("</table>");
        sb.AppendLine("</body>");
        sb.AppendLine("</html>");
        return sb.ToString();
    }

    private static string FormatCustomerName(DimCustomer? customer) =>
        customer is null
            ? string.Empty
            : string.Join(' ', new[] { customer.FirstName, customer.MiddleName, customer.LastName }
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s!.Trim()));

    private static string FormatAddressLine3(DimCustomer? customer) =>
        customer is null
            ? string.Empty
            : string.Join(' ', new[] { customer.AddrLine3, customer.StateCd, customer.CountryCd, customer.Zip }
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s!.Trim()));

    private static string FormatTranDetails(FactTransaction tx)
    {
        var merchant = tx.MerchantName?.Trim();
        var city = tx.MerchantCity?.Trim();
        if (!string.IsNullOrWhiteSpace(merchant))
        {
            return string.IsNullOrWhiteSpace(city) ? merchant : $"{merchant} ({city})";
        }

        return $"{tx.EventSource} {tx.TypeCd.Trim()}/{tx.CatCd}";
    }

    private static string FormatCobolAmount(decimal amount)
    {
        var formatted = Math.Abs(amount).ToString("0.00", CultureInfo.InvariantCulture);
        return amount < 0 ? $"{formatted}-" : $"{formatted} ";
    }

    private static string PadOrTruncate(string value, int width) =>
        value.Length >= width ? value[..width] : value.PadRight(width);

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}
