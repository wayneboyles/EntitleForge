namespace EntitleForge.Admin.Api.Contracts;

/// <summary>
/// The buyer of a license issued through the API.
/// </summary>
public sealed class ApiCustomer
{
    /// <summary>
    /// The customer's name, written into the key as "Licensed to". Defaults to the email address.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// The customer's email address. Used to find an existing customer, and to sign in to the customer portal.
    /// </summary>
    public string? Email { get; set; }
}
