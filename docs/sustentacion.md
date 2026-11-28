# Sustentación de BidNow

## Requisitos y manual por rol

| Rol | Operaciones y recorrido |
|---|---|
| Visitante | Desde Subastas, busca por texto, filtra por categoría y abre el detalle. Consulta el historial y el perfil del vendedor. |
| Vendedor | En Publicar crea un borrador, agrega imágenes y publícalo desde Mis subastas. Si hay ganador, marca la entrega desde el detalle y califica al comprador. |
| Postor | Abre una subasta activa de otra persona, ingresa un monto que alcance el mínimo y pulsa Pujar. Sigue el resultado en Mis pujas. Si ganas, puedes calificar al vendedor. |
| Administrador | Abre Administración para consultar métricas, gestionar categorías, bloquear usuarios y ocultar o cancelar subastas. |

Los requisitos no funcionales incluyen la consistencia entre puja y precio ante solicitudes simultáneas, autorización y protección antifalsificación en operaciones de escritura, actualización sin recarga y navegación desde móvil. El catálogo y las imágenes de ejemplo funcionan con recursos locales.

## Casos de uso

```mermaid
flowchart LR
 Visitante --> Catalogo[Consultar catálogo y perfiles]
 Usuario --> Catalogo
 Usuario --> Publicar[Crear y publicar subasta]
 Usuario --> Pujar[Colocar y seguir pujas]
 Usuario --> Entregar[Marcar entrega como vendedor]
 Usuario --> Calificar[Calificar a la contraparte]
 Admin --> Moderar[Ocultar o cancelar subasta]
 Admin --> Usuarios[Bloquear o desbloquear cuentas]
 Admin --> Categorias[Gestionar categorías]
 Admin --> Metricas[Consultar métricas]
```

## Entidades del dominio

```mermaid
erDiagram
 ApplicationUser ||--o{ Auction : vende
 ApplicationUser o|--o{ Auction : gana
 Category ||--o{ Auction : agrupa
 Auction ||--o{ AuctionImage : contiene
 Auction ||--o{ Bid : recibe
 ApplicationUser ||--o{ Bid : coloca
 Auction ||--o{ Rating : origina
 ApplicationUser ||--o{ Rating : escribe
 ApplicationUser ||--o{ Rating : recibe
```

## Estados de la subasta

```mermaid
stateDiagram-v2
 [*] --> Draft
 Draft --> [*] : eliminar borrador
 Draft --> Active : publicar
 Active --> Cancelled : cancelar
 Active --> Closed : vence el plazo
 Closed --> Delivered : vendedor confirma entrega con ganador
```

La visibilidad es independiente del estado. El vendedor puede cancelar una activa sin pujas. Con pujas se requiere intervención administrativa.

## Secuencia de puja

```mermaid
sequenceDiagram
 actor P as Postor
 participant C as BidsController
 participant S as BidService
 participant DB as SQLite
 participant H as SignalR
 P->>C: POST con monto y token
 C->>S: PlaceBidAsync
 loop Hasta tres intentos ante conflicto
 S->>DB: Leer subasta, usuario y líder
 S->>S: Validar monto, identidad y plazo
 S->>DB: Insertar puja y actualizar subasta con Version
 alt Conflicto
 DB-->>S: DbUpdateConcurrencyException
 S->>S: Descartar estado leído
 else Guardado
 DB-->>S: Confirmación
 S-->>C: Resultado aceptado
 C->>H: Avisar al grupo y al postor superado
 C-->>P: Confirmar puja
 end
 end
```

## Preguntas de defensa

- **¿Por qué MVC?** El catálogo y los formularios se renderizan en el servidor. JavaScript actualiza los elementos que cambian durante la puja.
- **¿Qué pasa si dos personas pujan a la vez?** El segundo guardado con una versión antigua falla. El servicio relee y vuelve a validar el mínimo contra el precio confirmado.
- **¿Quién decide cuándo termina?** El servidor usa UTC y rechaza pujas vencidas incluso entre dos recorridos del proceso de cierre.
- **¿Puede alguien pujar desde el hub?** El hub permite suscribirse a subastas. La escritura pasa por el controlador autenticado y por las reglas del servicio.
- **¿Qué protege una entrega?** El servidor comprueba el vendedor y el estado. La calificación exige una contraparte válida y un índice único impide duplicados.
