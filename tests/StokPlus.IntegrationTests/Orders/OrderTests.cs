using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using StokPlus.Application.Auth;
using StokPlus.Application.Catalog;
using StokPlus.Application.Orders;
using StokPlus.Application.Stock;
using StokPlus.Api.Controllers;
using StokPlus.Domain.Enums;
using Xunit;

namespace StokPlus.IntegrationTests.Orders;

public class OrderTests : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly ApiFactory _factory;

    public OrderTests(ApiFactory factory) => _factory = factory;

    private async Task<(HttpClient client, int customer, int product, int warehouse, int stock)> SetupAsync()
    {
        var runId = Guid.NewGuid().ToString("N")[..8];
        var client = _factory.CreateClient();
        await _factory.SeedUserAsync($"user{runId}", "Admin");
        var login = await client.PostAsJsonAsync("/api/auth/login", new { username = $"user{runId}", password = "Passw0rd!" });
        var auth = (await login.Content.ReadFromJsonAsync<AuthResultDto>())!;
        var authed = _factory.CreateAuthedClient(auth.AccessToken);

        var catResp = await authed.PostAsJsonAsync("/api/categories", new { name = $"Cat{runId}" });
        var cat = (await catResp.Content.ReadFromJsonAsync<CategoryDto>())!;
        var productResp = await authed.PostAsJsonAsync("/api/products",
            new { name = $"Prod{runId}", sku = $"SKU-{runId}", unitPrice = 12.5m, categoryId = cat.Id });
        var product = (await productResp.Content.ReadFromJsonAsync<ProductDto>())!;
        var whResp = await authed.PostAsJsonAsync("/api/warehouses", new { name = $"Wh{runId}" });
        var wh = (await whResp.Content.ReadFromJsonAsync<WarehouseDto>())!;
        var custResp = await authed.PostAsJsonAsync("/api/customers", new { name = $"Cust{runId}", email = $"c{runId}@test.local" });
        var cust = (await custResp.Content.ReadFromJsonAsync<CustomerDto>())!;
        var stock = 100;
        await authed.PostAsJsonAsync("/api/stock/adjust",
            new { productId = product.Id, warehouseId = wh.Id, quantityDelta = stock, reason = (string?)null, userId = "1" });
        return (authed, cust.Id, product.Id, wh.Id, stock);
    }

    private static async Task<OrderDto> CreateOrderAsync(HttpClient client, int customerId, int product, int qty)
    {
        var resp = await client.PostAsJsonAsync("/api/orders", new
        {
            customerId,
            items = new[] { new { productId = product, quantity = qty } }
        });
        var body = await resp.Content.ReadAsStringAsync();
        resp.StatusCode.Should().Be(HttpStatusCode.OK, $"create order failed: {body}");
        return (await resp.Content.ReadFromJsonAsync<OrderDto>(Json))!;
    }

    [Fact]
    public async Task CreateOrder_Pending_WithCalculatedTotal()
    {
        var (client, customer, product, _, _) = await SetupAsync();
        var order = await CreateOrderAsync(client, customer, product, 4);

        var raw = await client.GetStringAsync($"/api/orders/{order.Id}");
        raw.Should().Contain("\"status\":\"Pending\"", "the admin panel matches order status by name");
        order.Status.Should().Be(OrderStatus.Pending);
        order.CustomerId.Should().Be(customer);
        order.TotalAmount.Should().Be(50m, "4 x 12.50 from product price");
    }

    [Fact]
    public async Task Reserve_DebitsStockAndRecordsMovement()
    {
        var (client, customer, product, warehouse, stock) = await SetupAsync();
        var order = await CreateOrderAsync(client, customer, product, 7);

        var resp = await client.PostAsJsonAsync($"/api/orders/{order.Id}/reserve", new { });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await resp.Content.ReadFromJsonAsync<OrderDto>(Json))!.Status.Should().Be(OrderStatus.Reserved);

        var after = await client.GetFromJsonAsync<IReadOnlyList<StockItemDto>>($"/api/stock?productId={product}");
        after!.Sum(s => s.Quantity).Should().Be(stock - 7);

        var movements = await client.GetFromJsonAsync<IReadOnlyList<StockMovementDto>>($"/api/stock/movements?productId={product}");
        movements.Should().Contain(m => m.Type == "Reserve" && m.WarehouseId == warehouse && m.Quantity == -7 && m.Reason!.Contains(order.Id.ToString()));
    }

    [Fact]
    public async Task Reserve_InsufficientStock_Returns409()
    {
        var (client, customer, product, _, stock) = await SetupAsync();
        var order = await CreateOrderAsync(client, customer, product, stock + 1);

        var resp = await client.PostAsJsonAsync($"/api/orders/{order.Id}/reserve", new { });
        resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Ship_FromPending_Returns409()
    {
        var (client, customer, product, _, _) = await SetupAsync();
        var order = await CreateOrderAsync(client, customer, product, 1);

        var resp = await client.PostAsJsonAsync($"/api/orders/{order.Id}/ship", new { });
        resp.StatusCode.Should().Be(HttpStatusCode.Conflict, "state machine: Pending cannot ship");
    }

    [Fact]
    public async Task ReserveThenShip_SetsShippedAt()
    {
        var (client, customer, product, _, _) = await SetupAsync();
        var order = await CreateOrderAsync(client, customer, product, 2);
        await client.PostAsJsonAsync($"/api/orders/{order.Id}/reserve", new { });

        var resp = await client.PostAsJsonAsync($"/api/orders/{order.Id}/ship", new { });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var shipped = (await resp.Content.ReadFromJsonAsync<OrderDto>(Json))!;
        shipped.Status.Should().Be(OrderStatus.Shipped);

        var detail = (await client.GetFromJsonAsync<OrderDetailDto>($"/api/orders/{order.Id}", Json))!;
        detail.ShippedAt.Should().NotBeNull();
        detail.Items.Should().ContainSingle().Which.LineTotal.Should().Be(25m);
    }

    [Fact]
    public async Task Complete_FromShipped()
    {
        var (client, customer, product, _, _) = await SetupAsync();
        var order = await CreateOrderAsync(client, customer, product, 1);
        await client.PostAsJsonAsync($"/api/orders/{order.Id}/reserve", new { });
        await client.PostAsJsonAsync($"/api/orders/{order.Id}/ship", new { });

        var resp = await client.PostAsJsonAsync($"/api/orders/{order.Id}/complete", new { });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await resp.Content.ReadFromJsonAsync<OrderDto>(Json))!.Status.Should().Be(OrderStatus.Completed);
    }

    [Fact]
    public async Task Cancel_Reserve_RestoresStockWithReleaseMovement()
    {
        var (client, customer, product, warehouse, stock) = await SetupAsync();
        var order = await CreateOrderAsync(client, customer, product, 5);
        await client.PostAsJsonAsync($"/api/orders/{order.Id}/reserve", new { });

        var resp = await client.PostAsJsonAsync($"/api/orders/{order.Id}/cancel", new { });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await resp.Content.ReadFromJsonAsync<OrderDto>(Json))!.Status.Should().Be(OrderStatus.Cancelled);

        var after = await client.GetFromJsonAsync<IReadOnlyList<StockItemDto>>($"/api/stock?productId={product}");
        after!.Sum(s => s.Quantity).Should().Be(stock, "cancellation releases the reservation");

        var movements = await client.GetFromJsonAsync<IReadOnlyList<StockMovementDto>>($"/api/stock/movements?productId={product}");
        movements.Should().Contain(m => m.Type == "Release" && m.WarehouseId == warehouse && m.Quantity == 5 && m.Reason!.Contains(order.Id.ToString()));
    }

    [Fact]
    public async Task Cancel_Completed_Returns409()
    {
        var (client, customer, product, _, _) = await SetupAsync();
        var order = await CreateOrderAsync(client, customer, product, 1);
        await client.PostAsJsonAsync($"/api/orders/{order.Id}/reserve", new { });
        await client.PostAsJsonAsync($"/api/orders/{order.Id}/ship", new { });
        await client.PostAsJsonAsync($"/api/orders/{order.Id}/complete", new { });

        var resp = await client.PostAsJsonAsync($"/api/orders/{order.Id}/cancel", new { });
        resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task GetOrders_FiltersByCustomerAndPaginates()
    {
        var (client, customer, product, _, _) = await SetupAsync();
        var order = await CreateOrderAsync(client, customer, product, 1);

        var page = await client.GetFromJsonAsync<PagedResult<OrderDto>>($"/api/orders?customerId={customer}&page=1&pageSize=10", Json);
        page!.Total.Should().BeGreaterOrEqualTo(1);
        page.Items.Should().Contain(o => o.Id == order.Id);
    }

    [Fact]
    public async Task GetOrder_Unknown_Returns404()
    {
        var (client, _, _, _, _) = await SetupAsync();
        var resp = await client.GetAsync("/api/orders/999999");
        resp.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
