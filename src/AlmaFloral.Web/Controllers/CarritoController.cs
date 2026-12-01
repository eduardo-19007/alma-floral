using System.ComponentModel.DataAnnotations;
using AlmaFloral.Web.Services;
using AlmaFloral.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
namespace AlmaFloral.Web.Controllers;
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public class CarritoController(CarritoService carrito,PedidoService pedidos,ILogger<CarritoController> logger):Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)=>View(await carrito.ConsultarAsync(ct));
    [HttpPost,ValidateAntiForgeryToken,EnableRateLimiting("formularios")]
    public async Task<IActionResult> Agregar(int productoId,int cantidad=1,CancellationToken ct=default)
    {
        try{await carrito.AgregarAsync(productoId,cantidad,ct);TempData["Mensaje"]="Producto añadido. Las unidades se reservan al confirmar el pedido.";}
        catch(ValidationException e){TempData["Error"]=e.Message;}
        return RedirectToAction(nameof(Index));
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Actualizar(int productoId,int cantidad,CancellationToken ct)
    {
        try{await carrito.ActualizarAsync(productoId,cantidad,ct);}
        catch(ValidationException e){TempData["Error"]=e.Message;}
        return RedirectToAction(nameof(Index));
    }
    [HttpPost,ValidateAntiForgeryToken]
    public IActionResult Vaciar(){carrito.Vaciar();return RedirectToAction(nameof(Index));}
    [HttpGet]
    public async Task<IActionResult> Finalizar(CancellationToken ct)
    {
        var contenido=await carrito.ConsultarAsync(ct);
        if(contenido.Articulos.Count==0)return RedirectToAction(nameof(Index));
        var solicitud=Guid.NewGuid();HttpContext.Session.SetString("Carrito.Solicitud",solicitud.ToString());
        HttpContext.Session.SetString("Carrito.Huella",CarritoService.Huella(contenido));
        ViewData["Carrito"]=contenido;return View(new FinalizarPedidoViewModel{Solicitud=solicitud});
    }
    [HttpPost,ValidateAntiForgeryToken,EnableRateLimiting("formularios")]
    public async Task<IActionResult> Finalizar(FinalizarPedidoViewModel f,CancellationToken ct)
    {
        await HttpContext.Session.LoadAsync(ct);
        if(f.Solicitud.HasValue&&HttpContext.Session.GetString("Carrito.UltimaSolicitud")==f.Solicitud.ToString()
            &&HttpContext.Session.GetString("Carrito.UltimoCodigo") is string anterior)
        {TempData["PedidoCreado"]=anterior;return RedirectToAction("Confirmacion","Pedidos");}
        var contenido=await carrito.ConsultarAsync(ct);ViewData["Carrito"]=contenido;
        if(contenido.Articulos.Count==0){TempData["Error"]="El carrito está vacío o la sesión caducó. Agrega los productos nuevamente.";return RedirectToAction(nameof(Index));}
        if(!f.Solicitud.HasValue||HttpContext.Session.GetString("Carrito.Solicitud")!=f.Solicitud.ToString())
        {TempData["Error"]="La confirmación caducó. Revisa el carrito antes de continuar.";return RedirectToAction(nameof(Index));}
        if(HttpContext.Session.GetString("Carrito.Huella")!=CarritoService.Huella(contenido))
        {ModelState.AddModelError("","Los precios o las cantidades cambiaron. Revisa el resumen actualizado y confirma nuevamente.");HttpContext.Session.SetString("Carrito.Huella",CarritoService.Huella(contenido));return View(f);}
        if(contenido.Articulos.Any(a=>!a.SePuedeReservar))ModelState.AddModelError("","Revisa las cantidades: hay productos sin disponibilidad suficiente.");
        if(!ModelState.IsValid)return View(f);
        try
        {
            var lineas=contenido.Articulos.Select(a=>new LineaCarrito(a.ProductoId,a.Cantidad,a.Precio)).ToList();
            var codigo=await pedidos.RegistrarCarritoAsync(f,lineas,f.Solicitud,ct);
            carrito.Vaciar();HttpContext.Session.SetString("Carrito.UltimaSolicitud",f.Solicitud.ToString()!);
            HttpContext.Session.SetString("Carrito.UltimoCodigo",codigo);TempData["PedidoCreado"]=codigo;
            return RedirectToAction("Confirmacion","Pedidos");
        }
        catch(ValidationException e){ModelState.AddModelError("",e.Message);}
        catch(DbUpdateException e){logger.LogError(e,"Error al registrar el carrito.");ModelState.AddModelError("","No se pudo completar el pedido. Revisa el carrito e inténtalo nuevamente.");}
        ViewData["Carrito"]=await carrito.ConsultarAsync(ct);return View(f);
    }
}
