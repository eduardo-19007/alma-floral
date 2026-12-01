using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AlmaFloral.Web.Data;
using AlmaFloral.Web.Models;
using AlmaFloral.Web.Services;
using AlmaFloral.Web.ViewModels;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

// All data is synthetic. The connection's database is always replaced by a unique test name.
var conexion=Environment.GetEnvironmentVariable("ALMAFLORAL_SQLSERVER_PRUEBAS")
    ?? $"Server={Environment.MachineName}\\SQLEXPRESS;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;";
var configuracion=new SqlConnectionStringBuilder(conexion){InitialCatalog="master",Pooling=false,ConnectTimeout=15};
var sufijo=Guid.NewGuid().ToString("N");
var original="AlmaFloral_Sim_"+sufijo;
var restaurada="AlmaFloral_Rec_"+sufijo;
var creada=false;var huboRestauracion=false;
var resultados=new List<string>();
var indiceScript=Array.IndexOf(args,"--script");
var script=indiceScript>=0&&indiceScript+1<args.Length?await File.ReadAllTextAsync(args[indiceScript+1]):null;
AlmaFloralDbContext Abrir(string nombre)
{
    var c=new SqlConnectionStringBuilder(conexion){InitialCatalog=nombre,ConnectTimeout=15};
    return new(new DbContextOptionsBuilder<AlmaFloralDbContext>().UseSqlServer(c.ConnectionString,o=>o.CommandTimeout(120)).Options);
}
void Verificar(bool condicion,string mensaje){if(!condicion)throw new InvalidOperationException(mensaje);}
void Correcto(string mensaje){resultados.Add(mensaje);Console.WriteLine("CORRECTO: "+mensaje);}
DatosEntregaViewModel Contacto()=>new(){Nombre="Simulación SQL Server",Telefono="999123456",ModalidadEntrega="Recojo",FechaEntregaProgramada=DateTime.UtcNow.AddDays(2)};
async Task<Dictionary<string,object>> Instantanea(AlmaFloralDbContext db)
{
    var datos=new Dictionary<string,object>{
        ["productos"]=await db.Productos.AsNoTracking().OrderBy(p=>p.Id).Select(p=>new{p.Id,p.Nombre,p.Precio,p.StockFisico,p.StockReservado,p.Activo,p.FotoVersion}).ToListAsync(),
        ["clientes"]=await db.Clientes.AsNoTracking().OrderBy(c=>c.ClienteId).ToListAsync(),
        ["pedidos"]=await db.Pedidos.AsNoTracking().OrderBy(p=>p.PedidoId).Select(p=>new{p.PedidoId,p.ClienteId,p.Codigo,p.Estado,p.FechaRegistro,p.FechaEntregaProgramada,p.ModalidadEntrega,p.DireccionEntrega,p.ClaveRegistro}).ToListAsync(),
        ["detalles"]=await db.DetallesPedido.AsNoTracking().OrderBy(d=>d.DetallePedidoId).Select(d=>new{d.DetallePedidoId,d.PedidoId,d.ProductoId,d.NombreProducto,d.Cantidad,d.PrecioUnitario}).ToListAsync(),
        ["historial"]=await db.EventosPedido.AsNoTracking().OrderBy(h=>h.EventoPedidoId).Select(h=>new{h.EventoPedidoId,h.PedidoId,h.Estado,h.EstadoAnterior,h.Fecha,h.UsuarioId,h.Observacion}).ToListAsync(),
        ["usuarios"]=await db.Usuarios.AsNoTracking().OrderBy(u=>u.UsuarioId).ToListAsync(),
        ["postventa"]=await db.CasosPostventa.AsNoTracking().OrderBy(c=>c.CasoPostventaId).Select(c=>new{c.CasoPostventaId,c.PedidoId,c.UsuarioId,c.Tipo,c.Descripcion,c.Estado,c.FechaApertura,c.FechaCierre,c.Respuesta,c.Acuerdo}).ToListAsync(),
        ["fotografias"]=await db.FotosProducto.AsNoTracking().OrderBy(f=>f.ProductoId).Select(f=>new{f.ProductoId,f.Tipo,f.Datos}).ToListAsync()
    };
    return datos;
}
async Task<string> Huella(AlmaFloralDbContext db)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(await Instantanea(db)))));
async Task<SqlCommand> Comando(SqlConnection c,string texto){if(c.State!=System.Data.ConnectionState.Open)await c.OpenAsync();return new SqlCommand(texto,c){CommandTimeout=120};}
try
{
    await using var db=Abrir(original);
    // Upgrade from the previous release with a real pre-existing order and reservation.
    await db.GetService<IMigrator>().MigrateAsync("20261121014654_AgregarAdministracionYPostventa");creada=true;
    await db.Database.ExecuteSqlRawAsync("""
        INSERT INTO Cliente (Nombre,Telefono,Correo) VALUES (N'Cliente anterior',N'999111222',NULL);
        DECLARE @cliente int=SCOPE_IDENTITY();
        INSERT INTO Pedido (ClienteId,Codigo,FechaRegistro,Estado,ModalidadEntrega,DireccionEntrega,FechaEntregaProgramada)
        VALUES (@cliente,'AF-000000000000000000000001',SYSUTCDATETIME(),'Pendiente','Recojo',NULL,DATEADD(day,2,SYSUTCDATETIME()));
        DECLARE @pedido int=SCOPE_IDENTITY();
        INSERT INTO DetallePedido (PedidoId,ProductoId,Cantidad,PrecioUnitario) VALUES (@pedido,1,1,85);
        UPDATE Producto SET StockReservado=1 WHERE ProductoId=1;
        """);
    if(script is null)await db.Database.MigrateAsync();
    else
    {
        // Conservar la misma conexión para los lotes GO y su transacción SQL.
        await db.Database.OpenConnectionAsync();
        try
        {
            for(var repeticion=0;repeticion<2;repeticion++)
                foreach(var lote in Regex.Split(script,@"^\s*GO\s*(?:--[^\r\n]*)?$",RegexOptions.Multiline|RegexOptions.IgnoreCase))
                    if(!string.IsNullOrWhiteSpace(lote))await db.Database.ExecuteSqlRawAsync(lote);
        }
        finally{await db.Database.CloseConnectionAsync();}
    }
    Verificar(await db.Pedidos.CountAsync()==1&&await db.DetallesPedido.CountAsync()==1,"La actualización alteró datos previos.");
    Verificar(await db.Productos.Where(p=>p.Id==1).Select(p=>p.StockReservado).SingleAsync()==1,"Se alteró la reserva previa.");
    Verificar(await db.EventosPedido.CountAsync()==0,"No se deben inventar eventos históricos.");
    Correcto("Migración desde la versión anterior conserva pedido, detalle y reserva.");
    await new GestionService(db).CambiarEstadoAsync(await db.Pedidos.Select(p=>p.PedidoId).SingleAsync(),"Cancelado");

    var usuario=new Usuario{Nombre="Responsable de simulación",Correo="simulacion@prueba.test",HashContrasena="Cuenta de prueba sin ingreso habilitado"};
    db.Usuarios.Add(usuario);await db.SaveChangesAsync();
    var codigo=await new PedidoService(db).RegistrarCarritoAsync(Contacto(),[new(1,2),new(2,1)]);
    var id=await db.Pedidos.Where(p=>p.Codigo==codigo).Select(p=>p.PedidoId).SingleAsync();
    foreach(var estado in new[]{"En preparación","Listo","Entregado"})await new GestionService(db).CambiarEstadoAsync(id,estado,usuarioId:usuario.UsuarioId,observacion:"Simulación de estado en SQL Server");
    Verificar(await db.Productos.Where(p=>p.Id==1).Select(p=>p.StockFisico).SingleAsync()==8,"Descuento incorrecto de rosas.");
    Verificar(await db.Productos.Where(p=>p.Id==2).Select(p=>p.StockFisico).SingleAsync()==4,"Descuento incorrecto de orquídeas.");
    try{await new GestionService(db).CambiarEstadoAsync(id,"Entregado");throw new InvalidOperationException("Se aceptó una entrega duplicada.");}catch(ValidationException){}
    Correcto("Pedido múltiple entregado con historial; una segunda entrega se rechaza.");

    await db.Productos.Where(p=>p.Id==3).ExecuteUpdateAsync(s=>s.SetProperty(p=>p.StockFisico,1));
    var puerta=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var listos=0;
    async Task<bool> ReservarUltima()
    {
        await using var contexto=Abrir(original);if(Interlocked.Increment(ref listos)==2)puerta.SetResult();await puerta.Task;
        try{await new PedidoService(contexto).RegistrarCarritoAsync(Contacto(),[new(3,1)]);return true;}catch(ValidationException){return false;}
    }
    var concurrentes=await Task.WhenAll(ReservarUltima(),ReservarUltima());
    Verificar(concurrentes.Count(x=>x)==1,"Dos solicitudes reservaron la última unidad.");
    Verificar(await db.Productos.Where(p=>p.Id==3).Select(p=>p.StockReservado).SingleAsync()==1,"Reserva concurrente inconsistente.");
    Correcto("Dos conexiones simultáneas disputan la última unidad: sólo una reserva se confirma.");

    var antes=await db.Pedidos.CountAsync();
    try{await new PedidoService(db).RegistrarCarritoAsync(Contacto(),[new(1,1),new(3,1)]);throw new InvalidOperationException("Se aceptó stock insuficiente.");}catch(ValidationException){}
    Verificar(await db.Pedidos.CountAsync()==antes&&await db.Productos.Where(p=>p.Id==1).Select(p=>p.StockReservado).SingleAsync()==0,"No se revirtió la reserva parcial.");
    Correcto("Fallo del segundo producto revierte todas las reservas y evita un pedido parcial.");

    var solicitud=Guid.NewGuid();
    async Task<string> Duplicar(){await using var contexto=Abrir(original);return await new PedidoService(contexto).RegistrarCarritoAsync(Contacto(),[new(1,1)],solicitud);}
    var duplicados=await Task.WhenAll(Duplicar(),Duplicar());
    Verificar(duplicados[0]==duplicados[1]&&await db.Pedidos.CountAsync(p=>p.ClaveRegistro==solicitud)==1,"La solicitud duplicada produjo dos pedidos.");
    Verificar(await db.Productos.Where(p=>p.Id==1).Select(p=>p.StockReservado).SingleAsync()==1,"La solicitud duplicada produjo dos reservas.");
    Correcto("Confirmaciones concurrentes de la misma solicitud conservan un pedido y una reserva.");

    var gestion=new GestionService(db);
    var caso=await gestion.AbrirCasoAsync(new(){Codigo=codigo,Telefono="999123456",Tipo="Consulta",Descripcion="Consulta para verificar recuperación."});
    await gestion.AtenderCasoAsync(new(){Id=caso,Estado="En atención"},usuario.UsuarioId);
    await gestion.AtenderCasoAsync(new(){Id=caso,Estado="Cerrado",Respuesta="Respuesta de simulación",Acuerdo="Acuerdo de simulación"},usuario.UsuarioId);
    await new FotoProductoService(db).GuardarAsync(1,(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRZkAAAAASUVORK5CYII="),"image/png"),false,default);
    db.ChangeTracker.Clear();var huella=await Huella(db);

    // Backup and restore are executed on the server, including when SQL Server runs in a CI container.
    await using var master=new SqlConnection(configuracion.ConnectionString);await master.OpenAsync();
    using var rutas=await Comando(master,"SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(4000)),CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(4000))");
    string respaldoDir,datosDir;
    await using(var lector=await rutas.ExecuteReaderAsync()){await lector.ReadAsync();respaldoDir=lector.IsDBNull(0)?"":lector.GetString(0);datosDir=lector.GetString(1);}
    if(string.IsNullOrEmpty(respaldoDir))respaldoDir=datosDir;
    var separador=datosDir.Contains('\\')?"\\":"/";
    string Unir(string directorio,string archivo)=>directorio.TrimEnd('/','\\')+separador+archivo;
    var archivo=Unir(respaldoDir,original+".bak");
    using(var backup=await Comando(master,$"BACKUP DATABASE [{original}] TO DISK=@archivo WITH COPY_ONLY, INIT, CHECKSUM"))
    {backup.Parameters.AddWithValue("@archivo",archivo);await backup.ExecuteNonQueryAsync();}
    using(var verificar=await Comando(master,"RESTORE VERIFYONLY FROM DISK=@archivo WITH CHECKSUM"))
    {verificar.Parameters.AddWithValue("@archivo",archivo);await verificar.ExecuteNonQueryAsync();}
    var archivos=new List<(string Nombre,string Tipo)>();
    using(var listado=await Comando(master,"RESTORE FILELISTONLY FROM DISK=@archivo"))
    {listado.Parameters.AddWithValue("@archivo",archivo);await using var lector=await listado.ExecuteReaderAsync();while(await lector.ReadAsync())archivos.Add((lector.GetString(lector.GetOrdinal("LogicalName")),lector.GetString(lector.GetOrdinal("Type"))));}
    using(var restaurar=await Comando(master,$"RESTORE DATABASE [{restaurada}] FROM DISK=@archivo WITH CHECKSUM, "+string.Join(", ",archivos.Select((a,i)=>$"MOVE @logico{i} TO @destino{i}"))))
    {
        restaurar.Parameters.AddWithValue("@archivo",archivo);
        for(var i=0;i<archivos.Count;i++){restaurar.Parameters.AddWithValue("@logico"+i,archivos[i].Nombre);restaurar.Parameters.AddWithValue("@destino"+i,Unir(datosDir,restaurada+"_"+i+(archivos[i].Tipo=="L"?".ldf":".mdf")));}
        await restaurar.ExecuteNonQueryAsync();huboRestauracion=true;
    }
    await using(var copia=Abrir(restaurada))Verificar(huella==await Huella(copia),"La base restaurada no coincide con la original.");
    Correcto("Respaldo con checksum restaurado en otra base: coinciden productos, pedidos, detalles, historial, usuarios, postventa y fotografías.");
    Console.WriteLine(JsonSerializer.Serialize(new{Resultado="Correcto",Simulaciones=resultados.Count,BaseTemporal=original,BaseRestaurada=restaurada,Respaldo=archivo,Huella=huella}));
}
finally
{
    // Only the exact, process-generated databases can be removed. Existing application databases are never selected.
    SqlConnection.ClearAllPools();
    if(huboRestauracion){await using var copia=Abrir(restaurada);await copia.Database.EnsureDeletedAsync();}
    if(creada){await using var temporal=Abrir(original);await temporal.Database.EnsureDeletedAsync();}
}
