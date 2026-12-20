# MR PLATFORM XR — FASE 0: auditoría y viabilidad (20/12/2026)

Este informe responde a las secciones 2, 3 y 17 del prompt «Quest-Class XR Master Development».

Reglas que sigue:
- Lo **medido** en el teléfono va marcado como medido.
- Lo que falta medir va como **PENDIENTE**.
- Las cifras de Meta Quest 3 son **las publicadas por Meta y la prensa** (fuentes al final). No están medidas por nosotros.

## 0. Lo que sabemos con certeza del equipo actual

| Dato | Valor | Origen |
|---|---|---|
| Visor | VR Shinecon (caja plástica, 2 lentes, frente abatible con la cámara destapada) | Foto del usuario |
| ARCore | `UNSUPPORTED_DEVICE_NOT_CAPABLE` | **Medido** con ArCoreApk en el teléfono (v0.1) |
| Modo VR Cardboard | El mundo 3D se ve en el visor | **Probado** por el usuario (v0.3) |
| Giro de cabeza | Con TrackedPoseDriver + `<XRHMD>` **no giraba**. La v0.4 usa el sensor de Android directamente | **Probado**: el fallo. El arreglo está **PENDIENTE** |
| Parámetros de las lentes | Sin QR escaneado: se usan los de Cardboard v1 (**no son los del Shinecon**) | Menú de la app |
| Modelo del teléfono, pantalla, SoC, RAM, sensores, cámaras, Hz | **PENDIENTE**: el usuario aún no ha compartido el «Informe del teléfono» | — |

> Las filas PENDIENTE se rellenan en cuanto llegue el informe. La app ya lo genera con datos leídos del sistema.

## 1. Comparación de tres configuraciones

| Aspecto | A. Teléfono + Shinecon actual | B. Teléfono Android con ARCore | C. Visor con hardware propio (ref. Quest 3) |
|---|---|---|---|
| Pantalla | 1 pantalla de móvil partida en dos. Resolución **PENDIENTE** | Igual: depende del móvil | 2 pantallas, 2064×2208 **por ojo** (Meta) |
| Resolución útil por ojo | La mitad del ancho de la pantalla, con pérdida por distorsión. La app calcula px/grado en el informe | Igual que A | ~25 px/grado (Meta) |
| Lentes | Lentes asféricas simples del Shinecon. Parámetros **sin verificar** | Igual | Pancake, ajuste de IPD (Meta) |
| Campo de visión | Lo limitan la lente y la pantalla. Se calcula con el modelo Cardboard cuando haya parámetros reales | Igual | 110° H × 96° V según la prensa; Meta cita 104° H en su web |
| Giroscopio / acelerómetro | Los del móvil (frecuencia **PENDIENTE**) | Igual | IMU dedicada |
| Posición (6DoF) | **No**: sin ARCore | **Sí**: ARCore VIO con la cámara trasera | Sí: varias cámaras de seguimiento + IMU |
| Cámaras | 1 trasera útil (la de passthrough) | 1 trasera, compartida entre ARCore y passthrough | 2 RGB para passthrough + cámaras de seguimiento (Meta / prensa) |
| Profundidad | No (sin sensor; sin ARCore Depth) | ARCore Depth **estimada** por movimiento, si el móvil la soporta | Sensado de profundidad: **no confirmado** en las fuentes leídas |
| Manos | Posible con MediaPipe en la cámara trasera. Calidad y retraso **sin medir** | Igual, pero compite con ARCore por la cámara | Seguimiento de manos nativo con cámaras dedicadas |
| Procesamiento | SoC de móvil (**PENDIENTE**) | SoC de móvil | Snapdragon XR2 Gen 2, 8 GB RAM (Meta) |
| Temperatura | Móvil cerrado en una caja de plástico, sin ventilación: riesgo de bajar FPS | Igual, y ARCore suma carga | Disipación diseñada para ello |
| Latencia | Sensor → render → pantalla del móvil; sin reproyección dedicada. **Sin medir** | Igual + ARCore | Reproyección por hardware y pantallas rápidas |
| Audio | Altavoz del móvil o auriculares; audio 3D por software | Igual | Altavoces integrados cerca de los oídos |
| Ergonomía | Peso del móvil delante de la cara; el visor no se ajusta al IPD de forma fina | Igual | Diseño de producto con correas y contrapesos |

