using System.ComponentModel.DataAnnotations;

namespace Orders.Api.Models;

public class DigitalOrderRequest
{
    [Required, StringLength(100)]
    public string SourceSystem { get; set; } = "";      // e.g. "BMGL-EHR"

    [Required, StringLength(100)]
    public string ExternalOrderId { get; set; } = "";   // id in the hospital's system

    [Required, StringLength(100)]
    public string LastName { get; set; } = "";

    [Required, StringLength(100)]
    public string FirstName { get; set; } = "";

    [Required]
    public DateOnly? BirthDate { get; set; }

    public Gender Gender { get; set; } = Gender.Unknown;

    [Required, StringLength(50)]
    public string HospitalCode { get; set; } = "";

    [Required, StringLength(50)]
    public string TestCode { get; set; } = "";

    [Required, StringLength(100)]
    public string SampleType { get; set; } = "";

    public Priority Priority { get; set; } = Priority.Routine;

    [StringLength(100)]
    public string? MedicalRefNumber { get; set; }

    public DateOnly? CollectionDate { get; set; }

    [StringLength(500)]
    public string? ClinicalIndication { get; set; }
}