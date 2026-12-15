namespace Orders.Api.Models;

public enum OrderStatus { Pending, Verified, Accessioned, Archived, Cancelled }
public enum OrderType { Manual, Digital }
public enum Gender { Male, Female, Unknown }
public enum PaymentMethod { Insurance, SelfPay, Institution }
public enum Priority { Routine, Urgent, Stat }

public class Patient
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string LastName { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string? MiddleName { get; set; }
    public DateOnly? BirthDate { get; set; }
    public Gender Gender { get; set; } = Gender.Unknown;
    public string? Ethnicity { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public string? Country { get; set; }
}

public class Provider
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string HospitalCode { get; set; } = "";
    public string? HospitalName { get; set; }
    public string? ProviderName { get; set; }
    public string? NpiNumber { get; set; }
    public string? ProviderEmail { get; set; }
    public string? ProviderPhone { get; set; }
    public string? Fax { get; set; }
}

public class Order
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string? AccessionNumber { get; set; }
    public string? MedicalRefNumber { get; set; }
    public string? PatientFamilyNumber { get; set; }

    public Guid PatientId { get; set; }
    public Patient Patient { get; set; } = new();
    public Guid ProviderId { get; set; }
    public Provider Provider { get; set; } = new();

    public OrderPayment Payment { get; set; } = new();
    public OrderTest Test { get; set; } = new();
    public OrderConsent Consent { get; set; } = new();

    public List<OrderNote> Notes { get; set; } = new();
    public List<StatusChange> StatusHistory { get; set; } = new();
    public List<Issue> Issues { get; set; } = new();
    public List<OrderDocument> Documents { get; set; } = new();

    public OrderType OrderType { get; set; } = OrderType.Manual;
    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    public bool IsFlagged { get; set; }
    public string? FlaggedReason { get; set; }
    public string? FlaggedBy { get; set; }

    public DateOnly? CollectionDate { get; set; }
    public DateTime OrderedDate { get; set; } = DateTime.UtcNow;

    public int Version { get; set; } = 1;
    public bool IsDeleted { get; set; }

    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? ExternalOrderId { get; set; }   // id from the hospital's system
    public string? SourceSystem { get; set; }      // e.g. "BMGL-EHR"
}

public class OrderPayment
{
    public Guid OrderId { get; set; }
    public PaymentMethod Method { get; set; } = PaymentMethod.Insurance;
    public string? InsuranceCompany { get; set; }
    public string? PolicyNumber { get; set; }
    public string? GroupNumber { get; set; }
    public string? PolicyHolderName { get; set; }
    public string? RelationshipToPatient { get; set; }
}

public class OrderTest
{
    public Guid OrderId { get; set; }
    public string TestCode { get; set; } = "";
    public string SampleType { get; set; } = "";
    public Priority Priority { get; set; } = Priority.Routine;
    public string? ClinicalIndication { get; set; }
    public DateTime? CollectionTime { get; set; }
    public string? CollectedBy { get; set; }
    public List<OrderTestName> Tests { get; set; } = new();
    public List<OrderIcd10> Icd10Codes { get; set; } = new();
}

public class OrderTestName
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public string Name { get; set; } = "";
}

public class OrderIcd10
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public string Code { get; set; } = "";
}

public class OrderConsent
{
    public Guid OrderId { get; set; }
    public bool Obtained { get; set; }
    public string? SignedBy { get; set; }
    public DateTime? SignedAt { get; set; }
}

public class OrderNote
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public string Text { get; set; } = "";
    public string? Author { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class StatusChange
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public OrderStatus Status { get; set; }
    public string? ChangedBy { get; set; }
    public string? Reason { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}

public class Issue
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public string Type { get; set; } = "";
    public string SubType { get; set; } = "";
    public string? SampleType { get; set; }
    public string? Source { get; set; }
    public string? Comments { get; set; }
    public bool IsResolved { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class OrderDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderId { get; set; }
    public string Type { get; set; } = "Other"; // Requisition, Consent, InsuranceCard, Other
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }
    public string StoragePath { get; set; } = "";
    public string? UploadedBy { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}