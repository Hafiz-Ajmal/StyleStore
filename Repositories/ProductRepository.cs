using Dapper;
using Npgsql;
using StyleStore.Models;
using StyleStore.Repositories.Interfaces;

namespace StyleStore.Repositories;

public class ProductRepository : IProductRepository
{
    private readonly string _connectionString;

    public ProductRepository(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString(
            "StyleStoreIdentityDbContextConnection"
        ) ?? throw new InvalidOperationException("Connection string not found.");
    }

    public async Task<Product?> GetDetailsAsync(int id)
    {
        const string sql = @"
            SELECT
                p.""Id"",
                p.""Name"",
                p.""Description"",
                p.""Price"",
                p.""StockQuantity"",
                p.""ImageUrl"",
                p.""CategoryId"",
                p.""IsActive"",
                c.""Id"",
                c.""Name"",
                c.""Description"",
                c.""ImageUrl"",
                c.""IsActive""
            FROM ""Products"" p
            INNER JOIN ""Categories"" c
                ON p.""CategoryId"" = c.""Id""
            WHERE p.""Id"" = @Id
                AND p.""IsActive"" = TRUE
                AND c.""IsActive"" = TRUE;
        ";

        await using var connection = new NpgsqlConnection(_connectionString);

        var product = await connection.QueryAsync<Product, Category, Product>(
            sql,
            (product, category) =>
            {
                product.Category = category;
                return product;
            },
            new { Id = id },
            splitOn: "Id"
        );

        return product.FirstOrDefault();
    }
}
