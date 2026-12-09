namespace Parqueo.Security;

public static class ParqueoRoles
{
    public const string ReadOnly = "Read-only";
    public const string Cajero = "Cajero";
    public const string Administrador = "Administrador";
    public const string CajeroOAdministrador = Cajero + "," + Administrador;
}
