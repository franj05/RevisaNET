# Rol y Objetivo
Actúa como un Arquitecto de Software Senior experto en C# (.NET 8+), redes en Windows y ciberseguridad. Tu objetivo es diseñar y escribir el código completo, funcional y bien estructurado para una **Aplicación de Consola minimalista en C#** que monitoree en tiempo real el consumo de red de cada proceso en Windows.

# Requerimientos Funcionales y Prioridades
1. **Prioridad Absoluta (Tráfico de Red):** 
   - Identificar qué procesos consumen más internet en tiempo real.
   - Ordenar estrictamente de **mayor a menor consumo**, dando **prioridad a la velocidad de descarga (Bajada / Download)**, seguida de la subida (Upload).
   - Mostrar una **barra visual de porcentaje (%)** basada en el 100% del ancho de banda total que se está utilizando en ese instante en el equipo.

2. **Visibilidad Profunda de Procesos y Conexiones:**
   - Capturar tráfico a nivel de paquetes y asociarlo a su PID (Process ID) y nombre del ejecutable (incluyendo subprocesos, servicios `svchost` y librerías/módulos cargados si es posible).
   - Mostrar todas las conexiones activas, puertos abiertos y estados (`ESTABLISHED`, `LISTENING`, `TIME_WAIT`, etc.).
   - Soportar protocolos **TCP, UDP** e identificar tráfico web (**HTTP/HTTPS** por puertos 80/443 o inspección básica).
   - Columnas obligatorias en la vista principal:
     - **Proceso / App** (Nombre amigable + PID).
     - **Barra de Consumo (%)** (Visual, basada en el total actual).
     - **Bajada (KB/s o MB/s)** [Columna de ordenamiento principal].
     - **Subida (KB/s o MB/s)**.
     - **IP Destino / Dominio** (Con resolución DNS inversa asíncrona para que sea fácil de leer).
     - **Puerto y Protocolo** (Ej. `443 (TCP/HTTPS)`).
     - **Estado / Seguridad** (Indicador visual de riesgo).

3. **Ciberseguridad e Inteligencia de Amenazas (Threat Intelligence):**
   - Integrar de forma **asíncrona y con caché en memoria** (para no ralentizar la app ni agotar límites de peticiones) una consulta a una API pública de reputación de IPs (como **AbuseIPDB** o **VirusTotal**, dejando una variable clara para insertar la `API_KEY` y un modo *fallback* local/simulado si no hay clave configurada).
   - Si una IP destino tiene reporte de peligro o es sospechosa, resaltarla inmediatamente en **ROJO** con una alerta clara para un usuario inexperto (ej. `"⚠️ IP Sospechosa"` vs `"✅ Segura"` vs `"🏠 Red Local"`).

4. **Experiencia de Usuario (UX) Minimalista y Comprensible:**
   - Diseñada para que **cualquier persona sin conocimientos técnicos** entienda qué programa le está gastando el internet.
   - Traducir términos técnicos a lenguaje sencillo en la interfaz (ej. en lugar de solo `SYN_SENT`, mostrar `Conectando...`; traducir IPs conocidas a nombres de servicios cuando sea posible).
   - Incluir un resumen superior claro: *Descarga Total Actual*, *Subida Total Actual* y *Proceso que más consume*.

# Stack Técnico y Librerías NuGet Obligatorias
- **Framework:** .NET 8.0 (Console App, ejecutándose con privilegios de Administrador para captura de red).
- **Interfaz Visual en Consola:** `Spectre.Console` (Usar `AnsiConsole.Live()` para refrescar la tabla cada 1 segundo sin parpadeos, barras de progreso/gráficos `BarChart` o caracteres de bloque `█░` coloreados).
- **Captura de Tráfico y Mapeo Proceso-Red:** 
  - Utilizar `Microsoft.Diagnostics.Tracing.TraceEvent` (ETW - Event Tracing for Windows) para capturar eventos de red (`KernelTraceEventParser`) directamente del kernel de Windows. *(Nota: ETW es ideal porque entrega el PID exacto y los bytes enviados/recibidos por TCP/UDP sin necesidad de instalar drivers externos como Npcap)*.
  - Complementar con `System.Net.NetworkInformation.IPGlobalProperties` o llamadas P/Invoke (`GetExtendedTcpTable` / `GetExtendedUdpTable` de `iphlpapi.dll`) para mapear puertos abiertos (`LISTENING`), IPs destino y puertos remotos asociados a cada PID.

# Entregables Esperados
1. **Estructura del Proyecto:** Comandos `dotnet new` y `dotnet add package` exactos para crear el proyecto e instalar los NuGet.
2. **Archivo de Manifiesto (`app.manifest`):** Configuración necesaria para que Windows solicite permisos de Administrador automáticamente al abrir la app (requerido por ETW).
3. **Código Fuente Completo y Modular:**
   - `Program.cs`: Bucle principal de visualización con `Spectre.Console`.
   - `NetworkMonitorService.cs`: Motor ETW + Tabla TCP/UDP para calcular velocidades de bajada/subida por segundo y asociar IPs/Puertos.
   - `SecurityCheckerService.cs`: Servicio con caché (`ConcurrentDictionary`) para consultar reputación de IPs externas y resolución DNS inversa sin bloquear el hilo principal.
4. **Guía Rápida de Uso:** Explicación sencilla de cómo compilar, dónde poner la API Key de seguridad y cómo interpretar la pantalla.
