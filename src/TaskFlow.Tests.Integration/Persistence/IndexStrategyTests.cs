using Microsoft.Data.SqlClient;
using TaskFlow.Tests.Integration.Fixtures;
using Xunit;

namespace TaskFlow.Tests.Integration.Persistence;

/// <summary>
/// Verifies that the multi-tenant physical storage strategy is actually applied
/// in the database (not just intended in the model): every tenant-owned table is
/// clustered on an index that leads with <c>TenantId</c>, and its primary key is
/// non-clustered. This co-locates each tenant's rows, which is the dominant
/// access pattern (<c>WHERE TenantId = ...</c>).
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class IndexStrategyTests
{
    private readonly SqlServerFixture _fixture;

    public IndexStrategyTests(SqlServerFixture fixture) => _fixture = fixture;

    [Theory]
    [InlineData("Projects")]
    [InlineData("Tasks")]
    [InlineData("Memberships")]
    public async Task ClusteredIndex_LeadsWithTenantId(string table)
    {
        var leadingColumn = await GetClusteredIndexLeadingColumnAsync(table);

        Assert.Equal("TenantId", leadingColumn);
    }

    [Theory]
    [InlineData("Projects")]
    [InlineData("Tasks")]
    [InlineData("Memberships")]
    public async Task PrimaryKey_IsNonClustered(string table)
    {
        var pkType = await GetPrimaryKeyIndexTypeAsync(table);

        Assert.Equal("NONCLUSTERED", pkType);
    }

    private async Task<string?> GetClusteredIndexLeadingColumnAsync(string table)
    {
        const string sql = """
            SELECT c.name
            FROM sys.indexes i
            JOIN sys.index_columns ic
                ON ic.object_id = i.object_id AND ic.index_id = i.index_id
            JOIN sys.columns c
                ON c.object_id = ic.object_id AND c.column_id = ic.column_id
            WHERE i.object_id = OBJECT_ID(@table)
              AND i.type_desc = 'CLUSTERED'
              AND ic.key_ordinal = 1;
            """;

        return await ExecuteScalarAsync<string>(sql, table);
    }

    private async Task<string?> GetPrimaryKeyIndexTypeAsync(string table)
    {
        const string sql = """
            SELECT i.type_desc
            FROM sys.indexes i
            WHERE i.object_id = OBJECT_ID(@table) AND i.is_primary_key = 1;
            """;

        return await ExecuteScalarAsync<string>(sql, table);
    }

    private async Task<T?> ExecuteScalarAsync<T>(string sql, string table)
        where T : class
    {
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@table", table);

        return await command.ExecuteScalarAsync() as T;
    }
}
