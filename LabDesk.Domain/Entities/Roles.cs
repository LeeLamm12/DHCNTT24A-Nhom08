namespace LabDesk.Domain.Entities;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Technician = "Technician";
    public const string Lecturer = "Lecturer";
    public const string Student = "Student";
}

public static class AppClaims
{
    public const string Sub = "sub";
    public const string Email = "email";
    public const string Role = "role";
    public const string Jti = "jti";
}
