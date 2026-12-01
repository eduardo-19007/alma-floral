using AlmaFloral.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AlmaFloral.Web.Controllers;

public class CatalogoController : Controller
{
    private readonly AlmaFloralDbContext _contexto;

    public CatalogoController(AlmaFloralDbContext contexto)
    {
        _contexto = contexto;
    }

    [HttpGet]
    public async Task<IActionResult> Foto(int id, CancellationToken ct)
    {
        var foto=await _contexto.FotosProducto.AsNoTracking().Where(f=>f.ProductoId==id&&(f.Producto.Activo||User.IsInRole("Administrador"))).Select(f=>new{f.Datos,f.Tipo}).SingleOrDefaultAsync(ct);
        if(foto is null)return NotFound();
        Response.Headers["X-Content-Type-Options"]="nosniff";
        Response.Headers.CacheControl="no-cache";
        return File(foto.Datos,foto.Tipo);
    }

    public async Task<IActionResult> Index(
        CancellationToken cancellationToken)
    {
        var productos = await _contexto.Productos
            .AsNoTracking()
            .Where(producto => producto.Activo)
            .OrderBy(producto => producto.Id)
            .ToListAsync(cancellationToken);

        return View(productos);
    }
}