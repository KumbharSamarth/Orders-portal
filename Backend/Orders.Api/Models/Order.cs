using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Orders.Api.Models;

public enum OrderStatus { Pending, Verified, Accessioned, Archived, Cancelled }
public enum OrderType { Manual, Digital }
public enum Gender { Male, Female, Unknown }
public enum PaymentMethod { Insurance, SelfPay, Institution }
public enum Priority { Routine, Urgent, Stat }

public class Order
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    [BsonIgnoreIfNull]
    public string? AccessionNumber { get; set; }
    public string? MedicalRefNumber { get; set; }
    public string? PatientFamilyNumber { get; set; }

    public Patient Patient { get; set; } = new();
    public Provider Provider { get; set; } = new();
    public Payment Payment { get; set; } = new();
    public TestInfo Test { get; set; } = new();
    public Consent Consent { get; set; } = new();
    public List<OrderDocument> Documents { get; set; } = new();
    public List<Issue> Issues { get; set; } = new();
    public List<OrderNote> Notes { get; set; } = new();
    public List<StatusChange> StatusHistory { get; set; } = new();

    [BsonRepresentation(BsonType.String)]
    public OrderType OrderType { get; set; } = OrderType.Manual;

    [BsonRepresentation(BsonType.String)]
    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    public bool IsFlagged { get; set; }
    public string? FlaggedReason { get; set; }
    public string? FlaggedBy { get; set; }

    // Date-only values stored as "yyyy-MM-dd" to avoid time zone shifts
    public string? CollectionDate { get; set; }

    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime OrderedDate { get; set; } = DateTime.UtcNow;

    public int Version { get; set; } = 1;
    public bool IsDeleted { get; set; }

    public string? CreatedBy { get; set; }
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? UpdatedBy { get; set; }
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime? UpdatedAt { get; set; }
}

public class Patient
{
    public string LastName { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string? MiddleName { get; set; }
    public string? BirthDate { get; set; } // "yyyy-MM-dd"

    [BsonRepresentation(BsonType.String)]
    public Gender Gender { get; set; } = Gender.Unknown;

    public string? Ethnicity { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public Address? Address { get; set; }
}

public class Address
{
    public string? Line1 { get; set; }
    public string? Line2 { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public string? Country { get; set; }
}

public class Provider
{
    public string HospitalCode { get; set; } = "";
    public string? HospitalName { get; set; }
    public string? ProviderName { get; set; }
    public string? NpiNumber { get; set; }
    public string? ProviderEmail { get; set; }
    public string? ProviderPhone { get; set; }
    public string? Fax { get; set; }
}

public class Payment
{
    [BsonRepresentation(BsonType.String)]
    public PaymentMethod Method { get; set; } = PaymentMethod.Insurance;

    public string? InsuranceCompany { get; set; }
    public string? PolicyNumber { get; set; }
    public string? GroupNumber { get; set; }
    public string? PolicyHolderName { get; set; }
    public string? RelationshipToPatient { get; set; }
}

public class TestInfo
{
    public string TestCode { get; set; } = "";
    public List<string> Tests { get; set; } = new();
    public string SampleType { get; set; } = "";

    [BsonRepresentation(BsonType.String)]
    public Priority Priority { get; set; } = Priority.Routine;

    public string? ClinicalIndication { get; set; }
    public List<string> Icd10Codes { get; set; } = new();

    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime? CollectionTime { get; set; }
    public string? CollectedBy { get; set; }
}

public class Consent
{
    public bool Obtained { get; set; }
    public string? SignedBy { get; set; }
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime? SignedAt { get; set; }
}

public class Issue
{
    public string Id { get; set; } = ObjectId.GenerateNewId().ToString();
    public string Type { get; set; } = "";
    public string SubType { get; set; } = "";
    public string? SampleType { get; set; }
    public string? Source { get; set; }
    public string? Comments { get; set; }
    public bool IsResolved { get; set; }
    public string? CreatedBy { get; set; }
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class OrderNote
{
    public string Id { get; set; } = ObjectId.GenerateNewId().ToString();
    public string Text { get; set; } = "";
    public string? Author { get; set; }
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class StatusChange
{
    [BsonRepresentation(BsonType.String)]
    public OrderStatus Status { get; set; }
    public string? ChangedBy { get; set; }
    public string? Reason { get; set; }
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}

public class OrderDocument
{
    public string Id { get; set; } = ObjectId.GenerateNewId().ToString();
    public string Type { get; set; } = "Other"; // Requisition, Consent, InsuranceCard, Other
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }
    public string StoragePath { get; set; } = "";
    public string? UploadedBy { get; set; }
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}