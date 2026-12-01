# Burmidoro

*Ora et labora.* Un temporizador Pomodoro para Windows con estética de catedral gótica: el tiempo es un **rosetón de vitral** que se enciende pétalo a pétalo, entre velas e incienso, y las campanas marcan el fin de cada bloque.

<p align="center">
  <img src="docs/inicio.png" width="300" alt="Burmidoro en reposo" />
  <img src="docs/trabajando.png" width="300" alt="Burmidoro trabajando" />
</p>

## Qué hace

- **Métodos:** Pomodoro (25/5, largo cada 4), 52/17, Ultradiano (90/20), **Flowtime** (trabajás hasta perder el foco y el descanso es un quinto de lo trabajado) y **Propio**: elegís los minutos de trabajo y los descansos se calculan solos (o los fijás a mano).
- **Bandeja del sistema:** el ícono junto al reloj muestra el progreso como un anillo; clic para abrir, clic derecho para comenzar/pausar, saltar, cambiar de método, modo silencio, mini rosetón o salir. Cerrar la ventana la manda a la bandeja.
- **Barra de tareas:** progreso sobre el ícono y botones ▶/⏸/⏭ en la vista previa.
- **Campanas:** campana mayor, mediana, carillón, repique, campanillas de sacristía (sintetizadas con los parciales reales de una campana y reverberación de nave), grabaciones reales con licencia libre, y sonidos sencillos (chime, madera, digital, cuenco).
- **Ambiente durante el foco:** órgano, canto gregoriano (si están las grabaciones), lluvia sobre piedra o velas en la nave.
- **Modo silencio:** durante el foco silencia las demás aplicaciones y los sonidos de Windows (incluido el de las notificaciones), salvo las que permitas (Spotify, el navegador para YouTube, otras). Al pausar o terminar, todo vuelve como estaba. Opcional y experimental: activa «No molestar» de Windows.
- **Horas canónicas:** Ángelus (6, 12 y 18), Laudes, Tercia, Sexta, Hora de la Misericordia, Nona, Vísperas, Completas y Toque de ánimas. Cada una se activa o desactiva y se le puede cambiar la hora. En tiempo pascual el Ángelus pasa a ser el Regina Caeli.
- **Tareas (Opus Diei):** lista con pomodoros estimados y hechos; cada bloque completo se suma a la tarea activa.
- **Libro de Horas:** hoy, racha de días, total, meta diaria, últimos siete días, horas del día más productivas, calendario de 17 semanas y tareas de la semana.
- **Mini rosetón** flotante y siempre visible.
- **Atajos globales:** `Ctrl+Alt+P` comenzar/pausar · `Ctrl+Alt+N` saltar · `Ctrl+Alt+M` mini · `Ctrl+Alt+B` mostrar/ocultar.
- **Pausa por inactividad** (opcional), inicio con Windows, avisos propios en pantalla con frases latinas (*Memento mori*, *Tempus fugit*, *Age quod agis*…).

<p align="center">
  <img src="docs/libro-de-horas.png" width="260" alt="Libro de Horas" />
  <img src="docs/horas-canonicas.png" width="260" alt="Horas canónicas" />
  <img src="docs/ajustes.png" width="260" alt="Ajustes" />
</p>

## Instalar

Descargá `Burmidoro.exe` desde [Releases](../../releases/latest) y ejecutalo: es un único archivo, no necesita instalación ni .NET. Requiere Windows 10 o 11 de 64 bits.

Si Windows muestra «Windows protegió tu PC», tocá **Más información** y después **Ejecutar de todas formas**. Aparece porque el ejecutable todavía no está firmado digitalmente.

### Publicar una versión

Cada tag `v*` compila el ejecutable en GitHub Actions y lo sube a Releases ([`.github/workflows/release.yml`](.github/workflows/release.yml)):

```powershell
git tag v1.0.0
git push origin v1.0.0
```

## Compilar

Requiere el [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) en Windows 10/11.

```powershell
dotnet run --project src/Burmidoro
```

Ejecutable único, autocontenido:

```powershell
dotnet publish src/Burmidoro -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```

Grabaciones de campanas y canto gregoriano (Wikimedia Commons), antes de compilar:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/fetch-sounds.ps1
```

Si faltan, la app usa sus campanas sintetizadas.

### Opciones de línea de comandos

| Opción | Para qué |
|---|---|
| `--minimized` | Arranca en la bandeja (lo usa el inicio con Windows). |
| `--rapido` | Un minuto dura 2 segundos (para probar). |
| `--captura <carpeta>` | Guarda imágenes de cada pantalla y se cierra. |
| `--exportar-sonidos <carpeta>` | Exporta todos los sonidos a WAV y se cierra. |

## Datos

Todo queda en `%APPDATA%\Burmidoro`: `settings.json`, `tareas.json` y `libro-de-horas.jsonl` (una línea por sesión).

## Créditos

Tipografías Cinzel, Cormorant Garamond y UnifrakturMaguntia (SIL OFL). Grabaciones de Wikimedia Commons: ver [CREDITS.md](CREDITS.md).

## Licencia

Código bajo licencia MIT (ver [LICENSE](LICENSE)). Las tipografías y las grabaciones conservan sus propias licencias.
