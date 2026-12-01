# Validación de la entrega final

Fecha: 30 de noviembre de 2026.

## Resultados ejecutados

- Compilación Release del sistema y del ejecutable de simulaciones: correcta.
- Suite automatizada: 61 aprobadas, 0 fallidas y 0 omitidas. Incluye 25 casos nuevos.
- Migración: modelo sin cambios pendientes. El SQL incremental del paquete se aplicó dos veces en una base temporal con un pedido anterior y conservó sus datos.
- SQL Server SQLEXPRESS: seis simulaciones aprobadas, incluidas competencia por la última unidad, confirmación repetida concurrente, reversión completa y entrega.
- Recuperación local: BACKUP con CHECKSUM, VERIFYONLY y RESTORE en otra base, con igualdad de la huella de los datos de las ocho tablas de negocio. Las bases temporales se eliminaron al terminar.
- Navegador Chrome: recorrido de carrito, confirmación, administración y consulta del cliente. Sin errores JavaScript registrados. Confirmación y seguimiento con ancho de documento de 390 píxeles para un área visible de 390 píxeles.
- Publicación: ZIP generado, web.config de IIS y ensamblado presentes. SQL y resultados separados del contenido público. appsettings.Development.json excluido.

Los archivos `pruebas.trx` y `sqlserver.log` se encuentran en `artifacts/entrega-final/resultados`. Las capturas locales se entregan en el paquete de evidencias y utilizan datos ficticios.

## Publicación y alcance verificado

GitHub Actions #21 terminó correctamente y generó los artefactos web y de validación. El responsable confirmó la actualización manual en MonsterASP.NET y el funcionamiento del sitio; también retiró el ZIP público. La ruta /Carrito devolvió HTTP 200 en la comprobación final de acceso.

Las pruebas de recuperación corresponden a SQL Server local. Las evidencias distinguen los recorridos locales, la simulación remota anterior y la confirmación del responsable de la actualización, sin atribuir mediciones comerciales o de carga.

Ejecución remota comprobada: https://github.com/eduardo-19007/alma-floral/actions/runs/46557328207
