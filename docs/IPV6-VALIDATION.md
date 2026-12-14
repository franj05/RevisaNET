# Validación IPv6 y vistas por ejecutable

Fecha: 13 de diciembre de 2026.

Trabajo conjunto de Security Engineer, Software Architect y revisión de integración.

## Resultado observado

- `dotnet test -c Release --no-restore`: 197 pruebas aprobadas, 0 fallidas y 1 omitida.
- La prueba omitida corresponde al inicio de captura ETW con privilegios; no se declara validada la captura real.
- Demo: `dotnet src/RevisaNET/bin/Release/net8.0-windows/RevisaNET.dll --demo --once --by-pid --show-idle --no-dns`, salida correcta y código 0.
- Inventario real: `--inventory --no-dns`, 144 conexiones visibles de 391 y código 0.
- Inventario completo: `--inventory --no-dns --show-idle`, 391 conexiones visibles de 391 y código 0. Los conteos son una observación puntual y cambian con la actividad del equipo.

## Cobertura

Pruebas de endpoints IPv6 con corchetes y puerto, Scope ID numérico o nombre de interfaz, representaciones equivalentes, entradas ambiguas o inválidas, IPv4 mapeada y conservación de Scope ID en las claves ETW.

Pruebas de rangos CIDR `/48`, `/56`, `/64`, `/128`, prefijo cero por familia, comentarios `#` y `;`, puntuaciones IPsum y conservación de cachés ante datos inválidos o errores HTTP. Se comprueba la prioridad de direcciones locales e IPs propias del equipo.

Pruebas de agrupación de ejecutables sin distinguir mayúsculas, conservación de PID por conexión, suma de tasas y porcentajes, filtros sin modificar el snapshot original, exportación agrupada y vista por PID. Se mantienen las verificaciones de presentación en español e inglés y de paginación a distintos tamaños de terminal.

## Datos incluidos y límites

Se incluye la nueva lista Team Cymru IPv6 Fullbogons y se renueva IPsum desde el archivo completo con puntuaciones. El snapshot de Blocklist.de contiene direcciones IPv6; el snapshot actual de IPsum contiene IPv4. El lector admite ambas familias sin presuponer que todas las fuentes publican IPv6.

Bogons señala espacio reservado o no asignado y no constituye evidencia de malware. El filtro utiliza tráfico del intervalo actual; para inspeccionar todas las conexiones y sus alertas se debe activar `--show-idle`. No se añade una descarga automática de Spamhaus, aunque se admite su formato textual con comentarios.
