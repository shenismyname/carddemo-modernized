using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CardDemo.Card.Api.Data;

public sealed class CardDbContextFactory : IDesignTimeDbContextFactory<CardDbContext>
{
    public CardDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<CardDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default")
            ?? "Host=localhost;Port=5432;Database=carddemo_card;Username=carddemo";
        optionsBuilder.UseNpgsql(connectionString);
        return new CardDbContext(optionsBuilder.Options);
    }
}
