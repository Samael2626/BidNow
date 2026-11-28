# BidNow

Aplicación universitaria de subastas en pesos colombianos. El catálogo es público. Cada usuario puede comprar, vender y consultar su reputación.

## Ejecutar desde un clon

Necesitas Git, el **SDK de .NET 10** y PowerShell. Si ya tienes el proyecto abierto en la carpeta que contiene `BidNow.slnx`, salta al paso 2.

**1. Descargar.** Desde la carpeta donde quieras guardar el proyecto:

```powershell
git clone https://github.com/Samael2626/BidNow.git
cd BidNow
```

Ahora estás en la raíz del repositorio, donde está este README. Entra al proyecto web:

```powershell
cd BidNow
```

**2. Compilar, probar y arrancar.** Ejecuta desde la carpeta que contiene `BidNow.slnx`. Copia solo los comandos del bloque siguiente. El primero debe mostrar un SDK de la serie 10.0.

```powershell
dotnet --list-sdks
dotnet build BidNow.slnx
dotnet test BidNow.slnx --no-build
dotnet run --launch-profile http
```

Abre http://localhost:15398. El perfil local activa Development, aplica las migraciones de EF Core a SQLite y carga los datos de prueba. No requiere servidor de base de datos. Para ensayar con relojes nuevos sin borrar tu base, ejecuta estas dos líneas desde la carpeta del proyecto:

```powershell
$env:ConnectionStrings__DefaultConnection = "Data Source=demo-$([guid]::NewGuid()).db"
dotnet run --launch-profile http
```

Laura, Carlos y Sofía entran con el correo de su usuario (por ejemplo, `laura@bidnow.local`, `carlos@bidnow.local` o `sofia@bidnow.local`) y la clave local `User123!`. Administración usa `admin@bidnow.local` y `Admin123!`. Las fotografías de muestra de Unsplash se sirven desde el repositorio.

## Cómo comprobar el servidor

