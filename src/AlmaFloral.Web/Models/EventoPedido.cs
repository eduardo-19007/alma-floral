using System.ComponentModel.DataAnnotations;
namespace AlmaFloral.Web.Models;
public class EventoPedido
{
    public int EventoPedidoId { get; set; }
    public int PedidoId { get; set; }
    public Pedido Pedido { get; set; } = null!;
    [StringLength(20)] public string? EstadoAnterior { get; set; }
    [Required, StringLength(20)] public string Estado { get; set; } = "Pendiente";
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
    public int? UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    [StringLength(500)] public string? Observacion { get; set; }
}
