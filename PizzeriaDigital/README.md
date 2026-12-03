# Pizzería Digital Distribuida — Etapa 3 (implementación)

## Cuenta, sesión y pedidos web

La aplicación web sigue un MVC liviano: los archivos HTML y JavaScript de
`PizzeriaDigital.Backend/wwwroot` son la Vista; los controladores REST reciben
y validan las acciones; los modelos de `PizzeriaDigital.Shared` representan el
dominio; y los repositorios ejecutan procedimientos almacenados en MySQL.
`PizzeriaDigital.SQL/PizzeriaDigital.sql` define las tablas y esos
procedimientos.

El alta se hace con `POST /api/sesion/registro`. La contraseña se guarda como
hash generado por ASP.NET Core, y el alta inicia una sesión mediante una cookie
HTTP-only de 60 minutos, siguiendo el patrón de autenticación por cookies del
repositorio CookiEnDotNet. `POST /api/sesion/login` y
`POST /api/sesion/cerrar` inician y cierran la sesión. Las pizzas del usuario
se consultan en `GET /api/pedidos/mios`; cada línea conserva la fecha y hora de
pedido y la entrega estimada (dos minutos desde la compra, en UTC). El
orquestador cancela el procesamiento y marca el pedido con error si supera dos
minutos.
La cookie es `HttpOnly`: no aparece en `document.cookie` por diseño, pero el
navegador la envía automáticamente en las peticiones del mismo sitio.

Las cuentas nuevas son clientes. Para habilitar la cuenta
`admin@pizzeria.local`, registrala primero desde la web, asignale el rol en
MySQL y volvé a iniciar sesión para renovar sus claims:

```sql
UPDATE Cliente
SET Rol = 'Administrador'
WHERE Email = 'admin@pizzeria.local';
```

El panel de administración del catálogo permite agregar pizzas, revisar y
confirmar pedidos de clientes y dar de alta un pedido para un cliente registrado.
Los pedidos creados por clientes quedan pendientes hasta que el administrador
los confirma desde el panel; entonces se envían a Cocina. Los pedidos creados
por el administrador para un cliente se confirman al darlos de alta.

Al instalar una base nueva, ejecutá el script SQL actualizado. Si ya tenés una
base creada anteriormente, ejecutá `PizzeriaDigital.SQL/ActualizarPedidos.sql`
en MySQL antes de volver a confirmar pedidos. Esta migración conserva los
pedidos existentes, completa sus horarios estimados y actualiza los
procedimientos de creación, consulta y administración de pedidos. Para alta de
cuentas y pizzas en una base antigua también deben estar instalados los
procedimientos y columnas correspondientes del script principal.

La API devuelve `400` ante formularios inválidos, `409` si el email ya existe,
`401` ante una sesión ausente o credenciales incorrectas, y `403` ante una
acción administrativa sin rol. Los fallos de MySQL no se convierten en
respuestas exitosas. Los pedidos siguen pasando por el orquestador de Cocina y
Reparto, que deja visible el error si se agotan los reintentos.

Solución .NET 10 con **5 proyectos**:

| Proyecto | Tipo | Rol |
|---|---|---|
| `PizzeriaDigital.Shared` | Librería de clases | Modelos (`Pizza`, `Cliente`, `Pedido`, `EstadoPedido`), DTOs y el protocolo de mensajes por socket |
| `PizzeriaDigital.Backend` | ASP.NET Core Web API | Controladores REST, estáticos web y repositorios MySQL; orquesta Cocina/Reparto por socket |
| `PizzeriaDigital.ServicioCocina` | Consola | Servidor TCP que simula la cocina |
| `PizzeriaDigital.ServicioReparto` | Consola | Servidor TCP que simula el reparto |
| `PizzeriaDigital.Cliente` | Consola | Cliente que consume la API REST |

Corresponde a los diagramas y al contrato de endpoints definidos en la Etapa 1 y la Etapa 2 (ver esos documentos para el diseño completo).

## Requisitos

