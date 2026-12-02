# Sistema de Seguimiento de Solicitudes

MANTEN TU VISUAL STUDIO ACTUALIZADO PARA EVITAR PROBLEMAS CON EL FRAMEWORK

Revisa la conexión en el appsettings.json en el proyecto "SolicitudesAPI", solo cambia Server=(nombre de tu servidor).

LA BASE DE DATOS CORRECTA ES LA QUE SE LLAMA "SistemaSolicitudes.bacpac", ignorar las demás al migrar el sistema a otro equipo.

La base de datos la pasé aca es el "SistemaSolicitudes.bacpac", en tu sql server management dale clic derecho a "Databases" luego le das a "import Data-tier application", procura que la base de datos se llame SistemaSolicitudes

Para abrir el sistema es en cualquier navegador en: localhost:7123

## Actualización de la base de datos

Antes de ejecutar esta versión, respalda la base de datos y ejecuta una sola vez
[`Actualizar_Base_De_Datos.sql`](Actualizar_Base_De_Datos.sql) en la base `SistemaSolicitudes`
desde SQL Server Management Studio. Cubre el Módulo 1 y el Módulo 2 (Recursos de Revisión).
El script agrega los campos de prevención, partido judicial y control de
concurrencia, crea las sesiones del Comité y migra los datos planos anteriores sin eliminar ciudad ni columnas históricas.
Crea las tablas de Recursos de Revisión si no existen y agrega las columnas de archivado y bloqueo de PDFs.
Si existen folios duplicados después de quitar espacios, la operación se revierte: corrígelos y ejecuta el script otra vez.
El script recalcula los vencimientos de expedientes activos usando los días inhábiles cargados; no modifica los concluidos.
Las fechas históricas de prevención o contestación que nunca se capturaron no pueden reconstruirse automáticamente.

Si te lanza errores de seguridad para abrir el sistema en visual studio asegúrate de que al descargar el .rar del sistema este desmarcada la opción de "Solo lectura" y este desbloqueado el contenido, esto lo puedes averiguar dándole clic derecho sobre el archivo y en propiedades.

## Estilos con Tailwind

Los estilos compartidos y la paleta institucional están en `Sistema de Seguimiento de Solicitudes/wwwroot/css/tailwind-input.css` y `tailwind.config.js`. Para generar el CSS antes de ejecutar el sistema:

```powershell
npm --prefix "Sistema de Seguimiento de Solicitudes" install
npm --prefix "Sistema de Seguimiento de Solicitudes" run build:css
```

Durante el desarrollo, `npm --prefix "Sistema de Seguimiento de Solicitudes" run watch:css` vuelve a generar los estilos al guardar cambios. Para las vistas nuevas, usa utilidades Tailwind y la paleta `brand`; evita crear hojas `.razor.css` por página.
