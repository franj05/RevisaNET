# Revisión independiente de RevisaNET

**Proyecto: Francisco Reyes (franj05)**

> Informe histórico de la primera implementación. La evaluación por API fue sustituida por listas locales; consulta [ADR-002](docs/ADR-002-listas-locales.md) para el comportamiento actual.

Fecha: 12 de diciembre de 2026. Revisor: agente Model QA Specialist.

Se revisó la aplicación de consola descrita en `PROMPT.MD`: captura ETW, tablas nativas TCP/UDP, agregación de tráfico, consultas de reputación y presentación. La aplicación no contiene modelos estadísticos o de aprendizaje automático; las pruebas se centran en exactitud de medición, concurrencia, integración nativa y comportamiento de seguridad.

Resultado: **34 pruebas automatizadas correctas, 0 fallidas y 0 omitidas en Release**. La revisión y las pruebas disponibles no dejan hallazgos altos abiertos. La captura ETW real sigue pendiente de validación en una sesión elevada; este informe no certifica su exactitud frente a una transferencia real.

## Hallazgos corregidos

| Severidad | Observación y evidencia | Impacto | Corrección verificada |
| --- | --- | --- | --- |
| Alta | `GetExtendedTcpTable` usaba clase 6 y decodificaba filas como OWNER_PID_ALL. Las pruebas con sockets reales devolvían PID 0, estados imposibles y direcciones incorrectas. | Inventario TCP corrupto y ausencia de conexiones reales. | Clase corregida a 5, `TCP_TABLE_OWNER_PID_ALL`. Pruebas IPv4 e IPv6 con listeners TCP, conexión establecida y puerto UDP pasan con el PID, direcciones y puertos esperados. |
| Media | La normalización ETW priorizaba coincidencia de puerto sobre dirección local. Un proceso escuchando en 443 podía confundir un remoto 443 con un socket local nuevo todavía ausente del inventario. | Inversión de IP local/remota y reputación aplicada al extremo incorrecto. | Se prioriza dirección local inequívoca, luego propiedad del puerto por PID. Pruebas cubren ambos órdenes de extremos, colisión de puerto, loopback con socket conocido e IPv6 con scope. |

La enumeración oficial de Microsoft confirma que `TCP_TABLE_OWNER_PID_ALL` tiene valor 5: [TCP_TABLE_CLASS](https://learn.microsoft.com/en-us/windows/win32/api/iprtrmib/ne-iprtrmib-tcp_table_class).

## Evidencia reproducible

Entorno: Windows x64, SDK .NET 10.0.401, destino de aplicación y tests `net8.0-windows`, runtime .NET 8 instalado. Las versiones de dependencias están fijadas en los archivos de proyecto.

```powershell
dotnet test RevisaNET.sln -c Release --verbosity minimal
dotnet src/RevisaNET/bin/Release/net8.0-windows/RevisaNET.dll --inventory --details $PID
```

La primera orden terminó con código 0 y 34 pruebas correctas. La segunda terminó con código 0, presentó inventario filtrado, módulos del proceso PowerShell y resultado de `tasklist /svc`. No requiere elevación para estos procesos accesibles.

Cobertura automatizada:

- Contabilidad de 120 000 eventos producidos concurrentemente y drenados durante la producción: ningún byte perdido o duplicado; drenado final vacío.
- Intervalos distintos de un segundo, orden estricto por bajada y después subida, suma de porcentajes de 100 %, procesos inactivos y conexiones duplicadas.
- Sockets TCP y UDP reales creados por el proceso de pruebas para IPv4 e IPv6, incluyendo direcciones, puertos, estados y PID.
- Clasificación privada, loopback, CGNAT, documentación, pública, IPv6 y IPv4 mapeada en IPv6; conservación de scope IPv6.
- Reputación con proveedor HTTP simulado: scores 0/12/80, 100 consultas concurrentes de una misma IP producen una sola petición, respuesta 429 evita una segunda petición durante el enfriamiento, ausencia de clave evita peticiones.
- JSON inválido, ausencia de score, tipo incorrecto y valores fuera de 0–100 producen estado no disponible. Score 0 conserva explícitamente que no garantiza seguridad.
- Representación literal de nombres de proceso con caracteres de markup y alerta de demostración identificada como simulada.

Las pruebas HTTP usan un `HttpMessageHandler` local: no consumen cuota ni requieren una clave real. Las decisiones de caché y límite se contrastaron con [la documentación de AbuseIPDB](https://docs.abuseipdb.com/).

## Límites y validación pendiente

- **ETW sin probar de extremo a extremo:** esta sesión no es Administrador. La lectura real de tablas TCP/UDP sí fue ejecutada, pero no se realizó captura ETW elevada ni comparación de bytes contra una descarga conocida. Debe ejecutarse una transferencia TCP/UDP IPv4/IPv6 controlada y comprobar PID, sentido y velocidad antes de dar por validada la medición real.
- Los eventos con ambos extremos locales, puertos reutilizados o sockets transitorios ausentes del inventario pueden ser ambiguos. El normalizador tiene pruebas deterministas para los casos conocidos, pero faltan trazas reales de loopback y cambios de interfaz. Las pruebas de scope no sustituyen tráfico link-local real.
- No se comprobó el servicio AbuseIPDB con una clave real ni DNS contra un conjunto controlado de servidores; los fallos HTTP y la clasificación se probaron localmente.
- El porcentaje representa el tráfico TCP/UDP observado, incluida la red local. ETW no proporciona atribución independiente de bytes a cada DLL, ni estos totales equivalen necesariamente al tráfico facturado por el proveedor. La UI explica estas limitaciones y muestra pérdidas de eventos notificadas por ETW.
- La UI agrupa conexiones por proceso y muestra hasta 15 procesos por defecto. `--all`, `--details PID` y `--inventory` amplían la información; una terminal pequeña puede requerir redirección a archivo.

El coordinador también ejecutó pruebas de humo Release de `--demo --once`, detalles de demostración, muestras finitas, ayuda, inventario, argumentos inválidos y rechazo informativo de captura sin Administrador. Estas comprobaciones complementan las pruebas automatizadas; no sustituyen la validación ETW elevada pendiente.