- [.NET SDK 10.0](https://dotnet.microsoft.com/download) instalado.
- Conexión a internet la **primera vez** que se restauren paquetes (Swashbuckle para Swagger y System.Net.Http.Json), ya que no vienen con el SDK.
- MySQL compatible con `JSON_TABLE` para la persistencia.

## Pruebas

Ejecutá `dotnet test PizzeriaDigital.sln` para correr las pruebas unitarias de
validación del backend. Para probar los dos recorridos completos de la web,
levantá la base y el backend, promovete a administrador en MySQL y definí las
variables `PIZZERIA_ADMIN_EMAIL` y `PIZZERIA_ADMIN_PASSWORD`; luego ejecutá:

```powershell
.\PizzeriaDigital.Backend.Tests\FlujosFuncionales.ps1
```

El guion crea una cuenta y un pedido pendiente, verifica su historial y horarios,
inicia sesión como administrador y confirma el pedido. También registra un
pedido desde el panel y agrega una pizza al catálogo.

## Cómo correrlo (4 terminales, en este orden)

```bash
# 1) Restaurar toda la solución una sola vez
dotnet restore

# 2) Terminal 1: Cocina (mantenerla ejecutando)
dotnet run --project PizzeriaDigital.ServicioCocina

# 3) Terminal 2: Reparto (mantenerlo ejecutando)
dotnet run --project PizzeriaDigital.ServicioReparto

# 4) Terminal 3: Backend (API REST + Swagger)
dotnet run --project PizzeriaDigital.Backend

# 5) Terminal 4: Cliente (opcional, consola interactiva)
dotnet run --project PizzeriaDigital.Cliente
```

> Los clientes pueden crear pedidos aunque los servicios estén detenidos. Antes
> de confirmarlos desde el panel, dejá Cocina y Reparto ejecutándose en sus
> terminales. Si alguno no responde, el pedido queda marcado con error. La
> página de pedidos consulta el estado cada 2 segundos.

Con el Backend corriendo, abrí **http://localhost:9000/swagger** para explorar y
probar los endpoints desde el navegador (Actividad 4 de la Etapa 2), o importalos
en Postman. Las rutas administrativas de pedidos están documentadas en
`PizzeriaDigital.Backend/PedidosAdministrador.http`.

## Modo demo (sin tipear nada)

```bash
dotnet run --project PizzeriaDigital.Cliente -- --demo
```

Registra un cliente de prueba y arma un pedido automáticamente. Para procesarlo,
un administrador debe confirmarlo desde el panel.

## Flujo normal y validaciones

Con Cocina, Reparto y Backend ejecutándose, hacé un pedido desde la web o desde
el Cliente. Un administrador lo confirma desde el panel; Cocina lo prepara y
Reparto lo entrega. El estado avanza de `EsperaConfirmacion` a `EnPreparacion`,
`EnViaje` y `Entregado`.

Para validar errores de entrada, desde Swagger probá `POST /api/pedidos` con un
`pizzaId` que no exista o `POST /api/clientes` sin `direccion`: la API responde
`400 Bad Request` con un mensaje claro.

## Guion de demo controlada y resultados

Para una presentación reproducible, levantá Cocina y Reparto, luego el Backend
y finalmente ejecutá el Cliente con `--demo`.

### Escenario exitoso

El Cliente registra un cliente, crea un pedido de dos Muzzarellas y una Napolitana por `$26800`,
y observa esta secuencia:

```text
EsperaConfirmacion -> EnPreparacion -> EnViaje -> Entregado
ConError: false
```

En paralelo, el Backend registra las delegaciones y confirmaciones; Cocina informa que prepara
el pedido y Reparto informa que lo entrega. La API responde `201 Created` al registrar el pedido,
sin bloquearse hasta que termine toda la preparación.

### Puntos para explicar

- **Responsabilidades:** REST valida y persiste; el Backend orquesta; Cocina y Reparto solo
  procesan mensajes TCP; el Cliente consulta el estado.
- **Procesamiento:** Cocina prepara el pedido y Reparto lo entrega.
- **Consistencia:** el pedido mantiene sus cuatro estados lineales.
- **Observabilidad:** cada log incluye pedido, servicio e intento; el protocolo de sockets es
  texto plano (`TIPO|pedidoId|detalle`) para inspección sencilla.

## Puertos usados

| Servicio | Puerto | Protocolo |
|---|---|---|
| Backend (API REST + Swagger) | 9000 | HTTP |
| Servicio Cocina | 9002 | TCP (socket) |
| Servicio Reparto | 9001 | TCP (socket) |

## Notas de diseño (por qué está hecho así)

- **`EstadoPedido` tiene exactamente 4 valores** (`EsperaConfirmacion`, `EnPreparacion`, `EnViaje`,
  `Entregado`) y solo avanza de forma lineal; nunca se "salta" un estado.
- **El Backend es el único orquestador**: Cocina y Reparto nunca se hablan entre sí ni con el
  Cliente directamente (ver Etapa 2, tabla de responsabilidades).
- **Reintentos con backoff exponencial** solo ante fallos transitorios de red
  (`SocketException`, timeout); un error de protocolo o de datos nunca se reintenta.
- **`ConError` en vez de un 5º estado**: si todo falla, el pedido no "avanza mágicamente" ni
  desaparece; queda en su último estado válido con un flag y el motivo, disponible para quien
  consulte `GET /api/pedidos/{id}`.
- El protocolo de sockets es texto plano línea por línea (`TIPO|pedidoId|detalle\n`) a propósito,
  para que se pueda ver crudo con herramientas como `nc`/Wireshark si se quiere inspeccionar.
