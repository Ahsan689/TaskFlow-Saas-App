using Xunit;

namespace TaskFlow.Tests.Integration.Fixtures;

/// <summary>
/// Makes all integration test classes that carry <c>[Collection(Name)]</c> share a
/// single <see cref="SqlServerFixture"/> — one SQL Server container for the whole
/// run, instead of one per test class. xUnit runs the classes in the collection
/// sequentially, which is fine: each test already scopes its data with freshly
/// generated tenant ids.
/// </summary>
[CollectionDefinition(Name)]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerFixture>
{
    public const string Name = "SqlServer";
}
