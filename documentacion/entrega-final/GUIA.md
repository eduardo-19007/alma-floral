# Entrega final de Alma Floral

## Cambios implementados

- Carrito por sesión con hasta 20 productos distintos. Las existencias se reservan al confirmar, dentro de una transacción. Si una línea falla, no se registra un pedido parcial.
- Confirmación que toma los precios del servidor, solicita revisar cambios de precio y evita repetir un pedido al reenviar la misma confirmación.
- Nombre y precio de cada producto conservados en el detalle del pedido. Los pedidos anteriores mantienen sus datos y usan el nombre actual cuando todavía no tenían una copia del nombre.
- Historial de estados con fecha, responsable y observación. El cliente ve estado y fecha; el personal autorizado ve también los datos internos. No se inventa historial para pedidos anteriores a esta actualización.
- Búsqueda, filtros y paginación de 20 registros en productos, pedidos y postventa. Los límites de fechas corresponden a días de Lima.
- Fotografías PNG o JPEG de hasta 2 MB, 6000 píxeles por dimensión y 20 megapíxeles. Se comprueba la estructura admitida y se guarda el archivo en una tabla separada. Esto no sustituye un análisis antivirus. Utilizar fotografías propias o autorizadas.
- Indicadores de inventario, estados y atención pendiente. El importe de productos entregados no representa pagos cobrados, ganancias ni gastos de entrega.

El carrito es temporal: vence tras dos horas sin actividad y se pierde al reiniciar la aplicación. Los pedidos confirmados y sus reservas permanecen en SQL Server.

## Verificar el código

Desde la raíz del repositorio, con .NET 10:

```powershell
dotnet test .\tests\AlmaFloral.Web.Tests\AlmaFloral.Web.Tests.csproj --configuration Release
```

Las pruebas usan SQLite temporal para comprobar formularios, autorización, reservas, cancelación, entrega, precios, fotografías y privacidad. Las carreras entre conexiones y el respaldo físico necesitan además SQL Server real.

## Simulaciones con SQL Server

```powershell
dotnet run --project .\tests\AlmaFloral.Simulaciones.SqlServer\AlmaFloral.Simulaciones.SqlServer.csproj --configuration Release
```

El programa usa por defecto SQLEXPRESS local con autenticación integrada. Para un servidor de pruebas diferente, establecer `ALMAFLORAL_SQLSERVER_PRUEBAS` como variable de entorno privada. Se requieren permisos para crear bases temporales, respaldar y restaurar; no utilizar la cuenta de producción de MonsterASP.

Se crean bases con nombres únicos y datos ficticios. Se comprueban actualización desde la migración anterior, competencia por la última unidad, confirmaciones simultáneas repetidas, reversión completa de reservas y entrega. Después se ejecutan BACKUP con CHECKSUM, VERIFYONLY y RESTORE en otra base; se comparan los datos de las ocho tablas. Las bases temporales se eliminan al terminar. El archivo de respaldo de prueba queda en el directorio de respaldos del servidor. Una salida fallida no constituye evidencia de recuperación satisfactoria.

El flujo de GitHub Actions incluye estas comprobaciones en un contenedor temporal de SQL Server. Su resultado solo puede afirmarse cuando la ejecución remota termine correctamente.

## Preparar la actualización

```powershell
.\scripts\Preparar-EntregaFinal.ps1 -ValidarSqlServer
```

El script ejecuta pruebas, verifica que el modelo tenga migración, aplica dos veces el SQL incremental en una base temporal para comprobar su idempotencia, ejecuta las seis simulaciones SQL y genera en `artifacts/entrega-final` un ZIP web, el SQL incremental y una copia de esta guía. Requiere SQLEXPRESS iniciado y permisos para las bases temporales. El SQL y los resultados quedan fuera del ZIP público. El paquete no incluye credenciales de desarrollo. Sin `-ValidarSqlServer` prepara el ZIP omitiendo únicamente esa simulación.

## Actualizar MonsterASP manualmente

