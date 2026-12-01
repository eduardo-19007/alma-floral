# Alma Floral

Proyecto académico del curso Herramientas de Desarrollo de la
Universidad Tecnológica del Perú.

## Descripción

Alma Floral es un proyecto de sistema web orientado a centralizar
el catálogo de productos, el registro y la gestión de pedidos,
y la atención postventa de una florería.

## Objetivo

Implementar un sistema web para mejorar la gestión de ventas
de Alma Floral mediante la digitalización del catálogo,
los pedidos y el seguimiento de la atención al cliente.

## Integrantes

| Integrante | Responsabilidad principal |
| --- | --- |
| César Sembrera Guevara | Coordinación, análisis y documentación |
| Kennet Eduardo Casani Parado | Backend, base de datos e integración |
| Martín Mijail Pérez Zavaleta | Frontend y diseño de interfaces |
| Nallely Gutierrez Bacas | Calidad, pruebas y análisis de postventa |

La revisión de cambios y la integración del trabajo serán compartidas.

## Funcionalidades implementadas

- Consulta del catálogo digital.
- Registro y consulta de pedidos.
- Administración de productos y existencias.
- Actualización de estados de pedidos.
- Registro y seguimiento de solicitudes postventa.
- Acceso autenticado al panel administrativo.
- Carrito con varios productos, precios verificados y reserva transaccional.
- Historial de estados con observaciones internas protegidas.
- Fotografías de productos, búsqueda, filtros e indicadores.

## Tecnologías

- C# y ASP.NET Core MVC (.NET 10), Entity Framework Core.
- SQL Server Express.
- Visual Studio Code como editor de desarrollo.
- Git y GitHub para el control de versiones.

## Organización de ramas

- main: versiones estables y revisadas.
- develop: integración de los avances del proyecto.
- feature/nombre: desarrollo de funcionalidades específicas.
- docs/nombre: cambios de documentación.

## Planificación

El proyecto comprende 18 semanas, desde el 14 de agosto
hasta el 17 de diciembre de 2026.

## Estado del proyecto

La versión anterior está publicada en MonsterASP.NET. La actualización de
entrega final se prepara localmente con su migración incremental y requiere
publicación manual. No se ejecutan migraciones automáticamente al iniciar.

Consultar [la guía de entrega final](documentacion/entrega-final/GUIA.md)
para ejecutar las pruebas, las simulaciones con SQL Server y preparar el ZIP.
La integración continua valida el código y prepara artefactos; no actualiza
automáticamente el sitio de producción.

Validación local de la entrega final: 61 pruebas automatizadas y seis simulaciones
con SQL Server aprobadas, incluida recuperación de respaldo. El resultado y su
alcance se detallan en [VALIDACION.md](documentacion/entrega-final/VALIDACION.md).

La [ejecución #20 de GitHub Actions](https://github.com/eduardo-19007/alma-floral/actions/runs/46556594417) aprobó la validación y generó los paquetes de esta entrega.
