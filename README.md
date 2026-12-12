# Simulacro de incendio en la FICCT — Segundo parcial (Unity)

**Royer Carrasco Romero — Registro 223042021**

Simulacro de incendio jugable en primera persona ambientado en la **FICCT (UAGRM, Santa Cruz)**.
El jugador está en clase en el 2do piso a las 18:45; se declara un incendio en el **Laboratorio de Computación** del 1er piso.
Debe dar la alarma, ayudar a otras personas, apagar lo que se pueda y llegar al **punto de encuentro del patio** antes de que el fuego y el humo lo impidan.

Parte de la base hecha en clase (`EvacuacionesClase`: controlador en primera persona, fuego, salud, luces de alarma, persona con NavMesh) y la amplía.

- Motor: **Unity 6000.4.9f1**, URP (Forward+), AI Navigation, Input System, Shader Graph, TextMesh Pro.
- Escena principal: `Assets/Scenes/FICCT.unity`
- Ejecutable Windows: se descarga desde [Releases → v1.0](https://github.com/perzivalh/simulacro-incendio-ficct/releases/tag/v1.0) (`SimulacroFICCT-Windows.zip`), se descomprime y se abre `SimulacroFICCT.exe`.
- **Video del modo guiado (2–3 min):** ver la sección [Video](#video).

## Controles

| Tecla | Acción |
|---|---|
| W A S D / flechas | Moverse |
| Ratón | Mirar |
| Shift | Correr |
| C o Ctrl (mantener) | Agacharse (en el humo se pierde mucha menos vida) |
| E | Interactuar: pulsador de alarma, extintor, puerta cortafuego, ayudar/guiar personas |
| Clic izquierdo (mantener) | Usar el extintor |
| R | Reiniciar (en la pantalla de resultados) |
| F1 | Atajo de presentación: adelanta el fuego / la alarma |
| **G** | **Modo guiado**: el jugador se maneja solo de principio a fin (menos de 3 min) |

## Modo guiado

Con la tecla **G** (durante la clase) o abriendo el juego con `SimulacroFICCT.exe -guiado`, el jugador recorre solo todo el simulacro:

1. Huele el humo y **activa el pulsador de alarma** (corte de luz, luces de emergencia, señales en modo emergencia).
2. **Rescata a Lucía** (herida, aula del extremo oeste del 2do piso).
3. **Guía a Diego**, la persona desorientada.
4. **Toma el extintor** y **apaga el fuego pequeño** del pasillo del 2do piso.
5. Baja y **cierra la puerta cortafuego del laboratorio** (frena el humo).
6. **Rescata a Carlos** (atrapado, 1er piso) y a la **Ing. Rosa** (herida, 3er piso, avanzando agachado en el humo).
7. Como la salida principal se derrumbó, **evacúa por la salida de emergencia** al punto de encuentro y aparece la pantalla de resultados.

Con `-grabar <carpeta>` además guarda cuadros a 30 fps y el audio (así se hizo el video de la entrega).

## Cómo se juega (línea de tiempo)

1. **Clase (≈22 s):** las personas tienen su rutina (caminan por el pasillo, entran y salen de aulas).
2. **Fuego sin alarma:** empieza el fuego en el laboratorio del 1er piso. Si el jugador activa el **pulsador de alarma** (pasillo del 2do piso, junto al aula de inicio) cumple la misión; si no, a los 30 s la dispara el detector.
3. **Emergencia:** suena la alarma, se corta la luz normal (parpadeo) y quedan solo las luces de emergencia y balizas; las señales de SALIDA pasan a modo emergencia. Todos evacúan.
4. **Propagación:** el fuego aparece en zonas nuevas cada pocos segundos y el humo baja desde el techo, piso por piso.
5. **Derrumbe (70 s después de la alarma):** cae parte del techo sobre el **ingreso principal** (punta oeste del pasillo de planta baja). Las personas recalculan su ruta y salen por la **salida de emergencia** (lado este). Las señales que llevaban a la principal se ponen rojas: "BLOQUEADA".
6. **Final:** al llegar al punto de encuentro (o morir, o pasar el tiempo límite) aparece la **pantalla de resultados** con tiempo de evacuación, personas salvadas, evacuados, misiones y éxito/fracaso. Se reinicia con R o con el botón.

## Misiones

| Misión | Dónde | Cómo |
|---|---|---|
| Llegar al punto de encuentro | Patio, círculo verde | Obligatoria para el éxito |
| Rescatar personas (3 + 1 desorientada) | Carlos (atrapado, aula 1-05, 1er piso) · Lucía (herida, aula 2-01) · Ing. Rosa (herida, aula 3-13) · Diego (desorientado, 2do piso) | Tecla **E**: te siguen hasta el punto de encuentro |
| Activar el pulsador de alarma | Pasillo 2do piso | **E** antes de que suene el detector |
| Cerrar la puerta cortafuego | Laboratorio, 1er piso | **E**: el humo de los pisos superiores baja mucho más lento |
| Apagar un fuego pequeño | Pasillo del 2do piso (cerca del extintor) | Tomar el extintor (**E**) y mantener clic |

## Dónde está implementado cada requerimiento

### 1. Ambiente de la FICCT
| Requerimiento | Implementación |
|---|---|
| Edificio de 4 pisos, varias aulas, laboratorio, escalera, patio | `Assets/Editor/ConstructorFICCT.cs` → `Edificio()`, `Interiores()`, `Escalera()`, `Patio()`. Basado en el **Módulo 236** real (fotos de Google Maps y del sitio CUP-FICCT): bloque largo blanco con grilla de aletas verticales, marco gris, celosías en las puntas, techo de calamina a dos aguas, cancha al este. **Planta baja + 4 pisos**, 9–10 ambientes por piso (aulas, Laboratorio de Computación, Dirección, Biblioteca, Centro de Estudiantes, hall), **dos escaleras** (oeste y este), patio con punto de encuentro, toborochis, faroles, bandera y cerco. |
| Dos salidas, una de emergencia | **Ingreso principal en la punta angosta oeste** (como el real: dos columnas gris oscuro, terraza abierta de doble altura en el 1er piso y bloque de celosías arriba) y **salida de emergencia** en la punta este del pasillo de planta baja, con sendero al patio. |
| Colisiones coherentes | Todo muro, losa, peldaño, vidrio y mueble tiene `BoxCollider`; cerco perimetral + muros invisibles; `GestorSimulacro.limitesEscenario` devuelve al jugador si sale del mapa (amplía `LimiteEscenario`). |

### 2. Más personas en movimiento
| Requerimiento | Implementación |
|---|---|
| ≥ 20 personas con NavMesh en distintas aulas y pisos | **27 personas** (`ConstructorFICCT.Personas()`), repartidas 4/5/6/5/4 por piso + 3 a rescatar. `NavMeshSurface` horneado en `HornearNavMesh()`. |
| Actividad propia antes de la alarma | `Persona.cs` → `ActualizarRutina()`: recorren puntos de su piso (aulas y pasillo) con pausas. |
| Evacúan al sonar la alarma | `Persona.AlSonarAlarma()` → `Evacuar()` hacia un lugar del patio. |
| Comportamientos distintos | Cada persona tiene su velocidad (lentos/normales/corredores en pánico), retraso de reacción y ruta (escalera cercana o lejana, salida principal o de emergencia) → `ConfigurarEvacuacion()`. Animación procedural por velocidad en `CuerpoHumano.cs`. |
| Persona desorientada que espera al jugador | **Diego** (`TipoPersona.Desorientada`): al sonar la alarma se queda girando con un "?" hasta que el jugador lo guía con **E**. |

### 3. Misiones extra
| Requerimiento | Implementación |
|---|---|
| ≥ 3 personas atrapadas o heridas, E para que sigan | `Persona.cs` (`Atrapada`, `Herida`): poses sentado/acostado, ícono "!", `Interactuar()` → `ActualizarSeguir()`; al entrar en la zona de encuentro → `GestorSimulacro.RegistrarSalvado()`. |
| Otra misión | Tres extra: `PulsadorAlarma.cs`, `PuertaCortafuego.cs` (frena el humo con `CapaHumo.multiplicadorVelocidad`), apagar fuego con el extintor. |
| Pantalla de resultados + reinicio | `HUD.MostrarResultados()`: tiempo de evacuación, salvados, evacuados, vida, misiones, ÉXITO/FRACASO; botón y tecla R → `GestorSimulacro.Reiniciar()`. |

### 4. Nuevas implementaciones
| Requerimiento | Implementación |
|---|---|
| **Extintor** con raycast y partículas; fuegos grandes no se apagan | `Extintor.cs`: se recoge con E, clic para usar; `Physics.Raycast` desde la cámara + cono, partículas del chorro, carga limitada. `Fuego.Apagar()` devuelve `false` si el fuego es grande (aviso "demasiado grande, evacuá"). |
| **Propagación del fuego y del humo** con corrutinas/temporizadores | `GestorFuego.Propagar()` (corrutina) enciende `PuntoFuego`s por tiempo; `Fuego.cs` crece y pasa de pequeño a grande si no se apaga. `CapaHumo.cs`: capa por piso que baja con el tiempo. |
| Más daño de pie que agachado | `CapaHumo.Update()`: si los ojos (cámara) quedan dentro de la capa → `danoDePie` (9/s); agachado por debajo → `danoAgachado` (1.5/s). `ControladorPrimeraPersona` baja la cámara a 0.85 m. |
| **Ruta bloqueada** con `NavMeshObstacle` + carve | `Derrumbe.cs`: escombros con física + polvo + sonido, activa un `NavMeshObstacle` con `carving` sobre el ingreso principal (oeste); `Persona.Recalcular()` pide la ruta otra vez. |
| **Señalización con Shader Graph** según estado | `Assets/Shaders/SG_SenalSalida.shadergraph` (URP Unlit: Time → Sine → Remap → Lerp de colores, ícono ISO de salida, intensidad HDR). `SenalSalida.cs` cambia `_ColorA/_ColorB/_Parpadeo/_Velocidad/_Intensidad` con `MaterialPropertyBlock`: **Normal** (verde fijo), **Emergencia** (verde parpadeando), **Bloqueada** (rojo parpadeo rápido + texto BLOQUEADA). |
| Corte de luz, quedan solo las de emergencia | `IluminacionEmergencia.cs`: apaga ~120 luces normales y plafones con parpadeo, enciende bloques de emergencia y balizas rojas que laten; ajusta el posproceso. |

## Estructura

```
Assets/
  Editor/ConstructorFICCT.cs      ← genera toda la escena (menú FICCT > Construir escena)
  Editor/TexturasProcedurales.cs  ← ladrillo, cerámica, césped, adoquín, humo, íconos de salida
  Editor/CompilarWindows.cs       ← build (menú FICCT > Compilar ejecutable Windows)
  Scripts/ControladorPrimeraPersona.cs (ampliado: agacharse, correr, sacudida)
  Scripts/Emergencia/ Fuego.cs, SaludJugador.cs, HumoAmbiente.cs (ampliados) + base de clase
  Scripts/Simulacro/  GestorSimulacro, GestorFuego, PuntoFuego, CapaHumo, Persona, CuerpoHumano,
                      Interaccion, Extintor, PulsadorAlarma, PuertaCortafuego, Derrumbe,
                      SenalSalida, IluminacionEmergencia, HUD, SintetizadorAudio
  Shaders/SG_SenalSalida.shadergraph
  Generado/  texturas, materiales, mallas y NavMesh generados
  Scenes/FICCT.unity
```

## Regenerar y compilar desde la consola

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.4.9f1\Editor\Unity.exe" -batchmode -projectPath . -executeMethod ConstructorFICCT.ConstruirDesdeConsola -logFile build-escena.log
& "C:\Program Files\Unity\Hub\Editor\6000.4.9f1\Editor\Unity.exe" -batchmode -projectPath . -executeMethod CompilarWindows.Compilar -logFile build-exe.log
```

## Video

Recorrido completo en modo guiado: [`Video/simulacro_ficct_modo_guiado.mp4`](Video/simulacro_ficct_modo_guiado.mp4)

## Créditos de recursos

- Personajes 3D (`Assets/Modelos/Personajes/*.glb`) y sus animaciones (caminar, quieto, sentarse, trabajar, saludar): modelos propios, importados con glTFast.
- Texturas del fuego y del humo (flipbooks de 8×8 cuadros), edificio, materiales y sonidos: generados por código (`Assets/Editor`, `Assets/Texturas/VFX`).