## 2. Tabla obligatoria: funciones de Quest 3 frente a este teléfono

| Función de Quest 3 | Hardware necesario | ¿Compatible con mi teléfono? | Alternativa | ¿Requiere hardware nuevo? |
|---|---|---|---|---|
| Visión estéreo 3D | Pantalla + lentes + render por ojo | **COMPATIBLE** (probado: el mundo se ve) | — | No |
| Giro de cabeza 3DoF | Giroscopio + acelerómetro | **COMPATIBLE** (arreglo v0.4 PENDIENTE de prueba) | — | No |
| Corrección de lentes exacta | Parámetros reales del visor | **COMPATIBLE CON LIMITACIONES**: faltan los del Shinecon | QR del visor o calibración manual guiada | No |
| Alta resolución (~25 px/grado) | Pantallas XR dedicadas | **IMPOSIBLE EN LA CONFIGURACIÓN ACTUAL**: una pantalla de móvil partida en dos da mucho menos (cifra exacta PENDIENTE) | Máxima nitidez útil: render 1:1 en el centro, MSAA | Sí |
| 90–120 Hz | Pantalla rápida | **PENDIENTE**: depende de los modos del móvil. Nunca se fuerza | Usar el máximo modo real que tenga la pantalla | Según el móvil |
| Caminar con seguimiento real (6DoF) | Cámaras + IMU + VIO (ARCore o propio) | **IMPOSIBLE EN LA CONFIGURACIÓN ACTUAL** (ARCore no compatible) | Caminar en el sitio (v0.4), teletransporte, joystick | Sí: móvil con ARCore o sensor externo |
| Límite de seguridad (Guardian) | 6DoF + mapa del cuarto | **IMPOSIBLE EN LA CONFIGURACIÓN ACTUAL** | Modo sentado / de pie quieto | Sí |
| Passthrough en color | Cámara(s) frontales | **COMPATIBLE CON LIMITACIONES**: 1 cámara = imagen **monocular y plana** | Passthrough 3DoF (v0.2) | Para estéreo: sí (2 cámaras) |
| Passthrough estéreo con profundidad | 2 cámaras RGB + reproyección | **REQUIERE HARDWARE ADICIONAL** | — | Sí |
| Seguimiento de manos | Cámara(s) + modelo de visión | **COMPATIBLE CON LIMITACIONES** (por demostrar): solo con las manos delante de la cámara trasera; con la luz del cuarto; retraso por medir | MediaPipe Hands en la cámara trasera | No (para empezar) |
| Agarrar objetos con las manos | Manos + física | **COMPATIBLE CON LIMITACIONES**: depende de que las manos funcionen. Sin profundidad real, la distancia de la mano se estima por su tamaño | Mano estimada + rayo / pellizco | No |
| Mandos con seguimiento | Mandos con LEDs/IR + cámaras | **REQUIERE HARDWARE ADICIONAL** | Mando Bluetooth sin seguimiento (botones y joystick) | Opcional |
| Planos, anclajes, oclusión de la habitación | ARCore o sensores de profundidad | **IMPOSIBLE EN LA CONFIGURACIÓN ACTUAL** | — | Sí |
| Audio espacial | Software + auriculares | **COMPATIBLE** (con auriculares; por medir) | — | No |
| Ventanas espaciales world-locked | Seguimiento estable | **COMPATIBLE CON LIMITACIONES**: estables al girar, pero no al caminar físicamente (no hay 6DoF) | — | No |
| Cine / 360° / 180° | Decodificador de vídeo | **COMPATIBLE** (por probar los códecs) | — | No |
| PC VR / streaming | Red + códec + baja latencia | **COMPATIBLE CON LIMITACIONES**: sin probar. Depende del Wi-Fi | — | No |
| Uso prolongado sin calentarse | Disipación | **COMPATIBLE CON LIMITACIONES**: hay que medir la temperatura en sesiones de 15–30 min | Perfiles de calidad que bajan la carga | — |

## 3. Respuesta honesta (sección 17)

**¿Puede el equipo actual dar una experiencia comparable a Quest 3?** **No.** Faltan tres cosas que el software no puede crear:

