# Street Gauge 1.1

*[English](README.md)*

**[Descargar](../../releases/latest)** · [Todos mis mods de GTA V](https://linxklawyt.github.io/klaw-gta-mods/)

Cuentarrevoluciones con la marcha y la velocidad para el modo historia de GTA V. Todo lo dibuja el mod.

- Cuatro estilos (aguja, digital, clásico y carreras) y nueve colores.
- Marcha, velocidad en km/h o mph, y una luz cuando toca subir de marcha.
- Barras para el turbo y el estado del motor.
- Tamaño, posición y opacidad desde el menú.

![Preview](preview.png)

## Requisitos

- GTA V **Legacy**, modo historia. No sirve para GTA Online ni GTA V Enhanced.
- [ScriptHookV](https://www.dev-c.com/gtav/scripthookv/)
- [ScriptHookVDotNet 3](https://github.com/scripthookvdotnet/scripthookvdotnet-nightly/releases), 3.7 o posterior
- [NativeUICompat](https://github.com/LINXKLAWYT/NativeUICompat) (incluido)

## Instalación

1. Cierra el juego.
2. Copia la carpeta `scripts` del ZIP en la carpeta de GTA V, donde está `GTA5.exe`.
3. Súbete a un vehículo. El menú se abre con la tecla a la izquierda del 1 (`º` en los teclados españoles). Se cambia en *Teclas*.

## Más estilos

Para ponerlo en español: *Settings > Language > Español*.

Cada carpeta dentro de `scripts/StreetGauge/Skins` es un estilo: imágenes PNG del mismo tamaño, con el centro del reloj en el medio, y un archivo `skin.txt`:

```
[skin]
name = Mi estilo
background = fondo.png, reloj.png
needle = aguja.png
angle_from = -120
angle_to = 120
needle_full = 0.9
gear = 0 -0.16 0.08 FFFFFF
speed = 0 0 0.14 FFFFFF
```

La aguja apunta hacia arriba en su imagen. `gear` y `speed` son x, y, altura y color: 0 0 es el centro y 1 el ancho de la imagen. Opcionales: `night`, `background_mph`, `unit`, `health`, `shift_image` y `shift`.

## Estado

Funciona en el juego con la versión **1.0.3889.0**.

## Compilar

Con el [SDK de .NET](https://dotnet.microsoft.com/download) y Git:

```
git clone https://github.com/LINXKLAWYT/NativeUICompat
git clone https://github.com/LINXKLAWYT/StreetGauge
dotnet build -c Release StreetGauge/src
```

En `tests` están las comprobaciones.

## Hecho con IA

El código está escrito con una IA (Claude). La idea, las decisiones y las pruebas en el juego son de Klaw.

## Créditos y licencia

Puedes usarlo gratis, y ver y editar el código para ti. Para subirlo a otro sitio, editado o no, o meterlo en un pack de mods, [pide permiso](https://github.com/LINXKLAWYT/StreetGauge/issues) antes. Mejor comparte el enlace. Mira `LICENSE` (en inglés).
