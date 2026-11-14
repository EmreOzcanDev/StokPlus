using FluentAssertions;
using StokPlus.Application.Auth;
using StokPlus.Application.Catalog;
using StokPlus.Application.Orders;
using StokPlus.Application.Reports;
using StokPlus.Application.Stock;
using StokPlus.Application.Validation;
using Xunit;

namespace StokPlus.UnitTests.Application;

public class ValidatorTests
{
    [Fact]
    public void LoginValidator_RejectsEmptyFields()
    {
        var v = new LoginValidator();
        v.Validate(new LoginCommand("", "")).IsValid.Should().BeFalse();
        v.Validate(new LoginCommand("alice", "pw")).IsValid.Should().BeTrue();
    }

    [Fact]
    public void RefreshTokenValidator_RejectsEmpty()
    {
        var v = new RefreshTokenValidator();
        v.Validate(new RefreshTokenCommand(" ")).IsValid.Should().BeFalse();
        v.Validate(new RefreshTokenCommand("rt")).IsValid.Should().BeTrue();
    }

    [Fact]
    public void RegisterUserValidator_EnforcesRules()
    {
        var v = new RegisterUserValidator();
        v.Validate(new RegisterUserCommand("", "short", "Bob", "Admin")).IsValid.Should().BeFalse();
        v.Validate(new RegisterUserCommand("bob", "Password1", "", "Superuser")).IsValid.Should().BeFalse();
        v.Validate(new RegisterUserCommand("bob", "Password1", "Bob", "Staff")).IsValid.Should().BeTrue();
    }

    [Fact]
    public void CreateProductValidator_EnforcesPositivePrice()
    {
        var v = new CreateProductValidator();
        v.Validate(new CreateProductCommand("P", "S", null, -1m, 1, null)).IsValid.Should().BeFalse();
        v.Validate(new CreateProductCommand("P", "S", null, 1m, 0, null)).IsValid.Should().BeFalse();
        v.Validate(new CreateProductCommand("P", "S", null, 1m, 1, null)).IsValid.Should().BeTrue();
    }

    [Fact]
    public void UpdateProductValidator_RequiresPositiveId()
    {
        var v = new UpdateProductValidator();
        v.Validate(new UpdateProductCommand(0, null, null, null, null)).IsValid.Should().BeFalse();
        v.Validate(new UpdateProductCommand(1, "Name", null, -5m, null)).IsValid.Should().BeFalse();
        v.Validate(new UpdateProductCommand(1, null, null, null, null)).IsValid.Should().BeTrue();
    }

    [Fact]
    public void CreateCategoryValidator_RejectsEmptyName()
    {
        new CreateCategoryValidator().Validate(new CreateCategoryCommand("", null)).IsValid.Should().BeFalse();
        new CreateCategoryValidator().Validate(new CreateCategoryCommand("C", null)).IsValid.Should().BeTrue();
    }

    [Fact]
    public void CreateSupplierValidator_RejectsEmptyName()
    {
        new CreateSupplierValidator().Validate(new CreateSupplierCommand("", null, null, null)).IsValid.Should().BeFalse();
        new CreateSupplierValidator().Validate(new CreateSupplierCommand("S", null, null, null)).IsValid.Should().BeTrue();
    }

    [Fact]
    public void CreateWarehouseValidator_RejectsEmptyName()
    {
        new CreateWarehouseValidator().Validate(new CreateWarehouseCommand("", null)).IsValid.Should().BeFalse();
        new CreateWarehouseValidator().Validate(new CreateWarehouseCommand("W", null)).IsValid.Should().BeTrue();
    }

    [Fact]
    public void AdjustStockValidator_RejectsZeroDelta()
    {
        var v = new AdjustStockValidator();
        v.Validate(new AdjustStockCommand(1, 1, 0, null, null)).IsValid.Should().BeFalse();
        v.Validate(new AdjustStockCommand(0, 1, 5, null, null)).IsValid.Should().BeFalse();
        v.Validate(new AdjustStockCommand(1, 1, 5, null, null)).IsValid.Should().BeTrue();
    }

    [Fact]
    public void TransferStockValidator_RequiresPositiveQuantity()
    {
        var v = new TransferStockValidator();
        v.Validate(new TransferStockCommand(1, 1, 2, 0, null)).IsValid.Should().BeFalse();
        v.Validate(new TransferStockCommand(1, 1, 2, 5, null)).IsValid.Should().BeTrue();
    }

    [Fact]
    public void CreateOrderValidator_RequiresValidItems()
    {
        var v = new CreateOrderValidator();
        v.Validate(new CreateOrderCommand(1, new List<OrderItemInput>(), null)).IsValid.Should().BeFalse();
        v.Validate(new CreateOrderCommand(0, new List<OrderItemInput> { new(1, 1) }, null)).IsValid.Should().BeFalse();
        v.Validate(new CreateOrderCommand(1, new List<OrderItemInput> { new(0, 1) }, null)).IsValid.Should().BeFalse();
        v.Validate(new CreateOrderCommand(1, new List<OrderItemInput> { new(1, 0) }, null)).IsValid.Should().BeFalse();
        v.Validate(new CreateOrderCommand(1, new List<OrderItemInput> { new(1, 1) }, null)).IsValid.Should().BeTrue();
    }

    [Fact]
    public void SalesReportValidators_RequireToAfterFrom()
    {
        var now = DateTime.UtcNow;
        new SalesReportValidator().Validate(new SalesReportQuery(now, now.AddHours(-1))).IsValid.Should().BeFalse();
        new SalesReportValidator().Validate(new SalesReportQuery(now.AddHours(-1), now)).IsValid.Should().BeTrue();
        new OptimizedSalesReportValidator().Validate(new OptimizedSalesReportQuery(now, now.AddHours(-1))).IsValid.Should().BeFalse();
        new OptimizedSalesReportValidator().Validate(new OptimizedSalesReportQuery(now.AddHours(-1), now)).IsValid.Should().BeTrue();
    }
}
