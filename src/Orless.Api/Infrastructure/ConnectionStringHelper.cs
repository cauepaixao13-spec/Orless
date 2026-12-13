using Npgsql;

namespace Orless.Api.Infrastructure;

public static class ConnectionStringHelper
{
    /// <summary>
    /// Aceita a connection string no formato Npgsql ("Host=...;Database=...") ou no formato URL
    /// ("postgresql://usuario:senha@host:5432/banco"), comum em provedores de nuvem.
    /// </summary>
    public static string Resolve(string? raw, bool trustServerCertificate = false)
    {
        if (string.IsNullOrWhiteSpace(raw))
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection não configurada. Defina a variável de ambiente ConnectionStrings__DefaultConnection.");

        if (!raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            return raw;

        var uri = new Uri(raw);
        var userInfo = uri.UserInfo.Split(':', 2);

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty,
            Database = uri.AbsolutePath.TrimStart('/'),
            SslMode = SslMode.Require
        };

        return builder.ConnectionString;
    }
}
