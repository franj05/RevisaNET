# Colaborar con RevisaNET

**Autor y mantenedor: Francisco Reyes (franj05)**

Se aceptan correcciones, documentación, mejoras de accesibilidad, interfaz, precisión de medición y rendimiento.

## Preparar el entorno

Necesitas Windows 10/11 y el SDK de .NET 8 o posterior. Desde una copia del repositorio:

```powershell
dotnet restore RevisaNET.sln
dotnet build RevisaNET.sln -c Release
dotnet test RevisaNET.sln -c Release
```

Para probar el menú sin captura elevada:

```powershell
dotnet .\src\RevisaNET\bin\Release\net8.0-windows\RevisaNET.dll
```

La demostración y el inventario accesible no requieren Administrador. Para validar ETW usa una terminal elevada y tráfico controlado.

## Proponer un cambio

1. Revisa los issues y describe el problema o mejora. Para cambios amplios, abre una propuesta antes de implementar.
2. Crea un fork y una rama descriptiva, por ejemplo `fix/contadores-red`.
3. Mantén el cambio centrado en un objetivo y respeta la estructura modular. Añade los textos de interfaz en los archivos de traducción para español e inglés, con las mismas claves y parámetros.
4. Añade pruebas cuando el cambio afecte medición, clasificación de IPs, concurrencia o navegación. Ejecuta las pruebas existentes.
5. Actualiza la guía si cambia el uso y envía un pull request explicando el problema, la solución y cómo lo verificaste.

No incluyas `bin`, `obj`, `artifacts`, claves ni capturas con datos personales. Al reportar errores indica Windows, versión de .NET, pasos de reproducción y resultado esperado; anonimiza destinos y nombres sensibles.

## Autoría y licencia

Las contribuciones originales se aportan bajo la [licencia MIT](LICENSE). Conserva el aviso de copyright **Francisco Reyes (franj05)** y los avisos de licencia existentes. Puedes añadir tu atribución en tus cambios sin quitar la original.

No reasignes a este proyecto la autoría de dependencias ni de listas externas. Si incorporas material de terceros, identifica origen y licencia y actualiza [THIRD_PARTY_NOTICES.MD](THIRD_PARTY_NOTICES.MD).

La atribución del apartado Acerca de identifica al autor del proyecto; no es una firma digital de Windows o Authenticode.
