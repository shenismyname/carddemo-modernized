using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CardDemo.Contracts;
using CardDemo.Contracts.Events;
using CardDemo.Payment.Api.Data;
using CardDemo.Payment.Api.Dtos;
using CardDemo.Payment.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CardDemo.Payment.Api.Tests;

public sealed class PaymentEndpointsTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static async Task SeedAccountProjectionAsync(
        PaymentApiFactory factory,
        long acctId,
        decimal currBal,
        char status = 'Y')
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
        db.AccountProjections.Add(new AccountProjection
        {
            AcctId = acctId,
            Status = status,
            CurrBal = currBal,
            LastEventOccurredAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task CreatePayment_PaysFullBalance_ZeroesProjection_AndEnqueuesBillPaidOutbox()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        const long acctId = 10000000001L;
        await SeedAccountProjectionAsync(factory, acctId, 245.75m);

        var createResp = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(acctId));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        var payment = await createResp.Content.ReadFromJsonAsync<PaymentResponse>(JsonOptions);
        Assert.NotNull(payment);
        Assert.NotEqual(Guid.Empty, payment.PaymentId);
        Assert.Equal(acctId, payment.AcctId);
        Assert.Equal(245.75m, payment.Amount);
        Assert.Equal(16, payment.TranId.Length);
        Assert.StartsWith("BP", payment.TranId);

        // Verify outbox event and zeroed account projection
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();

            var outbox = await db.OutboxMessages.SingleAsync();
            Assert.Equal("payment.billpaid", outbox.EventType);
            var evt = JsonSerializer.Deserialize<PaymentBillPaid>(outbox.Payload, JsonOptions);
            Assert.NotNull(evt);
            Assert.Equal(acctId, evt.AcctId);
            Assert.Equal(245.75m, evt.Amount);
            Assert.Equal(payment.TranId, evt.TranId);
            Assert.Equal(payment.PaidTs, evt.PaidTs);

            var proj = await db.AccountProjections.SingleAsync(p => p.AcctId == acctId);
            Assert.Equal(0.00m, proj.CurrBal);
        }

        // Immediate second payment fails with 400 (nothing left to pay)
        var secondResp = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(acctId));
        Assert.Equal(HttpStatusCode.BadRequest, secondResp.StatusCode);

        // Get by paymentId returns persisted payment
        var getResp = await client.GetAsync($"/api/payments/{payment.PaymentId}");
        Assert.Equal(HttpStatusCode.OK, getResp.StatusCode);
        var fetched = await getResp.Content.ReadFromJsonAsync<PaymentResponse>(JsonOptions);
        Assert.NotNull(fetched);
        Assert.Equal(payment.PaymentId, fetched.PaymentId);
        Assert.Equal(245.75m, fetched.Amount);
    }

    [Fact]
    public async Task CreatePayment_RejectsUnknownAccount_ZeroOrNegativeBalance_AndInvalidAcctId()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        // Unknown account -> 404
        var notFoundResp = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(99999999999L));
        Assert.Equal(HttpStatusCode.NotFound, notFoundResp.StatusCode);

        // Zero balance -> 400
        await SeedAccountProjectionAsync(factory, 10000000002L, 0.00m);
        var zeroResp = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(10000000002L));
        Assert.Equal(HttpStatusCode.BadRequest, zeroResp.StatusCode);

        // Negative balance -> 400
        await SeedAccountProjectionAsync(factory, 10000000003L, -15.00m);
        var negResp = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(10000000003L));
        Assert.Equal(HttpStatusCode.BadRequest, negResp.StatusCode);

        // Invalid AcctId -> 400
        var invalidResp = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(0L));
        Assert.Equal(HttpStatusCode.BadRequest, invalidResp.StatusCode);
    }

    [Fact]
    public async Task GetPaymentHistoryByAccount_FiltersAndPaginates()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateAuthenticatedClient("ADMIN001", CardDemoRoles.Admin);

        const long acct1 = 20000000001L;
        const long acct2 = 20000000002L;

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
            db.Payments.AddRange(
                new Entities.Payment
                {
                    PaymentId = Guid.NewGuid(),
                    AcctId = acct1,
                    Amount = 100.00m,
                    TranId = "BP00000000000101",
                    PaidTs = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero)
                },
                new Entities.Payment
                {
                    PaymentId = Guid.NewGuid(),
                    AcctId = acct1,
                    Amount = 250.50m,
                    TranId = "BP00000000000102",
                    PaidTs = new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero)
                },
                new Entities.Payment
                {
                    PaymentId = Guid.NewGuid(),
                    AcctId = acct2,
                    Amount = 75.00m,
                    TranId = "BP00000000000103",
                    PaidTs = new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero)
                });
            await db.SaveChangesAsync();
        }

        // Route-param history endpoint
        var byAccountResp = await client.GetAsync($"/api/payments/account/{acct1}?page=1&pageSize=10");
        Assert.Equal(HttpStatusCode.OK, byAccountResp.StatusCode);
        var byAccount = await byAccountResp.Content.ReadFromJsonAsync<PagedResponse<PaymentResponse>>(JsonOptions);
        Assert.NotNull(byAccount);
        Assert.Equal(2, byAccount.TotalCount);
        Assert.Equal(2, byAccount.Items.Count);
        Assert.Equal("BP00000000000102", byAccount.Items[0].TranId);
        Assert.Equal("BP00000000000101", byAccount.Items[1].TranId);

        // Query-param list endpoint
        var queryResp = await client.GetAsync($"/api/payments?acctId={acct2}");
        Assert.Equal(HttpStatusCode.OK, queryResp.StatusCode);
        var byQuery = await queryResp.Content.ReadFromJsonAsync<PagedResponse<PaymentResponse>>(JsonOptions);
        Assert.NotNull(byQuery);
        Assert.Equal(1, byQuery.TotalCount);
        Assert.Equal(75.00m, byQuery.Items[0].Amount);
    }

    [Fact]
    public async Task GetAccountBalance_ReturnsProjectionOrNotFound()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        const long acctId = 30000000001L;
        await SeedAccountProjectionAsync(factory, acctId, 88.25m, 'Y');

        var okResp = await client.GetAsync($"/api/payments/accounts/{acctId}/balance");
        Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);
        var bal = await okResp.Content.ReadFromJsonAsync<AccountBalanceResponse>(JsonOptions);
        Assert.NotNull(bal);
        Assert.Equal(acctId, bal.AcctId);
        Assert.Equal('Y', bal.Status);
        Assert.Equal(88.25m, bal.CurrBal);

        var notFoundResp = await client.GetAsync("/api/payments/accounts/30000000999/balance");
        Assert.Equal(HttpStatusCode.NotFound, notFoundResp.StatusCode);
    }

    [Fact]
    public async Task Endpoints_RequireAuthentication()
    {
        await using var factory = new PaymentApiFactory();
        using var unauthClient = factory.CreateClient();

        var listResp = await unauthClient.GetAsync("/api/payments");
        Assert.Equal(HttpStatusCode.Unauthorized, listResp.StatusCode);

        var postResp = await unauthClient.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(10000000001L));
        Assert.Equal(HttpStatusCode.Unauthorized, postResp.StatusCode);
    }
}
