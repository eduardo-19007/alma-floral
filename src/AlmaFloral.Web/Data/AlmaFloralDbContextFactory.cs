using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AlmaFloral.Web.Data;

// Permite generar scripts sin arrancar el sitio ni cargar credenciales reales.
public sealed class AlmaFloralDbContextFactory : IDesignTimeDbContextFactory<AlmaFloralDbContext>
{
    public AlmaFloralDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AlmaFloralDbContext>()
            .UseSqlServer("Server=localhost;Database=AlmaFloralDiseno;Integrated Security=True;TrustServerCertificate=True;")
            .Options;
        return new AlmaFloralDbContext(options);
    }
}