1. **Seguimiento de posición (6DoF).** Sin ARCore ni cámaras de seguimiento, el teléfono no sabe dónde está en el cuarto. Integrar el acelerómetro para estimar la posición deriva metros en segundos. Por eso no se hace ni se finge.
2. **Resolución y óptica.** Una pantalla de móvil partida en dos con lentes simples no llega a ~25 px/grado ni a la claridad de una lente pancake.
3. **Passthrough estéreo y profundidad.** Con una sola cámara la imagen es plana.

**1. Qué se puede lograr con el teléfono actual (Generación A):**
- VR 3DoF de buena calidad: estéreo, lentes calibradas, giro sin retraso y mundos 3D a escala real.
- Audio espacial.
- Interacción por mirada, y por manos si la prueba de cámara sale bien.
- Juegos, cine, ventanas y passthrough monocular.
- Locomoción virtual cómoda: teletransporte, giro por pasos y caminar en el sitio, siempre como alternativa y nunca como 6DoF.

**2. Qué se puede lograr con otro teléfono compatible con ARCore (mismo visor):**
- Todo lo anterior, más **6DoF real** (caminar de verdad), planos, anclajes y, en algunos modelos, profundidad estimada y oclusión.
- El software ya tiene los Modos B/C preparados. Se activarían solos al detectar ARCore compatible.
- Antes de comprarlo, hay que verificar el móvil en la lista oficial de Google de dispositivos compatibles con ARCore.

**3. Qué hardware adicional haría falta para acercarse más:**
- Un móvil con ARCore (el paso más barato y con más impacto).
- Auriculares.
- Opcional: un mando Bluetooth.
- A largo plazo: hardware propio (Generación B).

**4. Arquitectura de una nueva generación:** ver la sección 5.

**5. Qué software actual se conserva:**
- Modelo matemático de lentes y sus pruebas.
- Sistema de diagnóstico y registro.
- Rigs de render y capa de proveedores XR.
- Mundo procedural.
- UI 3D y puntero por mirada.
- Juego y CI de GitHub.

**6. Qué hay que rediseñar:**
- **Capa de capacidades:** el código debe preguntar «¿hay 6DoF? ¿hay manos? ¿hay profundidad?» en vez de depender de «Cardboard» o «ARCore».
- **Interacción:** separar las entradas (mirada, manos, mando) de las acciones.
- **Gestor de ventanas** independiente del panel actual.

## 4. Generación A: MR PLATFORM MOBILE (plan con el teléfono actual)

| Prioridad | Trabajo | Estado |
|---|---|---|
| 1 | Giro 3DoF estable y sin retraso. Medir la frecuencia del sensor y los FPS | v0.4, PENDING DEVICE TEST |
| 2 | Lentes del Shinecon: escanear su QR o calibración guiada (distancia entre lentes, distorsión) | Por hacer |
| 3 | **PRESENCE LAB**: habitación a escala real (1 unidad = 1 m), objetos a varias distancias, puertas, ventanas, muebles, luz y sombras, sonido ambiente | Por hacer: parte del cuarto actual |
| 4 | Medidas reales en el visor: FPS, tiempo de frame, temperatura y sesiones de 15 min | Herramientas hechas; faltan las pruebas |
| 5 | Comodidad: teletransporte, giro por pasos, modo sentado / de pie, viñeta | Viñeta + caminar en el sitio hechos (v0.4) |
| 6 | Prueba de manos: ¿ve la cámara trasera tus manos dentro del visor con calidad suficiente? Solo si sí → manos 3D | Por hacer |
| 7 | Física, ventanas, cine, sistema XR… (fases siguientes) | — |

## 5. Generación B: MR PLATFORM XR (informe de ingeniería de producto)

No se compra ni se elige ningún componente concreto. Esta es la **arquitectura**. Cada pieza tendrá que elegirse con su hoja de datos real.

