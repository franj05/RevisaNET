# Revisión de correcciones basada en evidencia

**Proyecto: Francisco Reyes (franj05)**

**Revisor:** Evidence Collector. Fecha: 12 de diciembre de 2026.

## Alcance y evidencia inicial

La solicitud incluye tres puntos: reparar el error al monitorear el equipo o un PID, exportar el listado a texto y evitar alertas sobre direcciones locales.

La captura proporcionada por el usuario muestra exactamente:

> No se pudo completar la consulta: The kernel provider must be enabled first and only once in a session.

Es evidencia del fallo visible en el equipo del usuario. No se ha generado una captura de pantalla independiente de una sesión ETW elevada durante esta revisión.

## Comprobaciones del entorno

- Proyecto real: aplicación de consola Windows, no sitio web. No existe `qa-playwright-capture.sh`; Playwright, formularios web, modo móvil y capturas de navegador no corresponden a este producto.
- `dotnet --version`: `10.0.401`.
- Comprobación con `WindowsPrincipal.IsInRole(Administrator)`: `False`.
- Interfaces enumeradas por Windows incluyen `192.168.1.4/24` y loopback `127.0.0.1/8`.
- `198.162.1.4` no aparece entre las direcciones asignadas en este entorno. No debe confundirse automáticamente con `192.168.1.4` ni excluirse todo `198.162.0.0/16` de la evaluación pública.

## Defectos confirmados antes de la reparación

1. **Inicialización ETW:** `NetworkMonitorService` accedía a `session.Source.Kernel` antes de llamar `EnableKernelProvider`. El mismo constructor se utiliza para monitoreo global y filtrado por PID. El código corregido habilita el proveedor una sola vez antes de acceder a `Source` y reinicia el reloj al terminar la inicialización.
2. **Alertas locales:** `SecurityCheckerService.Get` consultaba las listas antes de clasificar la dirección. Un rango privado o loopback incluido por FireHOL se marcaba como peligroso. La implementación corregida identifica direcciones locales y asignadas antes de consultar las listas; también cubre multicast de enlace, broadcast y direcciones IPv4 mapeadas.
3. **Exportación interna ausente:** no existía una opción de exportación en el menú. Redirigir el renderer interactivo no sería una sustitución suficiente, pues limita las filas por página y abrevia nombres/destinos.

## Comprobación de las rutas de captura sin elevación

Se ejecutó el artefacto publicado anterior a estas reparaciones:

```powershell
dotnet artifacts/win-x64/RevisaNET.dll --once
dotnet artifacts/win-x64/RevisaNET.dll --once --details $PID
```

Ambos terminaron con código **1**, mostrando la instrucción de abrir como Administrador y las alternativas de demostración/inventario. No alcanzaron el inicio ETW, por lo que no constituyen una reproducción elevada ni validación de la medición real.

## Estado de la revisión

El commit `3ca50e1` incluye las correcciones y un exportador UTF-8 independiente de la paginación. En la comprobación independiente con `dotnet test RevisaNET.sln -c Release --nologo` se observaron **90 pruebas correctas, 0 fallidas y 1 omitida** (91 en total). La omitida es `KernelCaptureStartsSamplesAndStopsAcrossConsecutiveSessions`, que requiere una sesión de Administrador y declara explícitamente ese motivo.

`LocalRiskTests` comprueba que una lista de bloqueo total IPv4/IPv6 no convierte loopback, RFC1918, APIPA, CGNAT, enlace local, multicast local o broadcast en amenazas. También comprueba que `198.162.1.4` se trata como local si está asignada al equipo, sin excluir automáticamente `198.162.1.5` ni otras direcciones públicas.

No se declara validación ETW de extremo a extremo sin una ejecución elevada y transferencia controlada. La nueva acumulación y la exportación concurrente se revisan en [ACCUMULATION-VALIDATION.md](ACCUMULATION-VALIDATION.md), por separado de esta reparación.
