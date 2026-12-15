using Orders.Api.Models;

namespace Orders.Api.Services;

public static class DigitalOrderMapper
{
    // Returns an error message, or null if valid
    public static string? Validate(DigitalOrderRequest r)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (r.BirthDate!.Value > today) return "Birth date cannot be in the future.";
        if (r.CollectionDate is { } c && c > today) return "Collection date cannot be in the future.";
        return null;
    }

    // Build a safe Order: only whitelisted fields, server decides the rest
    public static Order ToOrder(DigitalOrderRequest r) => new()
    {
        OrderType = OrderType.Digital,
        SourceSystem = r.SourceSystem.Trim(),
        ExternalOrderId = r.ExternalOrderId.Trim(),
        MedicalRefNumber = string.IsNullOrWhiteSpace(r.MedicalRefNumber) ? null : r.MedicalRefNumber.Trim(),
        CollectionDate = r.CollectionDate,
        Patient = new Patient
        {
            LastName = r.LastName.Trim(),
            FirstName = r.FirstName.Trim(),
            BirthDate = r.BirthDate,
            Gender = r.Gender,
        },
        Provider = new Provider { HospitalCode = r.HospitalCode.Trim() },
        Test = new OrderTest
        {
            TestCode = r.TestCode.Trim(),
            SampleType = r.SampleType.Trim(),
            Priority = r.Priority,
            ClinicalIndication = r.ClinicalIndication?.Trim(),
        },
    };
}