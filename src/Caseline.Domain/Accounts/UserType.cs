namespace Caseline.Domain.Accounts;

/// <summary>What kind of worker an account belongs to (REQ-14, IA-4(4)).</summary>
public enum UserType
{
    Employee = 1,
    Contractor = 2,
    Temporary = 3,
    Vendor = 4,
}
