# Obtener el APK desde GitHub, sin instalar el editor de Unity

GitHub compila el proyecto en sus servidores con [GameCI](https://game.ci) cada vez que hay
cambios en `main`. Tú solo descargas el APK.

Unity exige una licencia incluso para compilar en la nube. La licencia Personal es gratis.
GitHub la activa en cada compilación con **tu cuenta de Unity** (correo y contraseña) y la
devuelve al terminar. Es el método «personal» de GameCI.

> Antes se usaba un archivo `Unity_lic.ulf`. Unity ya no permite activar licencias Personal con ese archivo
> en otra máquina: queda ligado a la computadora donde se creó. En la primera prueba eso hizo que Unity
> no habilitara Android. Ya no se usa; si creaste el secret `UNITY_LICENSE`, puedes borrarlo.

## 1. Cuenta de Unity con contraseña

- Necesitas una cuenta de Unity (https://id.unity.com) **con contraseña**.
- Si entras con Google, créale una contraseña con «¿Olvidaste tu contraseña?».
- GameCI recomienda que la contraseña tenga solo letras y números.

## 2. Guardar los secrets en GitHub (una vez)

En https://github.com/Daniel25r/MRPlatform-Unity entra a **Settings → Secrets and variables → Actions → New repository secret**:

| Nombre | Valor |
|---|---|
| `UNITY_EMAIL` | El correo de tu cuenta de Unity |
| `UNITY_PASSWORD` | La contraseña de tu cuenta de Unity |

Los secrets solo los ve GitHub Actions. **No los pegues en ningún chat.**

## 3. Compilar y descargar

1. Ve a la pestaña **Actions** del repositorio → **Compilar APK** → **Run workflow**.
   También se ejecuta solo con cada cambio en `main`.
2. Tarda unos 20–40 minutos la primera vez; luego menos, gracias a la caché.
3. Cuando aparezca la palomita verde ✔, abre la ejecución. Abajo, en **Artifacts**, descarga
   **MRPlatform_Fase0_APK**. Es un `.zip` que contiene el `.apk`.
4. Pasa el `.apk` al teléfono e instálalo. Android pedirá permitir «instalar apps de origen desconocido».

## Si sale una ✘ roja

- **«Faltan secrets del repositorio»**: falta alguno de los dos del paso 2, o tiene otro nombre.
- **Error de activación o licencia**: revisa el correo y la contraseña. Si tu cuenta tiene verificación en dos pasos, la activación puede fallar; avísame.
- **Cualquier otro error**: avísame. Puedo leer el log de la ejecución y corregir el proyecto.

## Qué hace el flujo (`.github/workflows/build-apk.yml`)

1. Comprueba que los secrets existen (`UNITY_EMAIL`, `UNITY_PASSWORD`).
2. Ejecuta las pruebas unitarias de la matemática de lentes y fusión (`dotnet test`).
3. Arranque 1 de Unity 6000.0.58f2: `MRP.EditorTools.MRPCI.Configure`. Configura Android, URP,
   XR (Cardboard + ARCore sin autoarranque), Gradle, los materiales y la escena.
4. Arranque 2: `MRP.EditorTools.MRPCI.Build`. Repasa la lista de comprobación y, si todo está ✔, compila el APK.
5. Sube el APK como artifact (se guarda 30 días).

Que GitHub compile el APK no significa que funcione en el visor. La prueba física sigue pendiente (PENDING DEVICE TEST).