Deja abierta la consola de `dotnet run`. Cuando aparezca `Now listening on`, abre [el catálogo local](http://localhost:15398). Desde otra consola puedes ejecutar `(Invoke-WebRequest http://localhost:15398 -UseBasicParsing).StatusCode`; el resultado esperado es `200`. Para detener el servidor pulsa **Ctrl+C** en la primera consola. Si vuelves a arrancar con la misma base, las pujas y entregas persisten.

Si aparece un error de proyecto inexistente, ejecuta `Get-ChildItem BidNow.slnx` para comprobar la carpeta. Si el puerto 15398 está ocupado o Windows lo tiene reservado, detén la instancia anterior o ejecuta `dotnet run --launch-profile http -- --urls http://localhost:15399` y abre ese puerto. Si la cámara ya terminó, usa la orden de base nueva indicada arriba. Para volver a la base habitual, detén la app, ejecuta `Remove-Item Env:ConnectionStrings__DefaultConnection -ErrorAction SilentlyContinue` y arráncala otra vez.

## Pruebas manuales por función

Usa una ventana normal para Laura y una privada para Carlos. Dos pestañas del mismo perfil comparten sesión. Para las pruebas generales puedes tomarte tu tiempo. Para la prueba de cierre usa una base nueva y sigue el guion de cinco minutos de la siguiente sección. Deja el bloqueo de usuarios para el final.

| Qué probar | Acción | Resultado esperado |
|---|---|---|
| Catálogo público | Sin sesión, busca «bicicleta», pulsa **Filtrar** y abre el resultado. Prueba categoría, estado y orden. Busca después un texto inexistente. | Ves la ficha, imágenes, precio y plazo. La búsqueda vacía de resultados ofrece volver al catálogo. |
| Registro y sesión | En **Registrarse**, usa un nombre visible, un correo nuevo y una clave como `Prueba123!`. Cierra sesión e intenta entrar primero con una clave incorrecta y después con la correcta. | La clave incorrecta se rechaza. Con la correcta, la barra muestra tu nombre y las opciones de usuario. |
| Acceso por rol | Sin sesión, visita `/Bids/Mine`. Luego entra como Laura y abre `/Admin`. | El primer recorrido pide iniciar sesión. El segundo deniega el acceso a administración. |
| Crear y editar | Como Laura, abre **Publicar**. Crea «Mesa de ensayo», escribe una descripción de al menos 20 caracteres, selecciona Hogar, precio inicial 100000, incremento 5000 y cierre mañana. Abre el borrador desde **Mis subastas** y cambia el título. | El borrador conserva los cambios. Carlos aún no lo encuentra en el catálogo. |
| Imágenes | Edita el borrador. Usa dos JPG de `wwwroot/seed`, cambia el orden, guarda y comprueba la portada. Quita una foto. Prueba también una selección que supere cinco imágenes en total. | La portada sigue el orden guardado y desaparece la foto retirada. El máximo es cinco imágenes de hasta 3 MB cada una, en JPEG, PNG o WebP. |
| Publicar y comprobar propiedad | Publica la mesa y búscala como Carlos. Copia su ID desde la URL del detalle e intenta abrir `/Auctions/Edit/ID` como Carlos, sustituyendo ID por ese número. | La mesa aparece activa. Carlos puede pujar, pero el servidor le impide editar la subasta de Laura. |
| Primera puja y mínimo | Como Carlos, abre la mesa. Intenta 99000 y luego 100000. Abre la misma ficha como Sofía e intenta 104000 y después 105000. | Se aceptan 100000 y 105000. El historial tiene dos pujas válidas y el precio queda en 105000. |
| Líder y vendedor | Tras la puja de Sofía, revisa la ficha como Sofía y luego como Laura. | La líder no puede superarse a sí misma y la vendedora no puede pujar por su mesa. |
| Mis pujas en vivo | Con datos iniciales, Laura abre **Mis pujas**. Carlos abre «Lámpara de pie estilo industrial» y ofrece 170000. Observa la ventana de Laura sin recargar. | El precio cambia y Laura pasa de **Ganando** a **Superado**. La puja aparece en la cuenta de Carlos. |
| Cancelar y eliminar | Crea otro borrador y elimínalo. Crea una subasta de prueba, publícala y cancélala antes de recibir pujas. Intenta cancelar la mesa después de recibir pujas. | El borrador desaparece. La subasta sin pujas queda cancelada. La mesa con pujas sigue activa; solo administración puede cancelarla. |
| Entrega y reputación | Para probar sin esperar al reloj, abre «Vinilos clásicos de salsa» desde el catálogo de finalizadas. Como Sofía, marca la entrega. Como Laura, califica a Sofía con 5 y un comentario. Abre su perfil. | La subasta queda **Entregada**. El perfil refleja la calificación y el comentario. Laura solo puede calificar esa operación una vez. |
| Móvil | Reduce la ventana a unos 390 px, abre el menú y entra en **Mis pujas**. | El menú se despliega y la tabla permite desplazamiento horizontal para leer las columnas. |

### Administración

Entra como `admin@bidnow.local` y abre **Administración**.

1. **Tablero.** Comprueba las métricas de subastas activas, pujas de hoy, usuarios, bloqueados, ventas y monto total.
2. **Categorías.** Crea «Ensayo», cámbiala a «Ensayo final» y bórrala. Intenta borrar Tecnología. La categoría vacía se elimina y la categoría con subastas se conserva.
3. **Moderación.** Oculta la mesa y actualiza el catálogo de Carlos. Desaparece. Vuelve a mostrarla y comprueba que reaparece. Cancélala desde administración y comprueba el estado en **Mis subastas** de Laura.
4. **Bloqueo.** Deja abierta una sesión de Carlos. Desde Usuarios, bloquéalo. Sus subastas activas se ocultan y un inicio de sesión nuevo se rechaza. Pasado un minuto, visita una ruta protegida con la sesión anterior. Desbloquéalo y comprueba que puede entrar otra vez. Para recuperar la visibilidad de sus subastas, muéstralas desde administración.

### Pruebas automáticas

Desde la carpeta de `BidNow.slnx`, ejecuta `dotnet test BidNow.slnx --logger "console;verbosity=normal"`. Deben pasar **11 pruebas**. Cubren pujas válidas, mínimos, vendedor, líder, vencimiento, bloqueo, extensión dentro y fuera de la ventana final y dos casos de concurrencia. Para repetir solo las dos pruebas de pujas simultáneas, usa `dotnet test BidNow.slnx --filter "FullyQualifiedName~ConcurrentBids"`. El recorrido manual anterior comprueba las pantallas y los permisos que el conjunto de pruebas del servicio no ejercita.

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
