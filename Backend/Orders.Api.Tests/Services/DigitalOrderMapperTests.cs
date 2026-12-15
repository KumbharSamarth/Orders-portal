using Orders.Api.Models;
using Orders.Api.Services;
using Xunit;

namespace Orders.Api.Tests;

public class DigitalOrderMapperTests
{
    // Helper: a valid request we can tweak per test
    private static DigitalOrderRequest Valid() => new()
    {
        SourceSystem = "BMGL-EHR",
        ExternalOrderId = "EXT-1",
        LastName = " Rao ",
        FirstName = "Anil",
        BirthDate = new DateOnly(1991, 4, 2),
        HospitalCode = "BMGL",
        TestCode = "1850",
        SampleType = "Blood",
    };

    [Fact]
    public void Validate_ValidRequest_ReturnsNull()
    {
        Assert.Null(DigitalOrderMapper.Validate(Valid()));
    }

    [Fact]
    public void Validate_FutureBirthDate_ReturnsError()
    {
        var r = Valid();
        r.BirthDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);

        Assert.Equal("Birth date cannot be in the future.", DigitalOrderMapper.Validate(r));
    }

    [Fact]
    public void Validate_FutureCollectionDate_ReturnsError()
    {
        var r = Valid();
        r.CollectionDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);

        Assert.NotNull(DigitalOrderMapper.Validate(r));
    }

    [Fact]
    public void ToOrder_SetsDigitalType_AndTrimsValues()
    {
        var order = DigitalOrderMapper.ToOrder(Valid());

        Assert.Equal(OrderType.Digital, order.OrderType);
        Assert.Equal("Rao", order.Patient.LastName);          // trimmed
        Assert.Equal("EXT-1", order.ExternalOrderId);
        Assert.Equal("1850", order.Test.TestCode);
    }

    [Fact]
    public void ToOrder_DoesNotLetCallerSetWorkflowFields()
    {
        var order = DigitalOrderMapper.ToOrder(Valid());

        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.False(order.IsFlagged);
        Assert.Null(order.AccessionNumber);
    }

    [Fact]
    public void ToOrder_BlankMedicalRef_BecomesNull()
    {
        var r = Valid();
        r.MedicalRefNumber = "   ";

        Assert.Null(DigitalOrderMapper.ToOrder(r).MedicalRefNumber);
    }
}