param(
    [string]$BaseUrl = "http://localhost:9000"
)

$ErrorActionPreference = "Stop"
$adminEmail = $env:PIZZERIA_ADMIN_EMAIL
$adminPassword = $env:PIZZERIA_ADMIN_PASSWORD
if ([string]::IsNullOrWhiteSpace($adminEmail) -or
    [string]::IsNullOrWhiteSpace($adminPassword)) {
    throw "Definí PIZZERIA_ADMIN_EMAIL y PIZZERIA_ADMIN_PASSWORD para probar el flujo administrador."
}

function Invoke-PizzeriaApi {
    param(
        [Microsoft.PowerShell.Commands.WebRequestSession]$Session,
        [string]$Method,
        [string]$Path,
        [object]$Body
    )

    $parameters = @{
        Uri = "$BaseUrl$Path"
        Method = $Method
        WebSession = $Session
        ContentType = "application/json"
    }

    if ($null -ne $Body) {
        $parameters.Body = ConvertTo-Json -InputObject $Body -Depth 8
    }

    return Invoke-RestMethod @parameters
}

$suffix = [Guid]::NewGuid().ToString("N").Substring(0, 10)
$clienteSession = New-Object Microsoft.PowerShell.Commands.WebRequestSession
$cuenta = Invoke-PizzeriaApi $clienteSession "POST" "/api/sesion/registro" @{
    nombre = "Prueba funcional"
    email = "prueba.$suffix@example.com"
    password = "Prueba-$suffix-A1"
    telefono = "1111111111"
    direccion = "Calle de prueba 123"
}
$sesion = Invoke-PizzeriaApi $clienteSession "GET" "/api/sesion/actual" $null
if ([string]$sesion.id -ne [string]$cuenta.id) {
    throw "La cookie de sesión no se conservó después del registro."
}

$menu = Invoke-PizzeriaApi $clienteSession "GET" "/api/pizzas" $null
if ($menu.Count -eq 0) {
    throw "El catálogo no devolvió pizzas para crear el pedido."
}

$pedido = Invoke-PizzeriaApi $clienteSession "POST" "/api/pedidos" @{
    items = @(@{
        pizzaId = $menu[0].id
        cantidad = 1
    })
}
$pedidoPendiente = Invoke-PizzeriaApi $clienteSession "GET" "/api/pedidos/$($pedido.id)" $null
if ($pedidoPendiente.confirmadoPorAdmin) {
    throw "El pedido del cliente debería esperar confirmación administrativa."
}
$historial = Invoke-PizzeriaApi $clienteSession "GET" "/api/pedidos/mios" $null
$pedidoGuardado = @($historial | Where-Object { $_.id -eq $pedido.id }) | Select-Object -First 1
if ($null -eq $pedidoGuardado -or $pedidoGuardado.items.Count -eq 0) {
    throw "El pedido confirmado no apareció en el historial del cliente."
}

$pizzaPedida = $pedidoGuardado.items[0]
if ($null -eq $pizzaPedida.fechaHoraPedido -or
    $null -eq $pizzaPedida.fechaHoraEntregaEstimada) {
    throw "La línea de pizza no devolvió fecha/hora de pedido y entrega."
}
Write-Host "OK: registro, cookie, pedido e historial con horarios."

$adminSession = New-Object Microsoft.PowerShell.Commands.WebRequestSession
$null = Invoke-PizzeriaApi $adminSession "POST" "/api/sesion/login" @{
    email = $adminEmail
    password = $adminPassword
}
$clientesAdmin = Invoke-PizzeriaApi $adminSession "GET" "/api/clientes/administracion" $null
if (-not (@($clientesAdmin | Where-Object { $_.id -eq $cuenta.id }))) {
    throw "El cliente registrado no apareció entre los clientes disponibles para administración."
}
$pedidosAdmin = Invoke-PizzeriaApi $adminSession "GET" "/api/pedidos/administracion" $null
if (-not (@($pedidosAdmin | Where-Object { $_.id -eq $pedido.id }))) {
    throw "El pedido del cliente no apareció en el panel administrativo."
}
$confirmado = Invoke-PizzeriaApi $adminSession "POST" "/api/pedidos/$($pedido.id)/confirmar" $null
if (-not $confirmado.confirmadoPorAdmin) {
    throw "El administrador no pudo confirmar el pedido del cliente."
}

$pedidoAdmin = Invoke-PizzeriaApi $adminSession "POST" "/api/pedidos/administracion" @{
    clienteId = $cuenta.id
    items = @(@{
        pizzaId = $menu[0].id
        cantidad = 1
    })
}
if (-not $pedidoAdmin.confirmadoPorAdmin) {
    throw "El pedido dado de alta por el administrador no quedó confirmado."
}

$nombrePizza = "Pizza funcional $suffix"
$nuevaPizza = Invoke-PizzeriaApi $adminSession "POST" "/api/pizzas" @{
    nombre = $nombrePizza
    tamano = "Grande"
    precio = 12345
    ingredientes = @("Muzzarella", "Tomate")
}
$menuActualizado = Invoke-PizzeriaApi $adminSession "GET" "/api/pizzas" $null
if (-not (@($menuActualizado | Where-Object { $_.id -eq $nuevaPizza.id }))) {
    throw "La pizza agregada no apareció en el catálogo consultado desde MySQL."
}
Write-Host "OK: alta de pizza administrador y actualización del catálogo."
