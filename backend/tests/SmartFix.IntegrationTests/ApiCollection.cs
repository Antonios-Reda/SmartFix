using Xunit;

namespace SmartFix.IntegrationTests;

/// <summary>
/// All integration tests share one API host (WebApplicationFactory cannot be booted concurrently for minimal-hosting
/// apps) and therefore run sequentially. Tests use unique e-mail addresses so they never interfere.
/// </summary>
[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<SmartFixFactory>
{
    public const string Name = "api";
}
