using System.ComponentModel.DataAnnotations;
namespace AlmaFloral.Web.ViewModels;
public record LineaCarrito(int ProductoId, int Cantidad, decimal? PrecioEsperado = null);
public record ArticuloCarrito(int ProductoId, string Nombre, int Cantidad, decimal Precio, int Disponible, Guid? FotoVersion)
{
    public decimal Subtotal => Cantidad * Precio;
    public bool SePuedeReservar => Disponible >= Cantidad;
}
public class CarritoViewModel
{
    public List<ArticuloCarrito> Articulos { get; set; } = [];
    public decimal Total => Articulos.Sum(a => a.Subtotal);
}
public class FinalizarPedidoViewModel : DatosEntregaViewModel
{
    [Required] public Guid? Solicitud { get; set; }
}
