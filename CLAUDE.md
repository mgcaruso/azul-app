# Azul API: guía para trabajar en el código

API de **Azul Encuentra**, directorio hiperlocal de servicios de Azul (Buenos Aires): "Necesito X, ¿quién lo hace en Azul?". ASP.NET Core Web API (.NET 10), C#, EF Core, PostgreSQL. El front está en `../azul-web` (tiene su propio `CLAUDE.md`).

Las decisiones de producto viven en el **documento maestro** del proyecto (`azul/00-contexto-maestro.md`, fuera de este repo). Este archivo solo junta las reglas estables para el código. Si una tarea choca con algo de acá o cambia una decisión de producto, frená y preguntale a Guada; no la reabras por tu cuenta.

## Cómo trabajar con Guada

- Hablá en español rioplatense, corto, con foco en simplicidad: es una sola desarrolladora y no quiere sobreingeniería. Menos piezas antes que más.
- **Guiá, no resuelvas.** El proyecto es para que ella aprenda backend y arquitectura. Proponé el plan, después un paso por vez con el porqué de cada pieza, y revisá lo que escribe. Escribí el código vos solo cuando lo pide ("hacelo", "escribilo vos"). Si no está claro, preguntá una vez.
- Si ves un problema serio en una decisión tomada, explicá el trade-off y dejá que elija ella.
- **No commitear ni pushear sin que lo pida. Nunca pushear:** lo hace ella. Los commits locales llevan `git -c core.autocrlf=true -c user.name=Guadalupe -c user.email=mguadalupecaruso@gmail.com`. Mensajes de commit en inglés.
- Nunca poner secretos en archivos del repo (van en user-secrets en desarrollo y en Secret Manager en producción).

## Idioma (regla dura)

- **Todo el código en inglés:** identificadores, comentarios, mensajes de log, mensajes de excepciones y de validación, scripts y nombres de archivo. Nada de texto en español en el código.
- La API **no manda texto para la persona**: manda un `code` (y datos como `field`). El texto en español lo arma el front a partir del `code`; el front nunca muestra el `detail` de la API. El `detail` es solo para quien depura, en inglés.
- Los documentos (`docs/`, `LEEME`, este archivo) quedan en español.
- Hay código viejo con comentarios y mensajes en español. Si tocás un archivo así, avisá en lugar de reescribirlo todo en silencio.

## Estilo de código

- **Primary constructors** para inyectar dependencias (`public class CategoryService(AppDbContext dbContext) : ICategoryService`).
- **DTOs como clases con propiedades** `{ get; set; }`, en `DTOs/<Entidad>/`. Sin `required` de C#.
- **Validación de entrada con FluentValidation**, un validador por DTO en `Validators/` (`<Dto>Validator`). Las entidades usan DataAnnotations solo para el esquema (`[MaxLength]`, etc.).
- **Sin `CancellationToken`** en servicios ni controladores por ahora.
- Lógica en `Services/<Entidad>/` detrás de una interfaz; los controladores solo hacen el camino feliz. Los servicios reciben el `userId` como parámetro, no leen `HttpContext`.
- Consultas: proyección a DTO con `Select` (sin traer entidades enteras), paginación por offset con `Common/Pagination` (`hasMore`, sin total), evitar N+1. Sin caché, salvo las métricas del panel admin (5 minutos en memoria).
- El servicio se llama **`Offering`** en C# y en la base; la URL pública sigue siendo `/api/services`.

## Errores

- Por **excepciones**: los servicios tiran una subclase de `AppException` (`Common/Exceptions`: `NotFoundException`, `ConflictException`, `ValidationFailedException`, `UnauthorizedException`, ...). Sin HTTP dentro de la excepción.
- `Common/ErrorHandling/AppExceptionHandler` las traduce a **ProblemDetails** con `code`, `field`, `errors` y `traceId`. Lo desconocido es 500 y se loguea con el stack.
- Pasá datos, no mensajes: el `code` y los datos en extensiones. Sin catálogos de errores por entidad. `SaveChangesSafeAsync` quedó afuera a propósito.
- Un `code` nuevo o cambiado es un cambio de contrato: el front tiene que sumar su traducción. Avisalo.

## Seguridad y sesión

- Login con Google (`Google.Apis.Auth`) y sesión por **cookie** de ASP.NET Identity (`azul.session`, HttpOnly, SameSite=Lax). El sitio va solo por https: desde el 28/12/2026 Cloudflare redirige todo http a https ("Always Use HTTPS"), porque la cookie Secure se pierde en una página http.
- El front y la API comparten dominio: el Worker de Cloudflare reenvía `/api/*` a Cloud Run con `X-Client-IP` y `X-Proxy-Secret` (`TrustedProxyClientIpMiddleware`). Los rate limits son por IP.
- Único rol: `Admin` (`[Authorize(Roles = AppRoles.Admin)]` en `AdminControllerBase`). "Ser prestador" no es un rol: es tener una ficha (User 1 a 0..1 Provider).
- Las rutas de "lo mío" (`/api/me/provider`) no llevan id: el dueño sale del claim de la cookie.
- Las fichas públicas se identifican por **`PublicCode`** (8 caracteres al azar, nunca cambia). No exponer el id entero en rutas públicas nuevas.
- Prelanzamiento: `Launch:IsPrelaunch` oculta búsqueda y fichas públicas (`[HiddenDuringPrelaunch]`, 404 `not_available_yet`). Se cambia junto con `VITE_PRELAUNCH` del front.

## Base, migraciones y deploy

- Desarrollo: `docker compose up -d` (Postgres en el puerto 5433 y Seq). La API corre desde Rider. Swagger en `/swagger`. Los tests de integración necesitan la base levantada.
- Producción: Neon (Postgres) y Cloud Run (`azul-api`, proyecto `azul-encuentra`, `southamerica-east1`).
- **Toda migración nueva necesita backup antes.** Orden en producción, siempre a mano desde GitHub Actions ("Run workflow", que es la aprobación de Guada): **Backup DB → Migrar base → Deploy API**, y **Deploy front** aparte si cambió el front. "Deploy API" falla si quedan migraciones pendientes.
- Plan B sin Actions: `scripts/migrate-db.sh` y `scripts/deploy-api.sh` (ver `scripts/LEEME-deploy.md`).
- Si agregás una variable de entorno o un secreto, hay que sumarlo a `deploy/cloudrun-env.yaml` o a `--set-secrets` de `deploy-api.yml`, o la API no arranca. Los archivos de `.github/workflows/` los edita Guada.

## Comandos

`dotnet build` · `dotnet test` (con `docker compose up -d`) · `dotnet ef migrations add <Name> -p src/Azul.Api` · `dotnet ef migrations list -p src/Azul.Api`. Antes de dar algo por hecho: build sin warnings y tests en verde.

## Entorno (Windows / Git Bash, también Mac)

- Los scripts locales son bash (`scripts/*.sh`), no PowerShell: corren en Git Bash y en Mac.
- Archivos con CRLF y BOM: al editarlos, mantené el fin de línea y el BOM.
- Para SQL con bloques `DO`, usar `psql` dentro del contenedor; la consola de Rider los rompe.
