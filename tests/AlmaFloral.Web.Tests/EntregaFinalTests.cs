using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text.RegularExpressions;
using AlmaFloral.Web.Data;
using AlmaFloral.Web.Models;
using AlmaFloral.Web.Services;
using AlmaFloral.Web.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AlmaFloral.Web.Tests;

public class EntregaFinalTests
{
    private static DatosEntregaViewModel Contacto() => new() {
        Nombre="Cliente de demostración",Telefono="999123456",ModalidadEntrega="Recojo",
        FechaEntregaProgramada=DateTime.UtcNow.AddDays(2)
    };
    private static readonly byte[] Png=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRZkAAAAASUVORK5CYII=");
    private static string Campo(string html,string nombre) => WebUtility.HtmlDecode(Regex.Match(html,$"name=\"{nombre}\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
    private static async Task<HttpResponseMessage> Post(HttpClient c,string ruta,Dictionary<string,string> campos)
    {
        var html=await c.GetStringAsync(ruta=="/Cuenta/Ingresar"?ruta:"/Carrito");
        // The catalog always contains antiforgery forms, including when the cart is empty.
        if(string.IsNullOrEmpty(Campo(html,"__RequestVerificationToken")))html=await c.GetStringAsync("/Catalogo");
        campos["__RequestVerificationToken"]=Campo(html,"__RequestVerificationToken");
        return await c.PostAsync(ruta,new FormUrlEncodedContent(campos));
    }
    private static HttpClient Cliente(AplicacionPruebas f)=>f.CreateClient(new(){BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
    private static async Task<Usuario> Administrador(AlmaFloralDbContext db)
    {
        var u=new Usuario{Nombre="Responsable interno",Correo="final@prueba.test"};
        u.HashContrasena=new PasswordHasher<Usuario>().HashPassword(u,"ClaveFinal-Prueba2026!");
        db.Usuarios.Add(u);await db.SaveChangesAsync();return u;
    }
    private static async Task Ingresar(HttpClient c) => Assert.Equal(HttpStatusCode.Redirect,(await Post(c,"/Cuenta/Ingresar",new(){["Correo"]="final@prueba.test",["Contrasena"]="ClaveFinal-Prueba2026!"})).StatusCode);

    [Fact]
    public async Task Multiproducto_ConservaPreciosNombresYReservaCadaProducto()
    {
        await using var f=new AplicacionPruebas();using var scope=f.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>();
        await new PedidoService(db).RegistrarCarritoAsync(Contacto(),[new(1,2),new(2,1)]);
        db.ChangeTracker.Clear();var pedido=await db.Pedidos.Include(p=>p.Detalles).Include(p=>p.Historial).SingleAsync();
        Assert.Equal(290m,pedido.Detalles.Sum(d=>d.Subtotal));Assert.Equal(2,pedido.Detalles.Count);
        Assert.Equal("Pendiente",Assert.Single(pedido.Historial).Estado);
        await db.Productos.Where(p=>p.Id==1).ExecuteUpdateAsync(s=>s.SetProperty(p=>p.Nombre,"Nombre nuevo").SetProperty(p=>p.Precio,99m));
        var detalle=await db.DetallesPedido.AsNoTracking().SingleAsync(d=>d.ProductoId==1);
        Assert.Equal("Ramo de rosas",detalle.NombreProducto);Assert.Equal(85m,detalle.PrecioUnitario);
        Assert.Equal(2,await db.Productos.Where(p=>p.Id==1).Select(p=>p.StockReservado).SingleAsync());
        Assert.Equal(1,await db.Productos.Where(p=>p.Id==2).Select(p=>p.StockReservado).SingleAsync());
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ProductoHttp_CargaFotografiaORechazaArchivoSinModificarProducto(bool valida)
    {
        await using var f=new AplicacionPruebas();
        using(var scope=f.Services.CreateScope())await Administrador(scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>());
        using var c=Cliente(f);await Ingresar(c);
        var html=await c.GetStringAsync("/Administracion/Producto/1");
        using var formulario=new MultipartFormDataContent();
        foreach(var par in new Dictionary<string,string>{["Id"]="1",["Nombre"]="Rosas con fotografía",["Descripcion"]="Descripción actualizada",["Precio"]="85",["StockFisico"]="10",["Activo"]="true",["__RequestVerificationToken"]=Campo(html,"__RequestVerificationToken")})
            formulario.Add(new StringContent(par.Value),par.Key);
        formulario.Add(new ByteArrayContent(valida?Png:System.Text.Encoding.UTF8.GetBytes("<script>archivo falso</script>")),"FotoNueva","foto.png");
        var respuesta=await c.PostAsync("/Administracion/Producto",formulario);
        Assert.Equal(valida?HttpStatusCode.Redirect:HttpStatusCode.OK,respuesta.StatusCode);
        using var verificar=f.Services.CreateScope();var db=verificar.ServiceProvider.GetRequiredService<AlmaFloralDbContext>();
        Assert.Equal(valida?1:0,await db.FotosProducto.CountAsync());
        Assert.Equal(valida?"Rosas con fotografía":"Ramo de rosas",(await db.Productos.FindAsync(1))!.Nombre);
    }
    [Fact]
    public async Task CarritoHttp_RechazaMutacionSinAntifalsificacion()
    {
        await using var f=new AplicacionPruebas();using var c=Cliente(f);
        Assert.Equal(HttpStatusCode.BadRequest,(await c.PostAsync("/Carrito/Agregar",new FormUrlEncodedContent(new Dictionary<string,string>{["productoId"]="1",["cantidad"]="1"}))).StatusCode);
    }
    [Theory]
    [InlineData(3,1)]
    [InlineData(2,6)]
    [InlineData(9999,1)]
    public async Task Multiproducto_FalloSegundoProducto_RevierteTodaLaOperacion(int producto,int cantidad)
    {
        await using var f=new AplicacionPruebas();using var scope=f.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>();
        await Assert.ThrowsAsync<ValidationException>(()=>new PedidoService(db).RegistrarCarritoAsync(Contacto(),[new(1,2),new(producto,cantidad)]));
        Assert.Equal(0,await db.Pedidos.CountAsync());Assert.Equal(0,await db.Clientes.CountAsync());Assert.Equal(0,await db.EventosPedido.CountAsync());
        Assert.All(await db.Productos.AsNoTracking().ToListAsync(),p=>Assert.Equal(0,p.StockReservado));
        // A failed operation must not poison a subsequent save in the same scope.
        await new PedidoService(db).RegistrarCarritoAsync(Contacto(),[new(1,1)]);
        Assert.Equal(1,await db.Pedidos.CountAsync());
    }
    [Fact]
    public async Task Multiproducto_RechazaLineasDuplicadasYCarritoVacio()
    {
        await using var f=new AplicacionPruebas();using var scope=f.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>();var s=new PedidoService(db);
        await Assert.ThrowsAsync<ValidationException>(()=>s.RegistrarCarritoAsync(Contacto(),[]));
        await Assert.ThrowsAsync<ValidationException>(()=>s.RegistrarCarritoAsync(Contacto(),[new(1,1),new(1,1)]));
        Assert.Equal(0,await db.Pedidos.CountAsync());
    }
    [Fact]
    public async Task PrecioCambiaAntesDeReservar_NoCreaPedidoNiReservas()
    {
        await using var f=new AplicacionPruebas();using var scope=f.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>();
        await Assert.ThrowsAsync<ValidationException>(()=>new PedidoService(db).RegistrarCarritoAsync(Contacto(),[new(1,2,85m),new(2,1,110m)]));
        Assert.Equal(0,await db.Pedidos.CountAsync());Assert.Equal(0,await db.Productos.Where(p=>p.Id==1).Select(p=>p.StockReservado).SingleAsync());
    }
    [Fact]
    public async Task SolicitudRepetida_ConservaUnSoloPedidoYReserva()
    {
        await using var f=new AplicacionPruebas();using var scope=f.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>();var s=new PedidoService(db);var clave=Guid.NewGuid();
        var a=await s.RegistrarCarritoAsync(Contacto(),[new(1,2),new(2,1)],clave);
        Assert.Equal(a,await s.RegistrarCarritoAsync(Contacto(),[new(1,2),new(2,1)],clave));
        Assert.Equal(1,await db.Pedidos.CountAsync());Assert.Equal(2,await db.DetallesPedido.CountAsync());Assert.Equal(1,await db.EventosPedido.CountAsync());
        Assert.Equal(2,await db.Productos.Where(p=>p.Id==1).Select(p=>p.StockReservado).SingleAsync());
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Multiproducto_CancelacionYEntrega_AjustanTodasLasLineasUnaSolaVez(bool entregar)
    {
        await using var f=new AplicacionPruebas();using var scope=f.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>();
        var u=await Administrador(db);await new PedidoService(db).RegistrarCarritoAsync(Contacto(),[new(1,2),new(2,1)]);
        var id=await db.Pedidos.Select(p=>p.PedidoId).SingleAsync();var s=new GestionService(db);
        foreach(var estado in entregar?new[]{"En preparación","Listo","Entregado"}:new[]{"Cancelado"})await s.CambiarEstadoAsync(id,estado,usuarioId:u.UsuarioId,observacion:"Registro interno");
        Assert.Equal(entregar?4:2,await db.EventosPedido.CountAsync());
        foreach(var h in await db.EventosPedido.Where(h=>h.EstadoAnterior!=null).ToListAsync())Assert.Equal(u.UsuarioId,h.UsuarioId);
        var productos=await db.Productos.AsNoTracking().OrderBy(p=>p.Id).ToListAsync();
        Assert.Equal(entregar?8:10,productos[0].StockFisico);Assert.Equal(entregar?4:5,productos[1].StockFisico);Assert.All(productos,p=>Assert.Equal(0,p.StockReservado));
        await Assert.ThrowsAsync<ValidationException>(()=>s.CambiarEstadoAsync(id,entregar?"Entregado":"Cancelado"));
        Assert.Equal(entregar?4:2,await db.EventosPedido.CountAsync());
    }
    [Fact]
    public async Task FalloAlLiberarSegundoProducto_ReviertePrimerProductoEstadoEHistorial()
    {
        await using var f=new AplicacionPruebas();using var scope=f.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>();
        await new PedidoService(db).RegistrarCarritoAsync(Contacto(),[new(1,2),new(2,1)]);var id=await db.Pedidos.Select(p=>p.PedidoId).SingleAsync();
        await db.Productos.Where(p=>p.Id==2).ExecuteUpdateAsync(s=>s.SetProperty(p=>p.StockReservado,0));
        await Assert.ThrowsAsync<ValidationException>(()=>new GestionService(db).CambiarEstadoAsync(id,"Cancelado"));
        Assert.Equal("Pendiente",await db.Pedidos.AsNoTracking().Select(p=>p.Estado).SingleAsync());Assert.Equal(1,await db.EventosPedido.CountAsync());
        Assert.Equal(2,await db.Productos.Where(p=>p.Id==1).Select(p=>p.StockReservado).SingleAsync());
    }
    [Fact]
    public async Task HistorialPublico_NoExponeResponsableNiObservacionInterna()
    {
        await using var f=new AplicacionPruebas();string codigo;
        using(var scope=f.Services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>();var u=await Administrador(db);
            codigo=await new PedidoService(db).RegistrarCarritoAsync(Contacto(),[new(1,1)]);
            await new GestionService(db).CambiarEstadoAsync((await db.Pedidos.SingleAsync()).PedidoId,"En preparación",usuarioId:u.UsuarioId,observacion:"Observación privada no mostrar");
        }
        using var c=Cliente(f);var html=await c.GetStringAsync("/Pedidos/Consultar");
        var respuesta=await c.PostAsync("/Pedidos/Consultar",new FormUrlEncodedContent(new Dictionary<string,string>{["Codigo"]=codigo,["Telefono"]="999123456",["__RequestVerificationToken"]=Campo(html,"__RequestVerificationToken")}));
        html=WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());Assert.Contains("Seguimiento del pedido",html);Assert.Contains("En preparación",html);
        Assert.DoesNotContain("Responsable interno",html);Assert.DoesNotContain("Observación privada",html);
    }
    [Fact]
    public async Task CarritoHttp_ConfirmaVariosProductosEIgnoraPrecioEnviadoYRepeticion()
    {
        await using var f=new AplicacionPruebas();using var c=Cliente(f);
        await Post(c,"/Carrito/Agregar",new(){["productoId"]="1",["cantidad"]="2"});await Post(c,"/Carrito/Agregar",new(){["productoId"]="2",["cantidad"]="1"});
        var html=await c.GetStringAsync("/Carrito/Finalizar");var campos=new Dictionary<string,string>{["Solicitud"]=Campo(html,"Solicitud"),["__RequestVerificationToken"]=Campo(html,"__RequestVerificationToken"),["Nombre"]="Cliente HTTP",["Telefono"]="999123456",["ModalidadEntrega"]="Recojo",["FechaEntregaProgramada"]=DateTime.UtcNow.AddDays(2).ToString("yyyy-MM-ddTHH:mm"),["Precio"]="0.01"};
        Assert.False(string.IsNullOrEmpty(campos["Solicitud"]));
        Assert.Equal(HttpStatusCode.Redirect,(await c.PostAsync("/Carrito/Finalizar",new FormUrlEncodedContent(campos))).StatusCode);
        html=await c.GetStringAsync("/Pedidos/Confirmacion");Assert.Contains("290.00",html);
        Assert.Equal(HttpStatusCode.Redirect,(await c.PostAsync("/Carrito/Finalizar",new FormUrlEncodedContent(campos))).StatusCode);
        using var scope=f.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>();
        Assert.Equal(1,await db.Pedidos.CountAsync());Assert.Equal(2,await db.DetallesPedido.CountAsync());Assert.Equal(290m,(await db.DetallesPedido.ToListAsync()).Sum(d=>d.Subtotal));
    }
    [Fact]
    public async Task CarritoHttp_SeparaSesionesYPermiteCambiarYQuitarCantidades()
    {
        await using var f=new AplicacionPruebas();using var a=Cliente(f);using var b=Cliente(f);
        await Post(a,"/Carrito/Agregar",new(){["productoId"]="1",["cantidad"]="2"});
        Assert.Contains("Tu carrito está vacío",WebUtility.HtmlDecode(await b.GetStringAsync("/Carrito")));
        await Post(a,"/Carrito/Actualizar",new(){["productoId"]="1",["cantidad"]="3"});
        Assert.Contains("255.00",await a.GetStringAsync("/Carrito"));
        await Post(a,"/Carrito/Actualizar",new(){["productoId"]="1",["cantidad"]="0"});
        Assert.Contains("Tu carrito está vacío",WebUtility.HtmlDecode(await a.GetStringAsync("/Carrito")));
    }
    [Fact]
    public async Task CarritoHttp_CambioDePrecio_ExigeRevisarAntesDeConfirmar()
    {
        await using var f=new AplicacionPruebas();using var c=Cliente(f);await Post(c,"/Carrito/Agregar",new(){["productoId"]="1",["cantidad"]="1"});
        var html=await c.GetStringAsync("/Carrito/Finalizar");
        using(var scope=f.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>();await db.Productos.Where(p=>p.Id==1).ExecuteUpdateAsync(s=>s.SetProperty(p=>p.Precio,90m));}
        var campos=new Dictionary<string,string>{["Solicitud"]=Campo(html,"Solicitud"),["__RequestVerificationToken"]=Campo(html,"__RequestVerificationToken"),["Nombre"]="Cliente HTTP",["Telefono"]="999123456",["ModalidadEntrega"]="Recojo",["FechaEntregaProgramada"]=DateTime.UtcNow.AddDays(2).ToString("yyyy-MM-ddTHH:mm")};
        var r=await c.PostAsync("/Carrito/Finalizar",new FormUrlEncodedContent(campos));Assert.Equal(HttpStatusCode.OK,r.StatusCode);Assert.Contains("Los precios o las cantidades cambiaron",await r.Content.ReadAsStringAsync());
        using(var scope=f.Services.CreateScope())Assert.Equal(0,await scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>().Pedidos.CountAsync());
        Assert.Equal(HttpStatusCode.Redirect,(await c.PostAsync("/Carrito/Finalizar",new FormUrlEncodedContent(campos))).StatusCode);
    }
    [Fact]
    public async Task Listados_PaginanSinDuplicarYFiltranStockBajo()
    {
        await using var f=new AplicacionPruebas();using var scope=f.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>();
        db.Productos.AddRange(Enumerable.Range(1,43).Select(i=>new Producto{Nombre=$"Prueba {i:D2}",Descripcion="Prueba",Precio=10,StockFisico=4}));await db.SaveChangesAsync();var s=new ConsultasAdministracion(db);
        var primera=await s.ProductosAsync(new(){Buscar="Prueba"},default);var ultima=await s.ProductosAsync(new(){Buscar="Prueba",Pagina=int.MaxValue},default);
        Assert.Equal(43,primera.Total);Assert.Equal(20,primera.Elementos.Count);Assert.Equal(3,ultima.Filtro.Pagina);Assert.Equal(3,ultima.Elementos.Count);
        Assert.Empty(primera.Elementos.Select(p=>p.Id).Intersect(ultima.Elementos.Select(p=>p.Id)));
        var bajas=await s.ProductosAsync(new(){Estado="Stock bajo"},default);Assert.Equal(3,Assert.Single(bajas.Elementos).Id);
    }
    [Fact]
    public async Task FiltroFecha_UtilizaLimitesDelDiaEnLima()
    {
        await using var f=new AplicacionPruebas();using var scope=f.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>();var p=new PedidoService(db);
        var a=await p.RegistrarCarritoAsync(Contacto(),[new(1,1)]);var b=await p.RegistrarCarritoAsync(Contacto(),[new(2,1)]);
        await db.Pedidos.Where(p=>p.Codigo==a).ExecuteUpdateAsync(s=>s.SetProperty(p=>p.FechaRegistro,new DateTime(2026,11,30,4,59,0)));
        await db.Pedidos.Where(p=>p.Codigo==b).ExecuteUpdateAsync(s=>s.SetProperty(p=>p.FechaRegistro,new DateTime(2026,11,30,5,0,0)));
        var r=await new ConsultasAdministracion(db).PedidosAsync(new(){Desde=new(2026,11,30),Hasta=new(2026,11,30)},default);Assert.Equal(b,Assert.Single(r.Elementos).Codigo);
    }
    [Fact]
    public async Task Resumen_ImporteEntregado_NoIncluyePendientesNiCancelados()
    {
        await using var f=new AplicacionPruebas();using var scope=f.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>();var p=new PedidoService(db);var s=new GestionService(db);
        var codigo=await p.RegistrarCarritoAsync(Contacto(),[new(1,2),new(2,1)]);var id=await db.Pedidos.Where(p=>p.Codigo==codigo).Select(p=>p.PedidoId).SingleAsync();
        foreach(var estado in new[]{"En preparación","Listo","Entregado"})await s.CambiarEstadoAsync(id,estado);
        await p.RegistrarCarritoAsync(Contacto(),[new(1,1)]);
        var r=await new ConsultasAdministracion(db).ResumenAsync(default);Assert.Equal(290m,r.ImporteEntregado);Assert.Equal(1,r.Entregados);Assert.Equal(1,r.PedidosPendientes);
    }
    [Fact]
    public async Task Fotografias_ValidanContenidoYLimiteDeCarga()
    {
        var imagen=new FormFile(new MemoryStream(Png),0,Png.Length,"FotoNueva","archivo.png");
        Assert.Equal("image/png",(await FotoProductoService.ValidarAsync(imagen,default)).Tipo);
        var html=System.Text.Encoding.UTF8.GetBytes("<script>alert(1)</script>");
        await Assert.ThrowsAsync<ValidationException>(()=>FotoProductoService.ValidarAsync(new FormFile(new MemoryStream(html),0,html.Length,"FotoNueva","falsa.png"),default));
        await Assert.ThrowsAsync<ValidationException>(()=>FotoProductoService.ValidarAsync(new FormFile(new MemoryStream(),0,2097153,"FotoNueva","grande.jpg"),default));
    }
    [Fact]
    public async Task Fotografia_GuardaReemplazaYQuita_NoPublicaProductoInactivo()
    {
        await using var f=new AplicacionPruebas();
        using(var scope=f.Services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>();await Administrador(db);var s=new FotoProductoService(db);
            await s.GuardarAsync(1,(Png,"image/png"),false,default);Assert.NotNull(await db.Productos.Where(p=>p.Id==1).Select(p=>p.FotoVersion).SingleAsync());
            await s.GuardarAsync(1,(Png,"image/png"),false,default);Assert.Equal(1,await db.FotosProducto.CountAsync());
        }
        using var c=Cliente(f);var r=await c.GetAsync("/Catalogo/Foto/1");Assert.Equal(HttpStatusCode.OK,r.StatusCode);Assert.Equal(Png,await r.Content.ReadAsByteArrayAsync());
        using(var scope=f.Services.CreateScope())await scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>().Productos.Where(p=>p.Id==1).ExecuteUpdateAsync(s=>s.SetProperty(p=>p.Activo,false));
        Assert.Equal(HttpStatusCode.NotFound,(await c.GetAsync("/Catalogo/Foto/1")).StatusCode);
        await Ingresar(c);Assert.Equal(HttpStatusCode.OK,(await c.GetAsync("/Catalogo/Foto/1")).StatusCode);
        using(var scope=f.Services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>();await new FotoProductoService(db).GuardarAsync(1,null,true,default);Assert.Equal(0,await db.FotosProducto.CountAsync());Assert.Null(await db.Productos.Where(p=>p.Id==1).Select(p=>p.FotoVersion).SingleAsync());
        }
    }
    [Theory]
    [InlineData("/Administracion/Productos?Buscar=rosas&Estado=Activo")]
    [InlineData("/Administracion/Pedidos?Estado=Pendiente&Pagina=999")]
    [InlineData("/Administracion/Casos?Estado=Cerrado&Desde=2026-11-01")]
    public async Task FiltrosHttp_ConSesion_RenderizanYConservanProteccion(string ruta)
    {
        await using var f=new AplicacionPruebas();using(var scope=f.Services.CreateScope())await Administrador(scope.ServiceProvider.GetRequiredService<AlmaFloralDbContext>());
        using var c=Cliente(f);Assert.Equal(HttpStatusCode.Redirect,(await c.GetAsync(ruta)).StatusCode);await Ingresar(c);
        var r=await c.GetAsync(ruta);Assert.Equal(HttpStatusCode.OK,r.StatusCode);Assert.Contains("resultados",await r.Content.ReadAsStringAsync());
    }
}
