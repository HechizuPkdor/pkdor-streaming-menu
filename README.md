# Pkdor Streaming Menu

Asistente para configurar el streaming de juegos con [Sunshine](https://github.com/LizardByte/Sunshine) y [Moonlight](https://moonlight-stream.org/) en Windows, sin editar archivos ni escribir comandos.

## Módulos

- **Pantalla virtual.** Al conectarte, crea una pantalla con la resolución, los FPS y el HDR que pide Moonlight. Funciona con el monitor apagado y lo restaura al terminar.
- **Juegos y tiendas.** Detecta los juegos de Steam, Xbox, GOG, Epic Games, Ubisoft y Riot, y las tiendas instaladas. Eliges cuáles aparecen en Moonlight, con su carátula. Al cerrar un juego, la transmisión termina sola.

La aplicación no usa la red.

## Requisitos

- Windows 11 de 64 bits. En Windows 10 no se ha probado.
- Sunshine instalado en `C:\Program Files\Sunshine`.

## Instalación

1. Descarga el `.zip` de la última versión y descomprímelo entero en una carpeta fija.
2. Abre `Pkdor Streaming Menu.exe` y acepta el permiso de administrador. Windows puede avisar de "editor desconocido", porque el programa no tiene firma digital.
3. En **Pantalla virtual**, pulsa **Activar driver** y marca **Adaptar la pantalla al dispositivo que se conecta**. Si Windows pregunta por el editor del driver, debe ser "SignPath Foundation".
4. En **Juegos y tiendas**, marca lo que quieras y pulsa **Guardar en Moonlight**.

Haz la primera prueba con el monitor encendido. Guardar cambios reinicia Sunshine y corta cualquier transmisión en curso.

Si te quedas sin imagen con la pantalla virtual encendida, pulsa **Ctrl + Alt + Mayús + F10**.

## Consejos

- En Moonlight, activa la opción de cerrar la aplicación del PC al terminar. Si solo te desconectas, la sesión sigue abierta y tu monitor no vuelve.
- Con el monitor apagado, el PC debe tener la sesión de Windows iniciada.
- Si mueves la carpeta, desmarca y vuelve a marcar la opción del paso 3, y guarda de nuevo tus juegos.

## Qué archivos cambia

| Archivo | Para qué |
|---|---|
| `C:\VirtualDisplayDriver\vdd_settings.xml` | Resoluciones de la pantalla virtual |
| `C:\Program Files\Sunshine\config\sunshine.conf` | Añade su comando de inicio y fin de sesión |
| `C:\Program Files\Sunshine\config\apps.json` | Lista de juegos y tiendas de Moonlight |

Antes de cada cambio guarda una copia en `datos\copias-de-seguridad`, junto al programa.

## Compilar

Necesitas Visual Studio Build Tools con el compilador de C#.

```powershell
powershell -ExecutionPolicy Bypass -File codigo\compilar.ps1
```

`codigo\empaquetar.ps1` compila y crea en `salida` el `.zip` para compartir.

Para añadir un módulo, crea una clase que herede de `Modulo` en `codigo\modulos` y agrégala a la lista de `codigo\base\Ventana.cs`.

## Créditos

Incluye [Virtual Display Driver](https://github.com/VirtualDrivers/Virtual-Display-Driver) 24.12.24, con licencia MIT. Su texto está en `driver\LICENCIA-driver.txt`.
