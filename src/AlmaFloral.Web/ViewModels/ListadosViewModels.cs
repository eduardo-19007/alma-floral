using AlmaFloral.Web.Models;
namespace AlmaFloral.Web.ViewModels;
public class FiltroListado
{
    public string? Buscar { get; set; }
    public string? Estado { get; set; }
    public DateTime? Desde { get; set; }
    public DateTime? Hasta { get; set; }
    public int Pagina { get; set; }=1;
}
public class ListadoViewModel<T>
{
    public List<T> Elementos { get; set; }=[];
    public FiltroListado Filtro { get; set; }=new();
    public int Total { get; set; }
    public int Paginas => Math.Max(1,(Total+19)/20);
    public string[] Estados { get; set; }=[];
}
public class ResumenAdministracionViewModel
{
    public int Productos { get; set; }
    public int PedidosPendientes { get; set; }
    public int CasosAbiertos { get; set; }
    public int Entregados { get; set; }
    public int Cancelados { get; set; }
    public decimal ImporteEntregado { get; set; }
    public Dictionary<string,int> Estados { get; set; }=[];
    public List<Producto> StockBajo { get; set; }=[];
}
