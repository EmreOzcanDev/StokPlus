using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using StokPlus.Application.Auth;
using StokPlus.Application.Catalog;
using StokPlus.Application.Stock;
using Xunit;

namespace StokPlus.IntegrationTests.Stock;

public class StockTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public StockTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<(HttpClient client, int categoryId, int warehouseA, int warehouseB, int product)> SetupAsync(string runId)
    {
        await _factory.SeedUserAsync("manager1", "Manager");
        var loginClient = _factory.CreateClient();
        var loginResp = await loginClient.PostAsJsonAsync("/api/auth/login", new { username = "manager1", password = "Passw0rd!" });
        loginResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = (await loginResp.Content.ReadFromJsonAsync<AuthResultDto>())!;
        var client = _factory.CreateAuthedClient(auth.AccessToken);

        var cat = (await client.PostAsJsonAsync("/api/categories", new { name = $"StockCat-{runId}" }))
            .Content.ReadFromJsonAsync<CategoryDto>();
        var catId = (int)(await cat!)!.Id;

        var wa = (await client.PostAsJsonAsync("/api/warehouses", new { name = $"Warehouse A-{runId}" }))
            .Content.ReadFromJsonAsync<WarehouseDto>();
        var wb = (await client.PostAsJsonAsync("/api/warehouses", new { name = $"Warehouse B-{runId}" }))
            .Content.ReadFromJsonAsync<WarehouseDto>();
        var warehouseA = (int)(await wa!)!.Id;
        var warehouseB = (int)(await wb!)!.Id;

        var product = (await client.PostAsJsonAsync("/api/products",
            new { name = "Widget", sku = $"WDG-{runId}", unitPrice = 10m, categoryId = catId }))
            .Content.ReadFromJsonAsync<ProductDto>();
        var productId = (int)(await product!)!.Id;

        return (client, catId, warehouseA, warehouseB, productId);
    }

    [Fact]
    public async Task Adjust_Positive_CreatesStockItem()
    {
        var runId = Guid.NewGuid().ToString("N")[..8];
        var (client, _, wa, _, product) = await SetupAsync(runId);
        var resp = await client.PostAsJsonAsync("/api/stock/adjust",
            new { productId = product, warehouseId = wa, quantityDelta = 100, reason = "initial stock", userId = "1" });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var item = (await resp.Content.ReadFromJsonAsync<StockItemDto>())!;
        item.Quantity.Should().Be(100);
        item.ProductName.Should().Be("Widget");
    }

    [Fact]
    public async Task Adjust_Negative_DebitsExistingStock()
    {
        var (client, _, wa, _, product) = await SetupAsync(Guid.NewGuid().ToString("N")[..8]);
        await client.PostAsJsonAsync("/api/stock/adjust",
            new { productId = product, warehouseId = wa, quantityDelta = 50, reason = (string?)null, userId = "1" });

        var resp = await client.PostAsJsonAsync("/api/stock/adjust",
            new { productId = product, warehouseId = wa, quantityDelta = -20, reason = "sale", userId = "1" });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        ((await resp.Content.ReadFromJsonAsync<StockItemDto>())!).Quantity.Should().Be(30);
    }

    [Fact]
    public async Task Adjust_InsufficientStock_Returns409()
    {
        var (client, _, wa, _, product) = await SetupAsync(Guid.NewGuid().ToString("N")[..8]);
        await client.PostAsJsonAsync("/api/stock/adjust",
            new { productId = product, warehouseId = wa, quantityDelta = 10, reason = (string?)null, userId = "1" });

        var resp = await client.PostAsJsonAsync("/api/stock/adjust",
            new { productId = product, warehouseId = wa, quantityDelta = -100, reason = (string?)null, userId = "1" });
        resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Adjust_NegativeWithoutStock_Returns409()
    {
        var (client, _, wa, _, product) = await SetupAsync(Guid.NewGuid().ToString("N")[..8]);
        var resp = await client.PostAsJsonAsync("/api/stock/adjust",
            new { productId = product, warehouseId = wa, quantityDelta = -5, reason = (string?)null, userId = "1" });
        resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Transfer_MovesQuantityAndWritesTwoMovements()
    {
        var (client, _, wa, wb, product) = await SetupAsync(Guid.NewGuid().ToString("N")[..8]);
        await client.PostAsJsonAsync("/api/stock/adjust",
            new { productId = product, warehouseId = wa, quantityDelta = 40, reason = (string?)null, userId = "1" });

        var resp = await client.PostAsJsonAsync("/api/stock/transfer",
            new { productId = product, fromWarehouseId = wa, toWarehouseId = wb, quantity = 15, userId = "1" });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var items = (await resp.Content.ReadFromJsonAsync<IReadOnlyList<StockItemDto>>())!;
        var from = items.Single(i => i.WarehouseId == wa);
        var to = items.Single(i => i.WarehouseId == wb);
        from.Quantity.Should().Be(25);
        to.Quantity.Should().Be(15);
    }

    [Fact]
    public async Task Transfer_InsufficientSource_Returns409()
    {
        var (client, _, wa, wb, product) = await SetupAsync(Guid.NewGuid().ToString("N")[..8]);
        var resp = await client.PostAsJsonAsync("/api/stock/transfer",
            new { productId = product, fromWarehouseId = wa, toWarehouseId = wb, quantity = 5, userId = "1" });
        resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Transfer_SameWarehouse_Returns422()
    {
        var (client, _, wa, _, product) = await SetupAsync(Guid.NewGuid().ToString("N")[..8]);
        var resp = await client.PostAsJsonAsync("/api/stock/transfer",
            new { productId = product, fromWarehouseId = wa, toWarehouseId = wa, quantity = 5, userId = "1" });
        resp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task GetStock_FiltersByProductAndWarehouse()
    {
        var (client, _, wa, wb, product) = await SetupAsync(Guid.NewGuid().ToString("N")[..8]);
        await client.PostAsJsonAsync("/api/stock/adjust",
            new { productId = product, warehouseId = wa, quantityDelta = 7, reason = (string?)null, userId = "1" });
        await client.PostAsJsonAsync("/api/stock/adjust",
            new { productId = product, warehouseId = wb, quantityDelta = 3, reason = (string?)null, userId = "1" });

        var byProduct = await client.GetFromJsonAsync<IReadOnlyList<StockItemDto>>($"/api/stock?productId={product}");
        byProduct!.Should().HaveCount(2);
        byProduct.Sum(i => i.Quantity).Should().Be(10);

        var byWarehouse = await client.GetFromJsonAsync<IReadOnlyList<StockItemDto>>($"/api/stock?warehouseId={wb}");
        byWarehouse!.Should().ContainSingle(i => i.WarehouseId == wb).Which.Quantity.Should().Be(3);
    }

    [Fact]
    public async Task GetMovements_RecordsAdjustAndTransfer()
    {
        var (client, _, wa, wb, product) = await SetupAsync(Guid.NewGuid().ToString("N")[..8]);
        await client.PostAsJsonAsync("/api/stock/adjust",
            new { productId = product, warehouseId = wa, quantityDelta = 20, reason = "receipt", userId = "1" });
        await client.PostAsJsonAsync("/api/stock/transfer",
            new { productId = product, fromWarehouseId = wa, toWarehouseId = wb, quantity = 8, userId = "1" });

        var movements = await client.GetFromJsonAsync<IReadOnlyList<StockMovementDto>>($"/api/stock/movements?productId={product}");
        movements!.Should().HaveCount(3);
        movements.Should().Contain(m => m.Type == "In" && m.WarehouseId == wa && m.Quantity == 20);
        movements.Should().Contain(m => m.Type == "TransferOut" && m.WarehouseId == wa && m.Quantity == -8);
        movements.Should().Contain(m => m.Type == "TransferIn" && m.WarehouseId == wb && m.Quantity == 8);
    }
}
