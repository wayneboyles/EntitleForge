using System.ComponentModel.DataAnnotations;

namespace EntitleForge.Admin.Data.Entities;

/// <summary>
/// Someone licenses are issued to.
/// </summary>
public class Customer
{
    /// <summary>
    /// The customer id.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// The customer's name, written into keys as "Licensed to".
    /// </summary>
    [Required, MaxLength(200)]
    public string Name { get; set; } = "";

    /// <summary>
    /// The customer's email address. It signs them in to the customer portal.
    /// </summary>
    [EmailAddress, MaxLength(200)]
    public string? Email { get; set; }

    /// <summary>
    /// Optional notes for staff.
    /// </summary>
    [MaxLength(2000)]
    public string? Notes { get; set; }

    /// <summary>
    /// When the customer was created (UTC).
    /// </summary>
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// The licenses issued to the customer.
    /// </summary>
    public List<IssuedLicense> Licenses { get; set; } = [];
}
