namespace Parqueo.Security;

public static class ParqueoProfileResolver
{
    public static string Resolve(
        string email,
        IEnumerable<string> administratorEmails,
        IEnumerable<string> cashierEmails)
    {
        if (ContainsEmail(administratorEmails, email))
        {
            return ParqueoRoles.Administrador;
        }

        return ContainsEmail(cashierEmails, email)
            ? ParqueoRoles.Cajero
            : ParqueoRoles.ReadOnly;
    }

    private static bool ContainsEmail(IEnumerable<string> configuredEmails, string email) =>
        configuredEmails.Any(configuredEmail =>
            !string.IsNullOrWhiteSpace(configuredEmail) &&
            string.Equals(
                configuredEmail.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase));
}
