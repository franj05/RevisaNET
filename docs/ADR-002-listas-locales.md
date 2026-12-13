# ADR-002: evaluación local de destinos

**Proyecto: Francisco Reyes (franj05)**

Se sustituye completamente la API de reputación por los archivos `list/firehol.txt`, `list/stamparm.txt`, `list/emergingthreats.txt` y `list/blocklistde.txt`. No hay clave de API, puntuaciones ni solicitudes web por IP. DNS inverso permanece separado y opcional para mostrar nombres.

`ThreatListService` carga y valida cada archivo e indexa las redes por familia y longitud de prefijo. Acepta IPv4, IPv6, CIDR, comentarios, direcciones IPv4 mapeadas y duplicados. Cada consulta conserva en memoria la tabla cargada. La clasificación local tiene prioridad: loopback, privadas, enlace local, multicast local y direcciones asignadas al equipo no generan alertas por pertenencia a FireHOL. Los destinos no locales que coinciden devuelven IP PELIGROSA. La ausencia de coincidencia nunca afirma que una IP sea segura. Una fuente ausente/inválida genera advertencia, manteniendo las coincidencias de las fuentes disponibles.

La acción del menú descarga las cuatro URL fijas indicadas por el usuario. Nunca incluye destinos observados. Cada fuente se valida antes de reemplazar su archivo con un temporal en el mismo directorio. Una descarga vacía, corrupta, demasiado grande o fallida conserva la versión anterior. La actualización es independiente por fuente; la cancelación no revierte una fuente ya guardada. La siguiente sesión carga los archivos actualizados. Los originales en `src` no se modifican cuando se actualiza una publicación.

Los archivos iniciales se incluyen en la salida y publicación mediante MSBuild. El menú muestra ruta, número de entradas y fecha del archivo. Las pruebas verifican límites de CIDR IPv4/IPv6, coincidencias exactas y mapeadas, exclusión de direcciones locales, fuentes incompletas, publicación de archivos y conservación de versiones anteriores ante errores HTTP o datos inválidos.
