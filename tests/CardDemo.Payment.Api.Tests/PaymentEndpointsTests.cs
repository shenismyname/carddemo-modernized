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
        db.AccountProjections.Add(AccountProjection.FromEvent(new AccountUpserted(
            AcctId: acctId,
            Status: status,
            CurrBal: currBal,
            CreditLimit: 5000.00m,
            GroupId: "GRP1")));
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Endpoints_RequireAuthentication()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();

        var listResp = await client.GetAsync("/api/payments");
        Assert.Equal(HttpStatusCode.Unauthorized, listResp.StatusCode);

        var postResp = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(10000000001L));
        Assert.Equal(HttpStatusCode.Unauthorized, postResp.StatusCode);
    }

    [Fact]
    public async Task PostPayment_PaysFullBalance_PersistsPendingPayment_DoesNotMutateProjection_AndEnqueuesOutbox()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateAuthenticatedClient(userId: "USER0001", role: CardDemoRoles.User);

        const long acctId = 10000000001L;
        await SeedAccountProjectionAsync(factory, acctId, 345.67m);

        var resp = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(acctId));
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);

        var created = await resp.Content.ReadFromJsonAsync<PaymentResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.PaymentId);
        Assert.Equal(acctId, created.AcctId);
        Assert.Equal(345.67m, created.Amount);
        Assert.Equal(16, created.TranId.Length);
        Assert.Equal(PaymentStatus.Pending, created.Status);
        Assert.Equal(TimeSpan.Zero, created.PaidTs.Offset);
        Assert.Equal($"/api/payments/{created.PaymentId}", resp.Headers.Location?.OriginalString);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();

            var persisted = await db.Payments.SingleAsync();
            Assert.Equal(created.PaymentId, persisted.PaymentId);
            Assert.Equal(acctId, persisted.AcctId);
            Assert.Equal(345.67m, persisted.Amount);
            Assert.Equal(created.TranId, persisted.TranId);
            Assert.Equal(PaymentStatus.Pending, persisted.Status);

            // Projection is strictly read-only from account.account.upserted
            var projection = await db.AccountProjections.SingleAsync(p => p.AcctId == acctId);
            Assert.Equal(345.67m, projection.CurrBal);

            var outbox = await db.OutboxMessages.SingleAsync();
            Assert.Equal("payment.billpaid", outbox.EventType);
            var evt = JsonSerializer.Deserialize<PaymentBillPaid>(outbox.Payload, JsonOptions);
            Assert.NotNull(evt);
            Assert.Equal(acctId, evt.AcctId);
            Assert.Equal(345.67m, evt.Amount);
            Assert.Equal(created.TranId, evt.TranId);
            Assert.Equal(created.PaidTs, evt.PaidTs);
        }

        // GET by paymentId returns the created payment
        var getResp = await client.GetAsync($"/api/payments/{created.PaymentId}");
        Assert.Equal(HttpStatusCode.OK, getResp.StatusCode);
        var fetched = await getResp.Content.ReadFromJsonAsync<PaymentResponse>(JsonOptions);
        Assert.NotNull(fetched);
        Assert.Equal(created.PaymentId, fetched.PaymentId);
        Assert.Equal(PaymentStatus.Pending, fetched.Status);

        // Second immediate payment attempt while prior payment is PENDING is rejected with 409 Conflict
        var secondResp = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(acctId));
        Assert.Equal(HttpStatusCode.Conflict, secondResp.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
            Assert.Equal(1, await db.Payments.CountAsync());
            Assert.Equal(1, await db.OutboxMessages.CountAsync());
        }
    }

    [Fact]
    public async Task PostPayment_UnknownAccount_Returns404WithoutPersistingOrEnqueuing()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var resp = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(99999999999L));
        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
        Assert.Empty(await db.Payments.ToListAsync());
        Assert.Empty(await db.OutboxMessages.ToListAsync());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-12.50)]
    public async Task PostPayment_NonPositiveBalance_Returns400WithoutPersistingOrEnqueuing(decimal balance)
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        const long acctId = 10000000002L;
        await SeedAccountProjectionAsync(factory, acctId, balance);

        var resp = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(acctId));
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
        Assert.Empty(await db.Payments.ToListAsync());
        Assert.Empty(await db.OutboxMessages.ToListAsync());
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-5L)]
    [InlineData(100_000_000_000L)]
    public async Task PostPayment_InvalidAcctId_Returns400(long acctId)
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var resp = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(acctId));
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task GetPayments_ReturnsPaginatedDescendingByPaidTs_AndFiltersByAcctId()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateAuthenticatedClient(userId: "ADMIN001", role: CardDemoRoles.Admin);

        var baseTs = new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
            db.Payments.AddRange(
                new Api.Entities.Payment
                {
                    PaymentId = Guid.NewGuid(),
                    AcctId = 10000000001L,
                    Amount = 100.00m,
                    TranId = "PAY0000000000001",
                    Status = PaymentStatus.Confirmed,
                    PaidTs = baseTs
                },
                new Api.Entities.Payment
                {
                    PaymentId = Guid.NewGuid(),
                    AcctId = 10000000002L,
                    Amount = 200.00m,
                    TranId = "PAY0000000000002",
                    Status = PaymentStatus.Confirmed,
                    PaidTs = baseTs.AddMinutes(10)
                },
                new Api.Entities.Payment
                {
                    PaymentId = Guid.NewGuid(),
                    AcctId = 10000000001L,
                    Amount = 300.00m,
                    TranId = "PAY0000000000003",
                    Status = PaymentStatus.Confirmed,
                    PaidTs = baseTs.AddMinutes(20)
                });
            await db.SaveChangesAsync();
        }

        // Unfiltered paginated list ordered by paid_ts descending
        var page1Resp = await client.GetAsync("/api/payments?page=1&pageSize=2");
        Assert.Equal(HttpStatusCode.OK, page1Resp.StatusCode);
        var page1 = await page1Resp.Content.ReadFromJsonAsync<PagedResponse<PaymentResponse>>(JsonOptions);
        Assert.NotNull(page1);
        Assert.Equal(3, page1.TotalCount);
        Assert.Equal(1, page1.Page);
        Assert.Equal(2, page1.PageSize);
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal("PAY0000000000003", page1.Items[0].TranId);
        Assert.Equal("PAY0000000000002", page1.Items[1].TranId);

        // Filtered by acctId
        var filteredResp = await client.GetAsync("/api/payments?acctId=10000000001");
        Assert.Equal(HttpStatusCode.OK, filteredResp.StatusCode);
        var filtered = await filteredResp.Content.ReadFromJsonAsync<PagedResponse<PaymentResponse>>(JsonOptions);
        Assert.NotNull(filtered);
        Assert.Equal(2, filtered.TotalCount);
        Assert.All(filtered.Items, item => Assert.Equal(10000000001L, item.AcctId));
        Assert.Equal("PAY0000000000003", filtered.Items[0].TranId);
        Assert.Equal("PAY0000000000001", filtered.Items[1].TranId);

        // Unknown paymentId returns 404
        var missingResp = await client.GetAsync($"/api/payments/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missingResp.StatusCode);
    }

    [Fact]
    public async Task PostPayment_WhenPreviousPaymentConfirmed_AllowsNewPaymentForNewBalance()
    {
        await using var factory = new PaymentApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        const long acctId = 10000000009L;
        await SeedAccountProjectionAsync(factory, acctId, 75.00m);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
            db.Payments.Add(new Api.Entities.Payment
            {
                PaymentId = Guid.NewGuid(),
                AcctId = acctId,
                Amount = 500.00m,
                TranId = "PAY0000000000001",
                Status = PaymentStatus.Confirmed,
                PaidTs = DateTimeOffset.UtcNow.AddMinutes(-5)
            });
            await db.SaveChangesAsync();
        }

        var resp = await client.PostAsJsonAsync("/api/payments", new CreatePaymentRequest(acctId));
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        var created = await resp.Content.ReadFromJsonAsync<PaymentResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(75.00m, created.Amount);
        Assert.Equal(PaymentStatus.Pending, created.Status);
    }
}
