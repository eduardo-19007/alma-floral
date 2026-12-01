using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AlmaFloral.Web.Data;
using AlmaFloral.Web.ViewModels;
using Microsoft.EntityFrameworkCore;
namespace AlmaFloral.Web.Services;
public class CarritoService(IHttpContextAccessor acceso, AlmaFloralDbContext db)
{
    public const string Clave="Carrito.Lineas";
    private ISession Sesion => acceso.HttpContext!.Session;
    public async Task<List<LineaCarrito>> LeerAsync(CancellationToken ct=default)
    {
        await Sesion.LoadAsync(ct);
        return JsonSerializer.Deserialize<List<LineaCarrito>>(Sesion.GetString(Clave)??"[]")??[];
    }
    public async Task AgregarAsync(int productoId,int cantidad,CancellationToken ct)
    {
        if(cantidad is <1 or >999)throw new ValidationException("Ingresa una cantidad entre 1 y 999.");
        var lineas=await LeerAsync(ct);var anterior=lineas.SingleOrDefault(l=>l.ProductoId==productoId);
        var total=(anterior?.Cantidad??0)+cantidad;
        await ValidarAsync(productoId,total,ct);
        if(anterior is not null)lineas.Remove(anterior);
        if(lineas.Count>=20)throw new ValidationException("El carrito admite hasta 20 productos distintos.");
        lineas.Add(new(productoId,total));Guardar(lineas);
    }
    public async Task ActualizarAsync(int productoId,int cantidad,CancellationToken ct)
    {
        var lineas=await LeerAsync(ct);
        if(!lineas.Any(l=>l.ProductoId==productoId))throw new ValidationException("El producto ya no está en el carrito.");
        if(cantidad!=0)await ValidarAsync(productoId,cantidad,ct);
        lineas.RemoveAll(l=>l.ProductoId==productoId);
        if(cantidad>0)lineas.Add(new(productoId,cantidad));Guardar(lineas);
    }
    private async Task ValidarAsync(int id,int cantidad,CancellationToken ct)
    {
        if(cantidad is <1 or >999)throw new ValidationException("Ingresa una cantidad entre 1 y 999.");
        if(!await db.Productos.AnyAsync(p=>p.Id==id&&p.Activo&&p.StockFisico-p.StockReservado>=cantidad,ct))
            throw new ValidationException("El producto no está disponible en la cantidad solicitada.");
    }
    public async Task<CarritoViewModel> ConsultarAsync(CancellationToken ct=default)
    {
        var lineas=await LeerAsync(ct);var ids=lineas.Select(l=>l.ProductoId).ToArray();
        var productos=await db.Productos.AsNoTracking().Where(p=>ids.Contains(p.Id))
            .Select(p=>new{p.Id,p.Nombre,p.Precio,p.Activo,p.StockFisico,p.StockReservado,p.FotoVersion}).ToDictionaryAsync(p=>p.Id,ct);
        return new(){Articulos=lineas.Select(l=>productos.TryGetValue(l.ProductoId,out var p)
            ?new ArticuloCarrito(p.Id,p.Nombre,l.Cantidad,p.Precio,p.Activo?p.StockFisico-p.StockReservado:0,p.FotoVersion)
            :new ArticuloCarrito(l.ProductoId,"Producto retirado",l.Cantidad,0,0,null)).ToList()};
    }
    public static string Huella(CarritoViewModel carrito) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
        JsonSerializer.Serialize(carrito.Articulos.OrderBy(a=>a.ProductoId).Select(a=>new{a.ProductoId,a.Cantidad,a.Precio})))));
    public void Vaciar()=>Sesion.Remove(Clave);
    private void Guardar(List<LineaCarrito> lineas)=>Sesion.SetString(Clave,JsonSerializer.Serialize(lineas));
}
