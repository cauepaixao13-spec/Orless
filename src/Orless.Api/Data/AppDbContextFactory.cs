using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Orless.Api.Data;

/// <summary>
/// Usada somente pelo dotnet ef (gerar migrations). Não conecta ao banco:
/// a string abaixo é fictícia, apenas para montar o contexto.
/// Em execução normal, a API usa a string configurada em Program.cs.
/// </summary>
public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=localhost\\SQLEXPRESS;Database=orless_design;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;

        return new AppDbContext(options);
    }
}
