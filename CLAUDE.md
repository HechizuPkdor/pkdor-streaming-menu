# Pkdor Streaming Menu

Aplicación de Windows que configura Sunshine para jugar con Moonlight: pantalla virtual, juegos, sonido, menú sobre el juego, suspensión y ajustes de Windows. C# para .NET Framework 4.8, sin librerías de terceros. Se responde y se escribe en español.

**El repositorio es público.** Este archivo también: aquí no van nombres, correos, nombres de PC ni direcciones.

La memoria privada está en `memoria/` y nunca se sube. Léela al empezar y actualízala al terminar:

@memoria/estado.md
@memoria/decisiones.md
@memoria/tecnico.md

## Estructura

| Ruta | Qué hay |
|---|---|
| `codigo/base` | Núcleo, ventana, bandeja, sonido, energía, menú del juego, actualizador y pruebas |
| `codigo/modulos` | Una clase por página de la ventana, más Sunshine y detección de juegos |
| `codigo/lanzador` | `Pkdor Lanzador.exe`: abre el juego y espera a que se cierre |
| `codigo/seguridad` | Revisión de privacidad, hooks y publicación |
| `driver` | Pantalla virtual y, en `driver/mando`, ViGEmBus, los dos firmados. No puede cambiar ni un byte |
| `datos`, `memoria`, `salida` | Solo en este PC, fuera de git |

Módulo nuevo: clase que herede de `Modulo` en `codigo/modulos`, añadida a `Ventana.CrearModulos`. Ajuste de Windows nuevo: clase que herede de `AjusteWindows`, añadida a `AjustesWindows.Todos`.

## Órdenes

```powershell
powershell -ExecutionPolicy Bypass -File codigo\compilar.ps1 -Prueba <carpeta>   # crea prueba.exe
<carpeta>\prueba.exe prueba-basica <carpeta>    # las mismas que ejecuta GitHub
<carpeta>\prueba.exe prueba <carpeta>           # completas: necesitan Sunshine, driver y juegos
<carpeta>\prueba.exe prueba-mando <carpeta>     # quita y reinstala el driver del mando de verdad: pedir permiso antes
powershell -ExecutionPolicy Bypass -File codigo\seguridad\probar.ps1             # fugas simuladas
```

`compilar.ps1` sin `-Prueba` sustituye los programas de la carpeta principal: usa `-Destino` con otra ruta.

## Datos personales

Tres barreras, con las mismas reglas de `codigo/seguridad/revisar.ps1`:

1. **En la aplicación:** `codigo/base/Privacidad.cs`. El registro se escribe solo con `Log.Escribir`, que lo filtra. Las conexiones se abren solo con `Privacidad.Salida(url)`, que admite GitHub y el Sunshine local. El nombre del usuario y del PC se leen solo en ese archivo.
2. **Al trabajar con Claude:** `.claude/settings.json` revisa lo que se escribe en archivos públicos y lo que se envía fuera.
3. **En git:** commits, subidas, paquetes y versiones. GitHub lo repite después.

Reglas:

- No saltarse ni debilitar una barrera para que algo pase. Si es una falsa alarma, corregir la regla, añadir su prueba en `probar.ps1` y decírselo al usuario.
- Dato privado nuevo (PC, dominio, correo): añadirlo a `datos/privado.txt`.
- Imagen o binario nuevo: mirarlo antes de añadir su huella a `codigo/seguridad/binarios.txt`.
- Los datos inventados de las pruebas se escriben partidos (`"pass" + "word"`), para que la revisión no los confunda.
- La clave de Sunshine nunca se guarda ni se registra.

## Publicar

Solo cuando el usuario lo pida. El número de `codigo/version.txt` cambia al publicar, no en cada ronda. Después de subir el código y con GitHub en verde:

```powershell
powershell -ExecutionPolicy Bypass -File codigo\seguridad\publicar.ps1 -Titulo "..." -Notas notas.md [-Prueba] -Confirmar
```

La etiqueta es `v0.4`, `v0.4.1` o, para las pruebas, `v0.4-rc2`. `version.txt` lleva lo mismo sin la `v`. La definitiva se ofrece por encima de todas sus pruebas. Las versiones anteriores a la 0.4-rc2 no entienden las etiquetas `-rc`.
