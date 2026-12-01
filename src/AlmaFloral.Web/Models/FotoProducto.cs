using System.ComponentModel.DataAnnotations;
namespace AlmaFloral.Web.Models;
public class FotoProducto
{
    public int ProductoId { get; set; }
    public Producto Producto { get; set; } = null!;
    [Required, MaxLength(2097152)] public byte[] Datos { get; set; } = [];
    [Required, StringLength(10)] public string Tipo { get; set; } = "image/jpeg";
}
