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
            .UseNpgsql("Host=localhost;Database=orless_design;Username=design;Password=design")
            .Options;

        return new AppDbContext(options);
    }
}
