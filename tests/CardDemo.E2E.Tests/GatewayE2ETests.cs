using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace CardDemo.E2E.Tests;

[Trait("Category", "E2E")]
public sealed class GatewayE2ETests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [E2EFact]
    public async Task AllServices_ReportHealthy()
    {
        var config = E2EConfiguration.FromEnvironment();
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

        var uris = config.CheckServicePorts
            ? config.ServiceHealthUris
            : [new Uri(config.GatewayUri, "health")];

        foreach (var uri in uris)
        {
            using var response = await http.GetAsync(uri);
            Assert.True(
                response.StatusCode == HttpStatusCode.OK,
                $"Expected 200 OK from {uri}, got {(int)response.StatusCode} ({response.StatusCode}).");
        }
    }

    [E2EFact]
    public async Task FullEventDrivenLifecycle_ThroughGateway_PropagatesAcrossAllServices()
    {
        var config = E2EConfiguration.FromEnvironment();
        using var http = new HttpClient
        {
            BaseAddress = config.GatewayUri,
            Timeout = TimeSpan.FromSeconds(15)
        };

        // 1. Authenticate via Gateway -> Identity API
        var loginResponse = await http.PostAsJsonAsync(
            "/api/auth/login",
            new { userId = config.UserId, password = config.Password },
            JsonOptions);
        await EnsureStatusAsync(loginResponse, HttpStatusCode.OK, "POST /api/auth/login");

        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions);
        Assert.NotNull(auth);
        Assert.False(string.IsNullOrWhiteSpace(auth.AccessToken));

        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        var meResponse = await http.GetAsync("/api/auth/me");
        await EnsureStatusAsync(meResponse, HttpStatusCode.OK, "GET /api/auth/me");

        // 2. Create customer via Gateway -> Account API
        var createCustomerResponse = await http.PostAsJsonAsync(
            "/api/customers",
            new
            {
                firstName = "Alice",
                lastName = "EndToEnd",
                stateCd = "CA",
                countryCd = "USA",
                zip = "94105",
                priCardHolderInd = "Y",
                ficoScore = 760
            },
            JsonOptions);
        await EnsureStatusAsync(createCustomerResponse, HttpStatusCode.Created, "POST /api/customers");

        var customer = await createCustomerResponse.Content.ReadFromJsonAsync<CustomerResponseDto>(JsonOptions);
        Assert.NotNull(customer);
        Assert.True(customer.CustId > 0);

        // 3. Create account via Gateway -> Account API (emits account.account.upserted)
        const string groupId = "E2EGRP";
        var createAccountResponse = await http.PostAsJsonAsync(
            "/api/accounts",
            new
            {
                activeStatus = "Y",
                currBal = 0.00m,
                creditLimit = 5000.00m,
                cashCreditLimit = 1000.00m,
                openDate = "2026-01-01",
                expirationDate = "2030-12-31",
                currCycCredit = 0.00m,
                currCycDebit = 0.00m,
                addrZip = "94105",
                groupId
            },
            JsonOptions);
        await EnsureStatusAsync(createAccountResponse, HttpStatusCode.Created, "POST /api/accounts");

        var account = await createAccountResponse.Content.ReadFromJsonAsync<AccountResponseDto>(JsonOptions);
        Assert.NotNull(account);
        Assert.True(account.AcctId > 0);
        Assert.Equal(0.00m, account.CurrBal);

        // 4. Create card + xref via Gateway -> Card API (emits card.card.upserted & card.xref.upserted)
        var cardNum = GenerateUniqueCardNumber();
        var createCardResponse = await http.PostAsJsonAsync(
            "/api/cards",
            new
            {
                cardNum,
                acctId = account.AcctId,
                cvvCd = 321,
                embossedName = "ALICE ENDTOEND",
                expirationDate = "2030-12-31",
                activeStatus = "Y"
            },
            JsonOptions);
        await EnsureStatusAsync(createCardResponse, HttpStatusCode.Created, "POST /api/cards");

        var card = await createCardResponse.Content.ReadFromJsonAsync<CardResponseDto>(JsonOptions);
        Assert.NotNull(card);
        Assert.Equal(cardNum, card.CardNum);
        Assert.Equal(account.AcctId, card.AcctId);

        var xrefResponse = await http.PutAsJsonAsync(
            $"/api/cards/{cardNum}/xref",
            new { custId = customer.CustId, acctId = account.AcctId },
            JsonOptions);
        await EnsureStatusAsync(xrefResponse, HttpStatusCode.OK, $"PUT /api/cards/{cardNum}/xref");

        var xref = await xrefResponse.Content.ReadFromJsonAsync<CardXrefResponseDto>(JsonOptions);
        Assert.NotNull(xref);
        Assert.Equal(cardNum, xref.CardNum);
        Assert.Equal(customer.CustId, xref.CustId);
        Assert.Equal(account.AcctId, xref.AcctId);

        // 5. Poll until Card API's account_projection reflects the newly created account
        var accountProjection = await E2EPolling.WaitUntilAsync(
            async ct =>
            {
                using var response = await http.GetAsync($"/api/cards/accounts/{account.AcctId}/projection", ct);
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return PollResult<AccountProjectionResponseDto>.Pending("404 NotFound");
                }

                await EnsureStatusAsync(response, HttpStatusCode.OK, "GET account projection");
                var dto = await response.Content.ReadFromJsonAsync<AccountProjectionResponseDto>(JsonOptions, ct);
                if (dto is not null && dto.AcctId == account.AcctId && dto.Status == "Y" && dto.GroupId == groupId)
                {
                    return PollResult<AccountProjectionResponseDto>.Ready(dto);
                }

                return PollResult<AccountProjectionResponseDto>.Pending($"status={dto?.Status}, groupId={dto?.GroupId}");
            },
            config.PollTimeout,
            config.PollInterval,
            $"account_projection for account {account.AcctId}");

        Assert.Equal(account.AcctId, accountProjection.AcctId);

        // 6. Post transaction once Transaction API's card_projection has synced (bounded retry on 400 projection-missing)
        const decimal purchaseAmount = 125.50m;
        var postedTransaction = await E2EPolling.WaitUntilAsync(
            async ct =>
            {
                using var response = await http.PostAsJsonAsync(
                    "/api/transactions",
                    new
                    {
                        cardNum,
                        acctId = account.AcctId,
                        typeCd = "01",
                        catCd = 1,
                        source = "E2E",
                        description = "E2E lifecycle purchase",
                        amt = purchaseAmount,
                        merchantId = 1001L,
                        merchantName = "E2E MERCHANT",
                        merchantCity = "SINGAPORE",
                        merchantZip = "018956"
                    },
                    JsonOptions,
                    ct);

                if (response.StatusCode == HttpStatusCode.BadRequest)
                {
                    var body = await response.Content.ReadAsStringAsync(ct);
                    if (body.Contains("card projection", StringComparison.OrdinalIgnoreCase))
                    {
                        return PollResult<TransactionResponseDto>.Pending("card_projection not yet synced");
                    }

                    throw new Xunit.Sdk.XunitException($"Unexpected 400 from POST /api/transactions: {body}");
                }

                await EnsureStatusAsync(response, HttpStatusCode.Created, "POST /api/transactions");
                var dto = await response.Content.ReadFromJsonAsync<TransactionResponseDto>(JsonOptions, ct);
                Assert.NotNull(dto);
                return PollResult<TransactionResponseDto>.Ready(dto);
            },
            config.PollTimeout,
            config.PollInterval,
            $"card_projection sync and POST /api/transactions for card {cardNum}");

        Assert.False(string.IsNullOrWhiteSpace(postedTransaction.TranId));
        Assert.Equal(purchaseAmount, postedTransaction.Amt);
        Assert.Equal(account.AcctId, postedTransaction.AcctId);

        // 7. Poll Account API until transaction.posted updates curr_bal and curr_cyc_credit
        var updatedAccount = await E2EPolling.WaitUntilAsync(
            async ct =>
            {
                using var response = await http.GetAsync($"/api/accounts/{account.AcctId}", ct);
                await EnsureStatusAsync(response, HttpStatusCode.OK, "GET /api/accounts/{id}");
                var dto = await response.Content.ReadFromJsonAsync<AccountResponseDto>(JsonOptions, ct);
                if (dto is not null && dto.CurrBal == purchaseAmount && dto.CurrCycCredit == purchaseAmount)
                {
                    return PollResult<AccountResponseDto>.Ready(dto);
                }

                return PollResult<AccountResponseDto>.Pending(
                    $"currBal={dto?.CurrBal}, currCycCredit={dto?.CurrCycCredit}");
            },
            config.PollTimeout,
            config.PollInterval,
            $"Account {account.AcctId} balance update after transaction {postedTransaction.TranId}");

        Assert.Equal(purchaseAmount, updatedAccount.CurrBal);
        Assert.Equal(purchaseAmount, updatedAccount.CurrCycCredit);

        // 8. Submit bill payment via Payment API once its account_projection reflects the positive balance
        var payment = await E2EPolling.WaitUntilAsync(
            async ct =>
            {
                using var response = await http.PostAsJsonAsync(
                    "/api/payments",
                    new { acctId = account.AcctId },
                    JsonOptions,
                    ct);

                if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
                {
                    var body = await response.Content.ReadAsStringAsync(ct);
                    return PollResult<PaymentResponseDto>.Pending($"{(int)response.StatusCode}: {body}");
                }

                await EnsureStatusAsync(response, HttpStatusCode.Created, "POST /api/payments");
                var dto = await response.Content.ReadFromJsonAsync<PaymentResponseDto>(JsonOptions, ct);
                Assert.NotNull(dto);
                return PollResult<PaymentResponseDto>.Ready(dto);
            },
            config.PollTimeout,
            config.PollInterval,
            $"Payment account_projection sync and POST /api/payments for account {account.AcctId}");

        Assert.Equal(account.AcctId, payment.AcctId);
        Assert.Equal(purchaseAmount, payment.Amount);
        Assert.False(string.IsNullOrWhiteSpace(payment.TranId));

        // 9. Poll Account API until payment.billpaid reduces curr_bal to 0.00
        var paidAccount = await E2EPolling.WaitUntilAsync(
            async ct =>
            {
                using var response = await http.GetAsync($"/api/accounts/{account.AcctId}", ct);
                await EnsureStatusAsync(response, HttpStatusCode.OK, "GET /api/accounts/{id}");
                var dto = await response.Content.ReadFromJsonAsync<AccountResponseDto>(JsonOptions, ct);
                if (dto is not null && dto.CurrBal == 0.00m)
                {
                    return PollResult<AccountResponseDto>.Ready(dto);
                }

                return PollResult<AccountResponseDto>.Pending($"currBal={dto?.CurrBal}");
            },
            config.PollTimeout,
            config.PollInterval,
            $"Account {account.AcctId} balance reduction after payment {payment.PaymentId}");

        Assert.Equal(0.00m, paidAccount.CurrBal);

        // 10. Poll Payment API until payment status transitions to Confirmed
        var confirmedPayment = await E2EPolling.WaitUntilAsync(
            async ct =>
            {
                using var response = await http.GetAsync($"/api/payments/{payment.PaymentId}", ct);
                await EnsureStatusAsync(response, HttpStatusCode.OK, "GET /api/payments/{id}");
                var dto = await response.Content.ReadFromJsonAsync<PaymentResponseDto>(JsonOptions, ct);
                if (dto is not null && string.Equals(dto.Status, "Confirmed", StringComparison.OrdinalIgnoreCase))
                {
                    return PollResult<PaymentResponseDto>.Ready(dto);
                }

                return PollResult<PaymentResponseDto>.Pending($"status={dto?.Status}");
            },
            config.PollTimeout,
            config.PollInterval,
            $"Payment {payment.PaymentId} confirmation");

        Assert.Equal("CONFIRMED", confirmedPayment.Status);

        // 11. Poll Reporting API until both transaction.posted and payment.billpaid appear in the transaction report
        var report = await E2EPolling.WaitUntilAsync(
            async ct =>
            {
                using var response = await http.GetAsync(
                    $"/api/reports/transactions?acctId={account.AcctId}&preset=monthly",
                    ct);
                await EnsureStatusAsync(response, HttpStatusCode.OK, "GET /api/reports/transactions");
                var dto = await response.Content.ReadFromJsonAsync<TransactionReportResponseDto>(JsonOptions, ct);
                if (dto is null)
                {
                    return PollResult<TransactionReportResponseDto>.Pending("null report body");
                }

                var hasPurchase = dto.Items.Any(i =>
                    i.TranId == postedTransaction.TranId &&
                    i.EventSource == "transaction.posted" &&
                    i.Amt == purchaseAmount);
                var hasBillPayment = dto.Items.Any(i =>
                    i.TranId == payment.TranId &&
                    i.EventSource == "payment.billpaid" &&
                    i.Amt == purchaseAmount);

                if (hasPurchase && hasBillPayment)
                {
                    return PollResult<TransactionReportResponseDto>.Ready(dto);
                }

                return PollResult<TransactionReportResponseDto>.Pending(
                    $"totalCount={dto.TotalCount}, hasPurchase={hasPurchase}, hasBillPayment={hasBillPayment}");
            },
            config.PollTimeout,
            config.PollInterval,
            $"Reporting transaction report for account {account.AcctId}");

        Assert.True(report.TotalCount >= 2);
        Assert.Contains(report.Items, i => i.TranId == postedTransaction.TranId && i.CardNum == cardNum);
        Assert.Contains(report.Items, i => i.TranId == payment.TranId && i.EventSource == "payment.billpaid");
    }

    private static string GenerateUniqueCardNumber()
    {
        var suffix = Random.Shared.NextInt64(100_000_000_000L, 999_999_999_999L);
        return $"4000{suffix:D12}";
    }

    private static async Task EnsureStatusAsync(
        HttpResponseMessage response,
        HttpStatusCode expected,
        string operation)
    {
        if (response.StatusCode != expected)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new Xunit.Sdk.XunitException(
                $"{operation} expected {(int)expected} ({expected}), got {(int)response.StatusCode} ({response.StatusCode}). Body: {body}");
        }
    }

    private sealed record AuthResponseDto(string AccessToken, string RefreshToken);

    private sealed record CustomerResponseDto(long CustId, string FirstName, string LastName);

    private sealed record AccountResponseDto(
        long AcctId,
        string ActiveStatus,
        decimal CurrBal,
        decimal CreditLimit,
        decimal CurrCycCredit,
        decimal CurrCycDebit,
        string? GroupId);

    private sealed record CardResponseDto(string CardNum, long AcctId, string EmbossedName, string ActiveStatus);

    private sealed record CardXrefResponseDto(string CardNum, long CustId, long AcctId);

    private sealed record AccountProjectionResponseDto(long AcctId, string Status, string? GroupId);

    private sealed record TransactionResponseDto(string TranId, string CardNum, long? AcctId, decimal Amt);

    private sealed record PaymentResponseDto(Guid PaymentId, long AcctId, decimal Amount, string TranId, string Status);

    private sealed record TransactionReportItemDto(
        string TranId,
        string TypeCd,
        int CatCd,
        decimal Amt,
        string? CardNum,
        long AcctId,
        string EventSource);

    private sealed record TransactionReportResponseDto(
        string ReportType,
        int TotalCount,
        decimal TotalAmount,
        IReadOnlyList<TransactionReportItemDto> Items);
}