1. Conservar el ZIP de la versión actualmente publicada y crear un respaldo de la base desde el panel. Comprobar que se pueda descargar o restaurar antes de continuar.
2. Detener temporalmente el sitio. No aceptar nuevos pedidos durante el cambio de esquema y archivos.
3. Importar únicamente `actualizar-entrega-final.sql` en la base existente. No importar otra vez el script inicial ni eliminar tablas. Esta actualización parte de `20261121014654_AgregarAdministracionYPostventa` y agrega columnas, índices y dos tablas. Si faltan migraciones anteriores, detenerse y revisar el estado antes de ejecutarla.
4. Confirmar que la importación terminó sin errores. Las tablas nuevas son `EventoPedido` y `FotoProducto`; se conservan clientes, pedidos, postventa, productos y usuarios.
5. Subir el ZIP a la raíz del sitio `/wwwroot` y extraer allí su contenido. `web.config` y `AlmaFloral.Web.dll` deben quedar directamente en esa raíz. La carpeta de recursos `/wwwroot/wwwroot` es normal dentro de una publicación ASP.NET Core.
6. Conservar las variables `ASPNETCORE_ENVIRONMENT=Production`, `AllowedHosts` y `ConnectionStrings__AlmaFloral` con la conexión interna del hosting. No pegar contraseñas en GitHub ni en el informe. Mantener HTTPS y su redirección habilitados.
7. Retirar del directorio público el ZIP y cualquier archivo SQL. Reiniciar el sitio.
8. Ejecutar las simulaciones manuales siguientes y guardar capturas reales con la dirección visible.

La migración no se ejecuta automáticamente al iniciar el sitio. No usar la migración Down como recuperación de datos: elimina las estructuras nuevas. Para volver a una versión anterior, coordinar la restauración del respaldo y del paquete anterior, considerando los pedidos registrados después del respaldo.

## Simulaciones manuales para la exposición

| Caso | Acción | Resultado esperado |
| --- | --- | --- |
| Pedido múltiple | Añadir dos productos, cambiar cantidades y confirmar | Un código, dos detalles, total correcto y reservas por producto |
| Precio actualizado | Abrir confirmación, editar el precio desde administración y confirmar | Se solicita revisar el nuevo resumen antes de registrar |
| Falta de existencias | Agotar una línea antes de confirmar el carrito | Ninguna reserva parcial ni pedido incompleto |
| Cancelación | Cancelar otro pedido todavía pendiente | Reservas liberadas; stock físico intacto |
| Entrega | Avanzar Pendiente → En preparación → Listo → Entregado | Stock físico descontado una sola vez y reserva liberada |
| Trazabilidad | Consultar el mismo pedido como administrador y cliente | Observaciones y responsables internos solo para el administrador |
| Postventa | Registrar consulta, atender y cerrar con respuesta y acuerdo | El cliente consulta la resolución con código y teléfono |
| Fotografía | Cargar PNG/JPEG y después un archivo de texto renombrado | Imagen válida visible; archivo falso rechazado sin cambiar el producto |
| Filtros | Buscar por código, filtrar estado y fechas y cambiar página | Resultados y navegación conservan los criterios |
| Móvil | Repetir carrito y consulta a 390 píxeles de ancho | Controles utilizables y sin desbordamiento horizontal |

Estas operaciones son simulaciones académicas; no acreditan cobros ni entregas físicas reales. Registrar fecha, datos de prueba, resultado observado y captura para cada caso, sin mostrar credenciales.

## Ayuda del proveedor

- [Crear y descargar respaldo MSSQL](https://help.monsterasp.net/databases/mssql/backup)
- [Importar el SQL incremental](https://help.monsterasp.net/databases/mssql/import-sql-file)
- [Subir y extraer el ZIP web](https://help.monsterasp.net/websites/deploy/zip-file)
- [Restaurar una copia si hace falta recuperar](https://help.monsterasp.net/databases/mssql/restore)

Consultar [VALIDACION.md](VALIDACION.md) para distinguir los resultados locales comprobados de los pasos pendientes en el alojamiento.