| Componente | Función | Por qué es necesario / qué resuelve | Software que necesita | Conexión con el sistema | Limitaciones |
|---|---|---|---|---|---|
| Procesador XR dedicado (SoC con GPU y aceleradores de visión) | Renderizar dos ojos a alta frecuencia y procesar cámaras | Un móvil reparte su potencia con otras tareas; un SoC XR trae bloques para seguimiento y reproyección | SO + drivers + runtime OpenXR | Centro de todo: recibe cámaras e IMU y envía a las pantallas | Coste, consumo, calor; normalmente solo se venden a fabricantes |
| Dos pantallas XR (una por ojo, alta densidad, alta frecuencia y baja persistencia) | Imagen nítida y fluida | Sube los px/grado y reduce el desenfoque al girar | Driver de pantalla + compositor con reproyección | Salida de vídeo del SoC | Disponibilidad para particulares, coste |
| Óptica pancake (u otra plegada) + ajuste de IPD | Enfocar la pantalla cerca del ojo con visor fino | Menos peso delante, más nitidez en los bordes | Perfil de distorsión y aberración medido en laboratorio | Delante de las pantallas | Pierde brillo (exige pantallas más brillantes); diseño óptico complejo |
| Cámaras de seguimiento (≥ 2, gran angular, obturador global) | Ver el entorno para calcular la posición (VIO/SLAM) | **Esto da el 6DoF** que hoy falta | SLAM / VIO + fusión con la IMU | Al SoC, sincronizadas con la IMU | Fallan con poca luz o paredes lisas; necesitan calibración de fábrica |
| Dos cámaras RGB frontales a la distancia de los ojos | Passthrough en color **estéreo** | Resuelve el passthrough plano actual | Corrección de perspectiva (reproyección a los ojos) | Al SoC con baja latencia | Latencia y ancho de banda; calibración entre cámaras |
| IMU dedicada (giroscopio + acelerómetro de alta frecuencia) | Orientación sin retraso | Base del giro y de la predicción | Filtro de fusión | Al SoC con marca de tiempo | Deriva; necesita la ayuda de las cámaras |
| Sensor de profundidad (luz estructurada, ToF o estéreo activo) | Malla de la habitación, oclusión | Profundidad real en vez de estimada | Reconstrucción de malla | Al SoC | Alcance limitado; consumo |
| Seguimiento de manos | Manos como mando | Interacción natural | Modelo de visión de manos | Usa las cámaras de seguimiento | Manos fuera de la vista de las cámaras = se pierden |
| Audio espacial (altavoces cerca del oído + micrófonos) | Sonido 3D sin auriculares | Presencia | HRTF / motor de audio | Códec de audio del SoC | Fugas de sonido |
| Mandos opcionales (con LEDs/IR seguidos por las cámaras) | Precisión en juegos | Botones y respuesta táctil | Seguimiento de constelación | Bluetooth + cámaras | Coste extra |
| Gestión térmica (disipador, ventilador) | Mantener FPS estables | Evita que el procesador baje la velocidad por calor | Control térmico | Alrededor del SoC | Peso y ruido |
| Batería (posición trasera = contrapeso) | Autonomía | Equilibra el peso | Gestión de energía | Alimenta todo | Peso contra duración |
| Conectividad (Wi-Fi de última generación, USB-C) | Streaming de PC, actualizaciones | PC VR inalámbrico | Pila de streaming | SoC | Latencia de red |
| Ergonomía (correas, almohadilla, ajuste de IPD) | Comodidad durante horas | Una mala ergonomía arruina la experiencia | — | Estructura | Pruebas con personas |
| SO XR (Android/AOSP + runtime OpenXR + compositor) | Apps, ventanas, seguridad | Plataforma para terceros | OpenXR, compositor, tienda | Encima del hardware | Enorme esfuerzo de software |

**Software que se reutiliza en la Gen B:** si MR Platform se apoya en una capa de capacidades y en OpenXR, la UI, los mundos, la física, las ventanas y los juegos se pueden llevar a un visor propio o a uno OpenXR existente sin reescribirlos.

## 6. Decisiones que dependen del usuario (no las tomo yo)

- Comprar o no un móvil compatible con ARCore (el paso de más impacto por menos dinero).
- Usar o no auriculares y un mando Bluetooth.
- La Gen B es un proyecto de hardware. Necesita presupuesto, proveedores y prototipos físicos.

## Fuentes

- Meta Quest 3, página oficial: https://www.meta.com/quest/quest-3/
- UploadVR, especificaciones de Quest 3: https://uploadvr.com/quest-3-specs
- GSMArena, lanzamiento de Quest 3 (XR2 Gen 2): https://m.gsmarena.com/meta_quest_3_debuts_with_higher_res_displays_and_snapdragon_xr2_gen_2_chip_-amp-60054.php
- Wikipedia, Meta Quest 3: https://en.wikipedia.org/wiki/Meta_Quest_3
