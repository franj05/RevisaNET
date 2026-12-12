# ADR-001: Captura ETW y enriquecimiento asíncrono

**Proyecto: Francisco Reyes (franj05)**

## Estado

Captura aceptada. La decisión original de reputación por API ha sido sustituida por [ADR-002](ADR-002-listas-locales.md). Las referencias a la API en este documento son históricas.

## Contexto

El producto debe identificar procesos que descargan más, con una interfaz de consola cada segundo y sin instalar controladores. También necesita mostrar puertos inactivos, estados y reputación sin detener el muestreo.

## Opciones consideradas

1. **ETW + IP Helper:** entrega bytes y PID desde Windows y enumera listeners con sus propietarios. Requiere Administrador, depende de eventos del kernel y no aporta payload ni atribución por DLL.
2. **Captura con Npcap/SharpPcap + correlación de sockets:** permite inspeccionar paquetes completos, pero añade un controlador y la correlación por PID es más frágil para conexiones breves o puertos compartidos.

Se eligió la primera opción por los requisitos explícitos del proyecto. Se mantiene un monolito de consola modular: modelos sin dependencias de UI, captura y enriquecimiento en servicios separados. No hay persistencia ni servidor.

## Decisión

- Suscribir solo Send/Recv TCP/UDP IPv4/IPv6 para bytes; no sumar eventos de retransmisión.
- Drenar contadores bajo un bloqueo corto para establecer un intervalo atómico. Calcular velocidades con tiempo monotónico real, después agrupar por PID y ordenar bajada/subida.
- Leer `TCP_TABLE_OWNER_PID_ALL` (valor 5) y `UDP_TABLE_OWNER_PID` (valor 1) con un máximo de tres intentos ante cambios de tamaño.
- Normalizar extremos usando direcciones de interfaces locales y sockets del PID. Conservar la limitación cuando ambas evidencias son ambiguas.
- Consultar DNS y reputación con cola/caché acotadas. El hilo de presentación solo solicita o lee resultados existentes.
- Mostrar estados desconocidos y errores como tales. No equiparar una API sin reportes a una certificación de seguridad.

## Consecuencias

La app no necesita instalar controladores y puede probar agregación, tablas y reputación separadamente. Se acepta perder inspección de contenido, detalle por DLL y precisión física de interfaz. La captura completa debe comprobarse con privilegios elevados en Windows. Las consultas a reputación tienen latencia y límites de proveedor; una advertencia puede aparecer en un refresco posterior a la primera observación.
