using Microsoft.EntityFrameworkCore;
using Orless.Api.Data;

namespace Orless.Api.Services;

/// <summary>
/// Travas de linha (SELECT ... FOR UPDATE). Devem ser usadas dentro de uma transação: requisições simultâneas do mesmo
/// usuário (duplo clique, duas abas) esperam a anterior terminar, então a verificação de duplicidade não pode ser burlada.
/// </summary>
public static class RowLocks
{
    /// <summary>Devolve false se o usuário não existe mais (ex.: token ainda válido de uma conta excluída).</summary>
    public static async Task<bool> LockUserAsync(this AppDbContext db, Guid userId, CancellationToken ct) =>
        (await db.Users.FromSql($"SELECT * FROM users WHERE \"Id\" = {userId} FOR UPDATE").AsNoTracking().ToListAsync(ct)).Count > 0;

    public static async Task<bool> LockAccountAsync(this AppDbContext db, Guid accountId, CancellationToken ct) =>
        (await db.Accounts.FromSql($"SELECT * FROM financial_accounts WHERE \"Id\" = {accountId} FOR UPDATE").AsNoTracking().ToListAsync(ct)).Count > 0;
}
