# ADR-003: listas IPv6 y vistas agrupadas

**Proyecto: Francisco Reyes (franj05)**

## Decisión

Se conserva el índice CIDR por familia y longitud de prefijo existente. Compara valores binarios de 32 o 128 bits y no depende de la representación textual de IPv6. No requiere paquetes adicionales. Las direcciones IPv4 mapeadas en IPv6 se comparan como IPv4.

Se añade Team Cymru IPv6 Fullbogons como quinta fuente local y se utiliza el archivo completo `ipsum.txt`, con su columna de puntuación. Se aceptan todas las puntuaciones positivas de IPsum; esto amplía la sensibilidad respecto al anterior nivel 3. Blocklist.de conserva su URL y admite ambas familias. El parser también admite comentarios `;` del formato DROPv6, pero no se añade una descarga de Spamhaus.

Bogons representa espacio reservado o no asignado, y una coincidencia no demuestra malware. Se conserva el nombre de la fuente en el resultado. La clasificación local tiene prioridad sobre cualquier lista: `::1`, `fe80::/10` y `fc00::/7` siguen siendo red local.

La normalización de endpoints textuales retira corchetes, puerto y Scope ID para consultas de reputación. La captura y las claves de flujo mantienen el Scope ID original para no mezclar interfaces de red.

La vista instantánea puede agrupar nombres de ejecutable sin distinguir mayúsculas y mostrar sus PID. Los snapshots originales se conservan por PID: ni las estadísticas de sesión ni la acumulación por ruta de ejecutable cambian de identidad. La agrupación por nombre es una presentación del tráfico, no una identidad de seguridad del binario.

Se permite ocultar conexiones `TIME_WAIT` y `UDP_ABIERTO` sin tráfico en la muestra. Las conexiones con tráfico se conservan aunque tengan esos estados. Las estadísticas globales proceden del snapshot original, incluido el tráfico oculto y local. El filtro utiliza el intervalo actual; no introduce una ventana de actividad reciente entre muestras.

## Validación

Las pruebas deben cubrir representación equivalente de IPv6, extremos de prefijos y familias separadas, Scope ID, endpoints con puerto, formatos reales de listas, conservación del archivo anterior ante descargas inválidas y prioridad local. Las vistas deben verificar sumas por ejecutable, orden por bajada, detalle por PID, filtros y conservación de totales.

Las pruebas sin captura ETW elevada no sustituyen la verificación manual del tráfico real de Windows.
