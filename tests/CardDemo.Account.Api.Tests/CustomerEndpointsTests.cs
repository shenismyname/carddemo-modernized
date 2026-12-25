using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CardDemo.Account.Api.Data;
using CardDemo.Account.Api.Dtos;
using CardDemo.Contracts.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CardDemo.Account.Api.Tests;

public sealed class CustomerEndpointsTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task CreateGetUpdateDelete_Customer_MasksSsnAndEnqueuesOutbox()
    {
        await using var factory = new AccountApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var create = new CreateCustomerRequest(
            CustId: 123456789L,
            FirstName: "Alice",
            MiddleName: "M",
            LastName: "Tan",
            AddrLine1: "1 Marina Blvd",
            AddrLine2: null,
            AddrLine3: null,
            StateCd: "ca",
            CountryCd: "usa",
            Zip: "94105",
            Phone1: "415-555-0100",
            Phone2: null,
            Ssn: "321-54-9876",
            GovtId: "G1234567",
            Dob: new DateOnly(1990, 5, 20),
            EftAccountId: "EFT0000001",
            PriCardHolderInd: 'y',
            FicoScore: 760);

        var createResp = await client.PostAsJsonAsync("/api/customers", create);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        var created = await createResp.Content.ReadFromJsonAsync<CustomerResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(123456789L, created.CustId);
        Assert.Equal("***-**-9876", created.SsnMasked);
        Assert.Equal("CA", created.StateCd);
        Assert.Equal("USA", created.CountryCd);
        Assert.Equal('Y', created.PriCardHolderInd);

        // Verify Outbox event has masked SSN and never raw SSN
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AccountDbContext>();
            var entity = await db.Customers.SingleAsync(c => c.CustId == 123456789L);
            Assert.Equal("321549876", entity.Ssn);

            var outbox = await db.OutboxMessages.SingleAsync();
            Assert.Equal("account.customer.upserted", outbox.EventType);
            Assert.DoesNotContain("321549876", outbox.Payload, StringComparison.Ordinal);

            var evt = JsonSerializer.Deserialize<AccountCustomerUpserted>(outbox.Payload, JsonOptions);
            Assert.NotNull(evt);
            Assert.Equal(123456789L, evt.CustId);
            Assert.Equal("***-**-9876", evt.SsnMasked);
            Assert.Equal(760, evt.FicoScore);
        }

        // Update with null SSN preserves existing SSN
        var update = new UpdateCustomerRequest(
            FirstName: "Alice",
            MiddleName: "Marie",
            LastName: "Tan",
            AddrLine1: "2 Marina Blvd",
            AddrLine2: null,
            AddrLine3: null,
            StateCd: "NY",
            CountryCd: "USA",
            Zip: "10001",
            Phone1: "212-555-0100",
            Phone2: null,
            Ssn: null,
            GovtId: "G1234567",
            Dob: new DateOnly(1990, 5, 20),
            EftAccountId: "EFT0000001",
            PriCardHolderInd: 'Y',
            FicoScore: 790);

        var updateResp = await client.PutAsJsonAsync("/api/customers/123456789", update);
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updated = await updateResp.Content.ReadFromJsonAsync<CustomerResponse>(JsonOptions);
        Assert.NotNull(updated);
        Assert.Equal("***-**-9876", updated.SsnMasked);
        Assert.Equal(790, updated.FicoScore);

        var deleteResp = await client.DeleteAsync("/api/customers/123456789");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/customers/123456789")).StatusCode);
    }

    [Fact]
    public async Task CreateCustomer_InvalidFields_ReturnsBadRequest()
    {
        await using var factory = new AccountApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var invalid = new CreateCustomerRequest(
            CustId: 1L,
            FirstName: "",
            MiddleName: null,
            LastName: "Doe",
            AddrLine1: null,
            AddrLine2: null,
            AddrLine3: null,
            StateCd: null,
            CountryCd: null,
            Zip: null,
            Phone1: null,
            Phone2: null,
            Ssn: "666123456",
            GovtId: null,
            Dob: null,
            EftAccountId: null,
            PriCardHolderInd: 'Z',
            FicoScore: 900);

        var resp = await client.PostAsJsonAsync("/api/customers", invalid);
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task ListCustomers_FiltersByLastNameAndPaginates()
    {
        await using var factory = new AccountApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        await client.PostAsJsonAsync("/api/customers", new CreateCustomerRequest(
            1L, "John", null, "Smith", null, null, null, null, null, null, null, null, null, null, null, null, null, 700));
        await client.PostAsJsonAsync("/api/customers", new CreateCustomerRequest(
            2L, "Jane", null, "Smithson", null, null, null, null, null, null, null, null, null, null, null, null, null, 720));
        await client.PostAsJsonAsync("/api/customers", new CreateCustomerRequest(
            3L, "Bob", null, "Lee", null, null, null, null, null, null, null, null, null, null, null, null, null, 710));

        var filtered = await client.GetFromJsonAsync<PagedResponse<CustomerResponse>>(
            "/api/customers?lastName=smith&page=1&pageSize=1", JsonOptions);
        Assert.NotNull(filtered);
        Assert.Equal(2, filtered.TotalCount);
        Assert.Single(filtered.Items);
        Assert.Equal(1L, filtered.Items[0].CustId);
    }

    [Fact]
    public async Task CreateCustomer_AutoGeneratedId_DoesNotReuseDeletedId()
    {
        await using var factory = new AccountApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var req = new CreateCustomerRequest(
            null, "Alex", null, "Ng", null, null, null, null, null, null, null, null, null, null, null, null, null, 720);

        var first = await (await client.PostAsJsonAsync("/api/customers", req))
            .Content.ReadFromJsonAsync<CustomerResponse>(JsonOptions);
        Assert.NotNull(first);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/customers/{first.CustId}")).StatusCode);

        var second = await (await client.PostAsJsonAsync("/api/customers", req))
            .Content.ReadFromJsonAsync<CustomerResponse>(JsonOptions);
        Assert.NotNull(second);
        Assert.True(second.CustId > first.CustId);
    }
}
