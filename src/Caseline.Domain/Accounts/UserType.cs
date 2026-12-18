namespace Caseline.Domain.Accounts;

/// <summary>
/// What kind of worker an account belongs to (REQ-14). These are the examples
/// IA-4(4) lists: employees, contractors, temporary personnel, interns and vendors.
/// </summary>
public enum UserType
{
    Employee = 1,
    Contractor = 2,
    Temporary = 3,
    Vendor = 4,
    Intern = 5,
}
