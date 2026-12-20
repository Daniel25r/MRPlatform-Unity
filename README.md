# MR Platform: Unity, Fase 0 (probador de viabilidad)

Base VR/MR para un teléfono Android dentro de un visor Cardboard o Shinecon.
Esta fase **solo** demuestra si la base funciona en tu teléfono: estéreo, lentes, head tracking,
6DoF con ARCore, FPS, latencia estimada y capacidades del teléfono.

**Estado: PENDING DEVICE TEST.** Nada se ha probado aún en un teléfono real.

- **APK sin instalar Unity (GitHub Actions):** [docs/GITHUB_APK.md](docs/GITHUB_APK.md)
- Compilar en tu computadora con Unity: [docs/GUIA_INSTALACION.md](docs/GUIA_INSTALACION.md)
- Versiones exactas: [docs/VERSIONES.md](docs/VERSIONES.md)
- Auditoría, conflicto Cardboard↔ARCore, limitaciones y estado de cada función: [docs/FASE0_AUDITORIA.md](docs/FASE0_AUDITORIA.md)

## Estructura

```
Packages/manifest.json   Paquetes con versiones fijas (ver docs/VERSIONES.md)
ProjectSettings/         Solo ProjectVersion.txt; el resto lo genera y configura Unity
.github/workflows/       Compilación del APK en GitHub
Assets/MRPlatform/
  Math/         Modelo de lentes (portado del SDK Cardboard), parámetros del visor, fusión de pose, estadísticas
  Runtime/      App: modos A/B/C, rigs estéreo, tracking, escena de prueba, UI, diagnóstico
  Editor/       Menús «MR Platform» para instalar, configurar y compilar
  Tests/Editor/ Pruebas NUnit (también se ejecutan fuera de Unity con tools/mathtests)
tools/mathtests/  Proyecto dotnet para ejecutar las pruebas sin Unity
```

## Ejecutar las pruebas sin Unity

```bash
dotnet test tools/mathtests
```
