using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using StokPlus.Application.Auth;
using StokPlus.Application.Catalog;
using Xunit;

namespace StokPlus.IntegrationTests.Catalog;

public class CatalogTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public CatalogTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<HttpClient> AuthedClientAsync()
    {
        await _factory.SeedUserAsync("admin", "Admin");
        var client = _factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/login", new { username = "admin", password = "Passw0rd!" });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = (await resp.Content.ReadFromJsonAsync<AuthResultDto>())!;
        return _factory.CreateAuthedClient(auth.AccessToken);
    }

    private static async Task<CategoryDto> CreateCategoryAsync(HttpClient client, string name, string? description = null)
    {
        var resp = await client.PostAsJsonAsync("/api/categories", new { name, description });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await resp.Content.ReadFromJsonAsync<CategoryDto>())!;
    }

    private static async Task<ProductDto> CreateProductAsync(HttpClient client, string name, string sku, int categoryId, decimal price = 1m)
    {
        var resp = await client.PostAsJsonAsync("/api/products", new { name, sku, unitPrice = price, categoryId });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await resp.Content.ReadFromJsonAsync<ProductDto>())!;
    }

    [Fact]
    public async Task CreateCategory_AppearsInList()
    {
        var client = await AuthedClientAsync();
        await CreateCategoryAsync(client, "Electronics", "Gadgets");

        var list = await client.GetFromJsonAsync<IReadOnlyList<CategoryDto>>("/api/categories");
        list.Should().Contain(c => c.Name == "Electronics" && c.Description == "Gadgets");
    }

    [Fact]
    public async Task CreateCategory_DuplicateName_Returns422()
    {
        var client = await AuthedClientAsync();
        await CreateCategoryAsync(client, "Dups");
        var dup = await client.PostAsJsonAsync("/api/categories", new { name = "Dups" });
        dup.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task CreateSupplier_AppearsInList()
    {
        var client = await AuthedClientAsync();
        var create = await client.PostAsJsonAsync("/api/suppliers", new { name = "Acme Corp", email = "sales@acme.test", phone = "555-0100" });
        create.StatusCode.Should().Be(HttpStatusCode.OK);

        var list = await client.GetFromJsonAsync<IReadOnlyList<SupplierDto>>("/api/suppliers");
        list.Should().Contain(s => s.Name == "Acme Corp" && s.ContactEmail == "sales@acme.test");
    }

    [Fact]
    public async Task CreateWarehouse_AppearsInList()
    {
        var client = await AuthedClientAsync();
        var create = await client.PostAsJsonAsync("/api/warehouses", new { name = "Main Warehouse", address = "1 Road" });
        create.StatusCode.Should().Be(HttpStatusCode.OK);

        var list = await client.GetFromJsonAsync<IReadOnlyList<WarehouseDto>>("/api/warehouses");
        list.Should().Contain(w => w.Name == "Main Warehouse" && w.Address == "1 Road");
    }

    [Fact]
    public async Task CreateProduct_ReturnsDto_WithCategoryName()
    {
        var client = await AuthedClientAsync();
        var cat = await CreateCategoryAsync(client, "Tools");
        var p = await CreateProductAsync(client, "Hammer", "HAM-001", cat.Id, 19.99m);

        p.Sku.Should().Be("HAM-001");
        p.CategoryName.Should().Be("Tools");
        p.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task CreateProduct_DuplicateSku_Returns422()
    {
        var client = await AuthedClientAsync();
        var cat = await CreateCategoryAsync(client, "Tools2");
        await CreateProductAsync(client, "A", "DUP-SKU", cat.Id);
        var dup = await client.PostAsJsonAsync("/api/products", new { name = "B", sku = "DUP-SKU", unitPrice = 2m, categoryId = cat.Id });
        dup.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task CreateProduct_UnknownCategory_Returns422()
    {
        var client = await AuthedClientAsync();
        var resp = await client.PostAsJsonAsync("/api/products", new { name = "X", sku = "X-001", unitPrice = 1m, categoryId = 999999 });
        resp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task UpdateProduct_ChangesPrice()
    {
        var client = await AuthedClientAsync();
        var cat = await CreateCategoryAsync(client, "Tools3");
        var p = await CreateProductAsync(client, "Screwdriver", "SCR-001", cat.Id, 5m);

        var update = await client.PutAsJsonAsync($"/api/products/{p.Id}", new { id = p.Id, unitPrice = 7.5m });
        update.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = (await update.Content.ReadFromJsonAsync<ProductDto>())!;
        updated.UnitPrice.Should().Be(7.5m);
        updated.Name.Should().Be("Screwdriver", "unchanged fields stay");
    }

    [Fact]
    public async Task UpdateProduct_NotFound_Returns404()
    {
        var client = await AuthedClientAsync();
        var resp = await client.PutAsJsonAsync("/api/products/424242", new { id = 424242, unitPrice = 1m });
        resp.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetProducts_Paginates()
    {
        var client = await AuthedClientAsync();
        var cat = await CreateCategoryAsync(client, "Paged");
        for (var i = 1; i <= 3; i++)
            await CreateProductAsync(client, $"Paged{i}", $"PG-{i}", cat.Id);

        var page1 = await client.GetFromJsonAsync<PagedResult<ProductDto>>("/api/products?page=1&pageSize=2");
        page1!.Items.Should().HaveCount(2);
        page1.Total.Should().BeGreaterOrEqualTo(3);

        var page2 = await client.GetFromJsonAsync<PagedResult<ProductDto>>("/api/products?page=2&pageSize=2");
        page2!.Items.Should().HaveCount(1);
    }
}
