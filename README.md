# BidNow

Aplicación universitaria de subastas en pesos colombianos. El catálogo es público. Cada usuario puede comprar, vender y consultar su reputación.

## Ejecutar desde un clon

Instala el SDK de .NET 10. Desde la raíz del repositorio ejecuta en PowerShell:

```powershell
cd BidNow
dotnet build BidNow.slnx
dotnet test BidNow.slnx --no-build
dotnet run --launch-profile http
```

Abre http://localhost:5198. El perfil local activa Development, aplica las migraciones de EF Core a SQLite y carga los datos de prueba. No requiere servidor de base de datos. Para ensayar con relojes nuevos sin borrar tu base, ejecuta estas dos líneas desde la carpeta del proyecto:

```powershell
$env:ConnectionStrings__DefaultConnection = "Data Source=demo-$([guid]::NewGuid()).db"
dotnet run --launch-profile http
```

Laura, Carlos y Sofía entran con el correo de su usuario (por ejemplo, `laura@bidnow.local`, `carlos@bidnow.local` o `sofia@bidnow.local`) y la clave local `User123!`. Administración usa `admin@bidnow.local` y `Admin123!`. Las fotografías de muestra de Unsplash se sirven desde el repositorio.

## Demo de cinco minutos

| Tiempo desde el arranque con base nueva | Acción |
|---|---|
| 0:00–1:00 | Abre el catálogo en dos navegadores. Inicia sesión como Laura en uno y Carlos en el otro. Abre la cámara en ambos. |
| 1:00–2:00 | Laura coloca la primera puja. Carlos ve cambiar el precio y el plazo sin recargar. Carlos supera a Laura por el mínimo que muestra el formulario. |
| 2:00–3:00 | Abre los audífonos y deja vencer su reloj sin pujar. En otra pestaña muestra los filtros del catálogo y el historial de la cámara. |
| 3:00–4:00 | El proceso de cierre revisa cada 30 segundos. Laura aparece como ganadora de los audífonos. Carlos, el vendedor, marca la entrega. Laura califica y abre el perfil público de Carlos. |
| 4:00–5:00 | Entra como administrador. Muestra las métricas y oculta una subasta activa. Actualiza el catálogo público para comprobar el efecto. |

## Arquitectura y reglas

ASP.NET Core MVC y Razor renderizan las pantallas. Bootstrap 5 adapta la navegación. Identity administra cuentas y roles. EF Core persiste los datos y SignalR distribuye las novedades después del guardado.

| Carpeta | Responsabilidad |
|---|---|
| Controllers, Views, ViewModels | Peticiones, presentación y formularios |
| Models, Data | Entidades, contexto, migraciones y carga inicial |
| Services | Validación de pujas, catálogo, gestión y moderación |
| Hubs, Workers | Suscripciones y avisos en vivo, cierre periódico |
| Areas | Administración e interfaz de Identity |
| wwwroot | Recursos locales y cliente de tiempo real |
| BidNow.Tests (junto al proyecto web) | Pruebas del servicio de pujas |

La primera puja debe cubrir el precio inicial. Las siguientes deben alcanzar el precio vigente más el incremento. El vendedor, el líder actual y las cuentas bloqueadas no pueden pujar. El servidor verifica plazo y visibilidad. Una puja aceptada en los últimos dos minutos añade dos minutos al vencimiento anterior. El límite configurado es de cinco solicitudes de puja por diez segundos.

Los montos se guardan como pesos enteros y las fechas en UTC. EF guarda la puja y el nuevo precio en una transacción. Si cambia la versión de la subasta durante la operación, el servicio relee el estado y valida de nuevo, hasta tres intentos. El ganador se determina al cerrar. Vendedor y ganador pueden calificarse una vez por persona y subasta.

## Defensa

Consulta los diagramas, requisitos y preguntas en [la guía de sustentación](docs/sustentacion.md).
