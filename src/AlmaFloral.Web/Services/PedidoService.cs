using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using AlmaFloral.Web.Data;
using AlmaFloral.Web.Models;
using AlmaFloral.Web.ViewModels;
using Microsoft.EntityFrameworkCore;
namespace AlmaFloral.Web.Services;

public class PedidoService(AlmaFloralDbContext db)
{
    public Task<string> RegistrarAsync(NuevoPedidoViewModel formulario, CancellationToken cancellationToken = default)
        => RegistrarCarritoAsync(formulario, [new(formulario.ProductoId, formulario.Cantidad)], null, cancellationToken);

    public async Task<string> RegistrarCarritoAsync(DatosEntregaViewModel formulario,
        IReadOnlyList<LineaCarrito> lineas, Guid? solicitud = null, CancellationToken ct = default)
    {
        Validator.ValidateObject(formulario, new ValidationContext(formulario), true);
        if (lineas.Count is < 1 or > 20 || lineas.Any(l => l.ProductoId <= 0 || l.Cantidad <= 0))
            throw new ValidationException("El pedido debe contener entre 1 y 20 productos con cantidades positivas.");
        if (lineas.Select(l => l.ProductoId).Distinct().Count() != lineas.Count)
            throw new ValidationException("Cada producto debe aparecer una sola vez en el carrito.");
        if (solicitud.HasValue)
        {
            var registrado = await db.Pedidos.AsNoTracking().Where(p => p.ClaveRegistro == solicitud).Select(p => p.Codigo).SingleOrDefaultAsync(ct);
            if (registrado is not null) return registrado;
        }
        var fecha = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(formulario.FechaEntregaProgramada!.Value, DateTimeKind.Unspecified), HoraLima.Zona);
        if (fecha <= DateTime.UtcNow) throw new ValidationException("La fecha y hora de entrega deben ser futuras, en hora de Lima.");
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var detalles = new List<DetallePedido>();
            // All inventory operations acquire product locks in the same order.
            foreach (var linea in lineas.OrderBy(l => l.ProductoId))
            {
                var afectados = await db.Productos.Where(p => p.Id == linea.ProductoId && p.Activo && p.StockFisico - p.StockReservado >= linea.Cantidad && (!linea.PrecioEsperado.HasValue || p.Precio == linea.PrecioEsperado.Value))
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockReservado, p => p.StockReservado + linea.Cantidad), ct);
                if (afectados != 1) throw new ValidationException("El precio o la disponibilidad de uno de los productos cambió. No se reservó ningún producto; revisa el carrito.");
                var producto = await db.Productos.AsNoTracking().SingleAsync(p => p.Id == linea.ProductoId, ct);
                detalles.Add(new DetallePedido { ProductoId = producto.Id, NombreProducto = producto.Nombre, Cantidad = linea.Cantidad, PrecioUnitario = producto.Precio });
            }
            var pedido = new Pedido {
                Codigo = "AF-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12)), ClaveRegistro = solicitud,
                Estado = "Pendiente", FechaRegistro = DateTime.UtcNow, FechaEntregaProgramada = fecha,
                ModalidadEntrega = formulario.ModalidadEntrega,
                DireccionEntrega = formulario.ModalidadEntrega == "Delivery" ? formulario.DireccionEntrega!.Trim() : null,
                Cliente = new Cliente { Nombre = formulario.Nombre.Trim(), Telefono = formulario.Telefono.TrimStart('+'),
                    Correo = string.IsNullOrWhiteSpace(formulario.Correo) ? null : formulario.Correo.Trim() },
                Detalles = detalles,
                Historial = [new EventoPedido { Estado = "Pendiente", Observacion = "Solicitud registrada y existencias reservadas." }]
            };
            db.Pedidos.Add(pedido);
            await db.SaveChangesAsync(ct);
            await transaccion.CommitAsync(ct);
            return pedido.Codigo;
        }
        catch (DbUpdateException) when (solicitud.HasValue)
        {
            await transaccion.RollbackAsync(ct);
            await transaccion.DisposeAsync();
            db.ChangeTracker.Clear();
            var codigo = await db.Pedidos.AsNoTracking().Where(p => p.ClaveRegistro == solicitud).Select(p => p.Codigo).SingleOrDefaultAsync(ct);
            if (codigo is not null) return codigo;
            throw;
        }
        catch
        {
            await transaccion.RollbackAsync(ct); db.ChangeTracker.Clear(); throw;
        }
    }
}
public static class HoraLima
{
    public static TimeZoneInfo Zona => TimeZoneInfo.FindSystemTimeZoneById(OperatingSystem.IsWindows() ? "SA Pacific Standard Time" : "America/Lima");
    public static DateTime Local(DateTime fecha) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(fecha, DateTimeKind.Utc), Zona);
    public static DateTime Utc(DateTime fecha) => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(fecha, DateTimeKind.Unspecified), Zona);
}
