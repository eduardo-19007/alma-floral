using AlmaFloral.Web.Data;
using AlmaFloral.Web.Models;
using AlmaFloral.Web.ViewModels;
using Microsoft.EntityFrameworkCore;
namespace AlmaFloral.Web.Services;
public class ConsultasAdministracion(AlmaFloralDbContext db)
{
    public static readonly string[] EstadosPedido=["Pendiente","En preparación","Listo","Entregado","Cancelado"];
    public static readonly string[] EstadosCaso=["Abierto","En atención","Cerrado"];
    private static void Normalizar(FiltroListado f)
    {
        f.Buscar=f.Buscar?.Trim();if(f.Buscar?.Length>100)f.Buscar=f.Buscar[..100];
        f.Pagina=Math.Max(1,f.Pagina);
        if(f.Desde.HasValue&&f.Hasta.HasValue&&f.Desde.Value.Date>f.Hasta.Value.Date)(f.Desde,f.Hasta)=(f.Hasta,f.Desde);
    }
    private static async Task<ListadoViewModel<T>> Paginar<T>(IQueryable<T> q,FiltroListado f,string[] estados,CancellationToken ct)
    {
        var total=await q.CountAsync(ct);f.Pagina=Math.Min(f.Pagina,Math.Max(1,(total+19)/20));
        return new(){Elementos=await q.Skip((f.Pagina-1)*20).Take(20).ToListAsync(ct),Filtro=f,Total=total,Estados=estados};
    }
    public Task<ListadoViewModel<Producto>> ProductosAsync(FiltroListado f,CancellationToken ct)
    {
        Normalizar(f);var q=db.Productos.AsNoTracking().AsQueryable();
        if(!string.IsNullOrEmpty(f.Buscar))q=q.Where(p=>p.Nombre.Contains(f.Buscar));
        q=f.Estado switch{"Activo"=>q.Where(p=>p.Activo),"Inactivo"=>q.Where(p=>!p.Activo),"Stock bajo"=>q.Where(p=>p.Activo&&p.StockFisico-p.StockReservado<=3),_=>q};
        return Paginar(q.OrderBy(p=>p.Nombre).ThenBy(p=>p.Id),f,["Activo","Inactivo","Stock bajo"],ct);
    }
    public Task<ListadoViewModel<Pedido>> PedidosAsync(FiltroListado f,CancellationToken ct)
    {
        Normalizar(f);var q=db.Pedidos.AsNoTracking().Include(p=>p.Cliente).AsQueryable();
        if(!string.IsNullOrEmpty(f.Buscar))q=q.Where(p=>p.Codigo.Contains(f.Buscar)||p.Cliente.Nombre.Contains(f.Buscar));
        if(EstadosPedido.Contains(f.Estado))q=q.Where(p=>p.Estado==f.Estado);
        if(f.Desde.HasValue){var desde=HoraLima.Utc(f.Desde.Value.Date);q=q.Where(p=>p.FechaRegistro>=desde);}
        if(f.Hasta.HasValue&&f.Hasta.Value.Date<DateTime.MaxValue.Date){var hasta=HoraLima.Utc(f.Hasta.Value.Date.AddDays(1));q=q.Where(p=>p.FechaRegistro<hasta);}
        return Paginar(q.OrderByDescending(p=>p.PedidoId),f,EstadosPedido,ct);
    }
    public Task<ListadoViewModel<CasoPostventa>> CasosAsync(FiltroListado f,CancellationToken ct)
    {
        Normalizar(f);var q=db.CasosPostventa.AsNoTracking().Include(c=>c.Pedido).AsQueryable();
        if(!string.IsNullOrEmpty(f.Buscar))q=q.Where(c=>c.Pedido.Codigo.Contains(f.Buscar)||c.Tipo.Contains(f.Buscar));
        if(EstadosCaso.Contains(f.Estado))q=q.Where(c=>c.Estado==f.Estado);
        if(f.Desde.HasValue){var desde=HoraLima.Utc(f.Desde.Value.Date);q=q.Where(c=>c.FechaApertura>=desde);}
        if(f.Hasta.HasValue&&f.Hasta.Value.Date<DateTime.MaxValue.Date){var hasta=HoraLima.Utc(f.Hasta.Value.Date.AddDays(1));q=q.Where(c=>c.FechaApertura<hasta);}
        return Paginar(q.OrderByDescending(c=>c.CasoPostventaId),f,EstadosCaso,ct);
    }
    public async Task<ResumenAdministracionViewModel> ResumenAsync(CancellationToken ct)
    {
        var estados=await db.Pedidos.AsNoTracking().GroupBy(p=>p.Estado).Select(g=>new{Estado=g.Key,Cantidad=g.Count()}).ToDictionaryAsync(g=>g.Estado,g=>g.Cantidad,ct);
        return new(){Productos=await db.Productos.CountAsync(ct),PedidosPendientes=estados.Where(e=>e.Key!="Entregado"&&e.Key!="Cancelado").Sum(e=>e.Value),
            CasosAbiertos=await db.CasosPostventa.CountAsync(c=>c.Estado!="Cerrado",ct),Entregados=estados.GetValueOrDefault("Entregado"),Cancelados=estados.GetValueOrDefault("Cancelado"),Estados=estados,
            ImporteEntregado=await db.DetallesPedido.Where(d=>d.Pedido.Estado=="Entregado").SumAsync(d=>(decimal?)(d.PrecioUnitario*d.Cantidad),ct)??0,
            StockBajo=await db.Productos.AsNoTracking().Where(p=>p.Activo&&p.StockFisico-p.StockReservado<=3).OrderBy(p=>p.StockFisico-p.StockReservado).ThenBy(p=>p.Id).Take(10).ToListAsync(ct)};
    }
}
