<img src="codigo/logo/logo.png" width="112" alt="Logo: yelmo con cuernos y visor en forma de play">

# Pkdor Streaming Menu

Asistente para configurar el streaming de juegos con [Sunshine](https://github.com/LizardByte/Sunshine) y [Moonlight](https://moonlight-stream.org/) en Windows, sin editar archivos ni escribir comandos.

## Módulos

- **Pantalla virtual.** Al conectarte, crea una pantalla con la resolución, los FPS y el HDR que pide Moonlight. Funciona con el monitor apagado y lo restaura al terminar.
- **Juegos y tiendas.** Detecta los juegos de Steam, Xbox, GOG, Epic Games, Ubisoft y Riot, y las tiendas instaladas. Eliges cuáles aparecen en Moonlight, con su carátula. Al cerrar un juego, la transmisión termina sola.
- **Mando.** Instala o quita el driver que presenta a los juegos el mando de Moonlight, que Sunshine ya no incluye. Es gratuito, va sin actualizador y puede evitar los avisos del driver de pago.
- **Sonido.** Elige si el sonido sale en Moonlight, en el PC o en los dos. También cambia la salida de sonido de Windows. Todo en vivo desde la ventana, el icono junto al reloj o **Ctrl + Alt + Mayús + F9**.
- **Menú del juego.** Un menú sobre el juego para minimizarlo, cerrarlo aunque no tenga botón, cambiar de ventana, abrir el administrador de tareas, ver el rendimiento, cambiar el sonido o terminar. Se abre con **Ctrl + Alt + Mayús + F11** o, en el mando, manteniendo **Vista + stick derecho**; puedes grabar tus propias combinaciones. Mientras está abierto, el juego se detiene para que no reciba el mando.
- **Suspensión.** Suspende el PC al terminar de transmitir, si nadie lo usa, y comprueba que Moonlight pueda despertarlo por red.
- **Windows.** Evita que el PC se suspenda, ajusta energía, ratón y teclas especiales, y cambia el modo de proyectar. Todo se puede revertir, o aplicarse solo mientras dura la transmisión.
- **Sunshine.** Empareja dispositivos con su PIN, bloquéalos o quítalos, activa o desactiva UPnP y ajusta el codificador (NVIDIA NVENC, AMD, Intel o procesador) sin abrir la web. Usa el mismo usuario y clave del panel.

- **Rendimiento.** Muestra cuánta gráfica, procesador, codificador, memoria y red usa la transmisión, en vivo o durante una partida entera. También sobre el juego, en la esquina que elijas: mínimo (una fila), compacto (FPS, tirones, gráfica, procesador, memoria, codificador y red) o completo (FPS reales y generados, tirones, temperatura, relojes, consumo y transmisión).

Avisa cuando hay una versión nueva en GitHub y la instala desde la propia aplicación.

## Red y privacidad

- Consulta GitHub al abrirse para buscar versiones nuevas. Se puede desactivar en Inicio. No envía datos tuyos.
- La clave de Sunshine solo se envía al Sunshine de tu PC, tras comprobar su certificado. Nunca se guarda: se pide cada vez que abres la aplicación.
- El registro de errores se guarda sin nombres de usuario, nombre del PC, correos, direcciones ni claves.
- La carpeta `datos` solo la pueden abrir tu usuario y los administradores del PC.

## Requisitos

- Windows 11 de 64 bits. En Windows 10 no se ha probado.
- Sunshine instalado en `C:\Program Files\Sunshine`.

## Instalación

1. Descarga el `.zip` de la última versión y descomprímelo entero en una carpeta fija.
2. Abre `Pkdor Streaming Menu.exe` y acepta el permiso de administrador. Windows puede avisar de "editor desconocido", porque el programa no tiene firma digital.
3. En **Pantalla virtual**, pulsa **Activar driver** y marca **Adaptar la pantalla al dispositivo que se conecta**. Si Windows pregunta por el editor del driver, debe ser "SignPath Foundation".
4. En **Mando**, si aparece **Instalar driver**, púlsalo. Si Sunshine es anterior a septiembre de 2026, puede que ya esté instalado.
5. En **Juegos y tiendas**, marca lo que quieras y pulsa **Guardar en Moonlight**.

Haz la primera prueba con el monitor encendido. Guardar cambios reinicia Sunshine y corta cualquier transmisión en curso.

Al cerrar la ventana, la aplicación sigue en segundo plano con un icono junto al reloj. Desde él puedes volver a abrirla, cambiar el sonido, iniciar o detener Sunshine, o salir del todo. El botón **Salir** de la ventana la cierra sin dejar el icono.

Para cambiar de versión el driver de pantalla, usa **Actualizar driver** en Pantalla virtual. Si la versión nueva no funciona, se repone la anterior.

Si te quedas sin imagen con la pantalla virtual encendida, pulsa **Ctrl + Alt + Mayús + F10**.

## Consejos

- En Moonlight, activa la opción de cerrar la aplicación del PC al terminar. Si solo te desconectas, la sesión sigue abierta y tu monitor no vuelve.
- Con el monitor apagado, el PC debe tener la sesión de Windows iniciada.
- Si mueves la carpeta, desmarca y vuelve a marcar la opción del paso 3, y guarda de nuevo tus juegos.

## Qué archivos cambia

| Archivo | Para qué |
|---|---|
| `C:\VirtualDisplayDriver\vdd_settings.xml` | Resoluciones de la pantalla virtual |
| `C:\Program Files\Sunshine\config\sunshine.conf` | Añade su comando de inicio y fin de sesión, y el driver del mando elegido |
| `C:\Program Files\Sunshine\config\apps.json` | Lista de juegos y tiendas de Moonlight |

El módulo Windows cambia opciones de tu usuario (plan de energía, ratón, teclas especiales, juego) y guarda los valores anteriores en `datos`.

Antes de cada cambio guarda una copia en `datos\copias-de-seguridad`, junto al programa.

## Compilar

Necesitas Visual Studio Build Tools con el compilador de C#.

```powershell
powershell -ExecutionPolicy Bypass -File codigo\compilar.ps1
```

Las versiones 0.x son de desarrollo; la 1.0 será la primera versión final. El número está en `codigo\version.txt`. `codigo\empaquetar.ps1` compila y crea en `salida` el `.zip` para compartir. La aplicación solo ofrece versiones publicadas en Releases con ese `.zip` y una etiqueta como `v0.3`.

Para añadir un módulo, crea una clase que herede de `Modulo` en `codigo\modulos` y agrégala a la lista de `codigo\base\Ventana.cs`.

## Privacidad del código

Antes de cada commit, cada subida y cada paquete se comprueba que no vayan claves, correos, direcciones IP, nombres de usuario ni nombres de PC. Si aparece algo, se bloquea. Actívalo una vez en cada PC desde el que subas código:

```powershell
powershell -ExecutionPolicy Bypass -File codigo\seguridad\activar.ps1
```

Crea `datos\privado.txt`, que no se sube: apunta ahí tu nombre, correos, dominios y PC. Las imágenes y binarios nuevos se bloquean hasta añadir su huella a `codigo\seguridad\binarios.txt`. `codigo\seguridad\publicar.ps1` publica una versión solo si pasa todas las comprobaciones.

## Créditos

Incluye [Virtual Display Driver](https://github.com/VirtualDrivers/Virtual-Display-Driver) 26.12.3, con licencia MIT. Su texto está en `driver\LICENCIA-driver.txt`.

Incluye también [ViGEmBus](https://github.com/nefarius/ViGEmBus) 1.21.442, de Nefarius Software Solutions e.U., con licencia BSD de 3 cláusulas y sin cambios. Su texto está en `driver\mando\LICENCIA-mando.txt`. Su autor no participa en este proyecto.
