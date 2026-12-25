using System.Reflection;
using System.Text.RegularExpressions;
using CardDemo.Contracts.Events;
using Xunit;

namespace CardDemo.BuildingBlocks.Tests;

public sealed partial class ProjectionArchitectureTests
{
    private static readonly Assembly[] ApiAssemblies =
    [
        typeof(CardDemo.Identity.Api.Data.IdentityDbContext).Assembly,
        typeof(CardDemo.Account.Api.Data.AccountDbContext).Assembly,
        typeof(CardDemo.Card.Api.Data.CardDbContext).Assembly,
        typeof(CardDemo.Transaction.Api.Data.TransactionDbContext).Assembly,
        typeof(CardDemo.Payment.Api.Data.PaymentDbContext).Assembly
    ];

    [Fact]
    public void ProjectionEntities_HaveNoPublicSetters_NoPublicConstructors_AndOnlyAcceptUpsertedEvents()
    {
        var projectionTypes = ApiAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass &&
                        t.Namespace is not null &&
                        t.Namespace.EndsWith(".Entities", StringComparison.Ordinal) &&
                        t.Name.EndsWith("Projection", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(projectionTypes);

        foreach (var type in projectionTypes)
        {
            Assert.True(type.IsSealed, $"{type.FullName} must be sealed.");
            Assert.Empty(type.GetConstructors(BindingFlags.Public | BindingFlags.Instance));

            foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                Assert.True(
                    prop.SetMethod is null || !prop.SetMethod.IsPublic,
                    $"Projection entity {type.FullName}.{prop.Name} must not have a public setter.");
            }

            var mutationMethods = type
                .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName)
                .ToList();

            Assert.NotEmpty(mutationMethods);

            foreach (var method in mutationMethods)
            {
                Assert.True(
                    method.Name is "FromEvent" or "Apply",
                    $"Projection entity {type.FullName}.{method.Name} must be named FromEvent or Apply.");

                var parameters = method.GetParameters();
                Assert.Single(parameters);
                var paramType = parameters[0].ParameterType;
                Assert.True(
                    typeof(IEvent).IsAssignableFrom(paramType) && paramType.Name.EndsWith("Upserted", StringComparison.Ordinal),
                    $"Projection entity {type.FullName}.{method.Name} must accept an *Upserted IEvent, got {paramType.Name}.");
            }
        }
    }

    [Fact]
    public void OnlyUpsertedConsumers_MayMutateProjectionTables()
    {
        var repoRoot = FindRepoRoot();
        var srcDir = Path.Combine(repoRoot, "src");
        Assert.True(Directory.Exists(srcDir), $"Expected src directory at {srcDir}.");

        var apiDirs = Directory.GetDirectories(srcDir, "CardDemo.*.Api");
        Assert.NotEmpty(apiDirs);

        var violations = new List<string>();

        foreach (var apiDir in apiDirs)
        {
            foreach (var file in Directory.EnumerateFiles(apiDir, "*.cs", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(repoRoot, file).Replace('\\', '/');
                if (relative.Contains("/bin/", StringComparison.Ordinal) ||
                    relative.Contains("/obj/", StringComparison.Ordinal) ||
                    relative.Contains("/Data/Migrations/", StringComparison.Ordinal))
                {
                    continue;
                }

                var fileName = Path.GetFileName(file);
                if (fileName.EndsWith("UpsertedConsumer.cs", StringComparison.Ordinal) ||
                    fileName.EndsWith("Projection.cs", StringComparison.Ordinal))
                {
                    continue;
                }

                var content = File.ReadAllText(file);
                if (ProjectionDbSetMutationRegex().IsMatch(content) ||
                    ProjectionEntityMutationRegex().IsMatch(content) ||
                    ProjectionForUpdateRegex().IsMatch(content))
                {
                    violations.Add(relative);
                }
            }
        }

        Assert.True(
            violations.Count == 0,
            "Only *UpsertedConsumer classes may mutate projection entities/tables. Violations:\n" +
            string.Join('\n', violations));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "CardDemo.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate CardDemo.sln above test output directory.");
    }

    [GeneratedRegex(@"Projections\s*\.\s*(Add|AddRange|Update|UpdateRange|Remove|RemoveRange)\s*\(", RegexOptions.Compiled)]
    private static partial Regex ProjectionDbSetMutationRegex();

    [GeneratedRegex(@"(Projection\s*\.\s*FromEvent\s*\(|projection\s*\.\s*Apply\s*\()", RegexOptions.Compiled)]
    private static partial Regex ProjectionEntityMutationRegex();

    [GeneratedRegex(@"SELECT\s+.*FROM\s+[a-z0-9_]+_projection\b.*FOR\s+UPDATE", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex ProjectionForUpdateRegex();
}
