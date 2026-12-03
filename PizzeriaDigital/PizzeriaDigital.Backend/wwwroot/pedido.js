// =====================================================
// Pedido, sesión con cookie, confirmación e historial.
// =====================================================

let menu = [];
let clienteActual = null;
let pedidoEnSeguimiento = null;
let intervaloSeguimiento = null;

function mostrarCarrito() {
  const carrito = leerCarrito();
  let filas = '';
  let total = 0;

  for (const item of carrito) {
    const pizza = menu.find(p => p.id === item.pizzaId);
    if (!pizza) continue;

    total += pizza.precio * item.cantidad;
    filas += `
      <div class="cart-row">
        <strong>${escaparHtml(pizza.nombre)}</strong>
        <small>${item.cantidad} x ${formatearPrecio(pizza.precio)}</small>
        <div class="cart-actions">
          <button type="button" aria-label="Quitar una unidad" data-quitar="${pizza.id}">−</button>
          <span>${item.cantidad}</span>
          <button type="button" aria-label="Agregar una unidad" data-sumar="${pizza.id}">+</button>
        </div>
      </div>`;
  }

  if (!filas) {
    filas = '<p class="empty-state">Todavia no elegiste pizzas.<br><a href="index.html#menu">Ir al catalogo →</a></p>';
  }

  const cantidad = contarPizzas(carrito);
  obtener('items-carrito').innerHTML = filas;
  obtener('contador-carrito').textContent = cantidad;
  obtener('total-carrito').textContent = formatearPrecio(total);
  obtener('boton-confirmar').disabled = cantidad === 0 || clienteActual === null;

  document.querySelectorAll('[data-quitar]').forEach(boton => {
    boton.addEventListener('click', () => cambiarYMostrar(Number(boton.dataset.quitar), -1));
  });
  document.querySelectorAll('[data-sumar]').forEach(boton => {
    boton.addEventListener('click', () => cambiarYMostrar(Number(boton.dataset.sumar), 1));
  });
}

function cambiarYMostrar(pizzaId, diferencia) {
  cambiarCantidad(pizzaId, diferencia);
  actualizarContadorNav();
  mostrarCarrito();
}

function mostrarEstadoSesion(cliente) {
  clienteActual = cliente;
  obtener('formularios-cuenta').hidden = cliente !== null;
  obtener('sesion-activa').hidden = cliente === null;
  obtener('cliente-actual').textContent = cliente
    ? `Sesión iniciada como ${cliente.nombre} (${cliente.email}).`
    : '';
  mostrarCarrito();
}

obtener('formulario-cliente').addEventListener('submit', async evento => {
  evento.preventDefault();
  const aviso = obtener('resultado-cliente');
  mostrarMensaje(aviso, 'Creando tu cuenta...', true);

  try {
    const cliente = await llamarApi('/sesion/registro', 'POST', {
      nombre: obtener('cliente-nombre').value.trim(),
      email: obtener('cliente-email').value.trim(),
      password: obtener('cliente-password').value,
      telefono: obtener('cliente-telefono').value.trim(),
      direccion: obtener('cliente-direccion').value.trim()
    });

    mostrarEstadoSesion(cliente);
    mostrarMensaje(aviso, 'Cuenta creada. Ya podes confirmar tu pedido.', true);
    await cargarMisPedidos();
  } catch (error) {
    mostrarMensaje(aviso, error.message, false);
  }
});

obtener('formulario-login').addEventListener('submit', async evento => {
  evento.preventDefault();
  const aviso = obtener('resultado-cliente');
  mostrarMensaje(aviso, 'Iniciando sesión...', true);

  try {
    const cliente = await llamarApi('/sesion/login', 'POST', {
      email: obtener('login-email').value.trim(),
      password: obtener('login-password').value
    });

    mostrarEstadoSesion(cliente);
    mostrarMensaje(aviso, 'Sesión iniciada correctamente.', true);
    obtener('formulario-login').reset();
    await cargarMisPedidos();
  } catch (error) {
    mostrarMensaje(aviso, error.message, false);
  }
});

obtener('boton-cerrar-sesion').addEventListener('click', async () => {
  const aviso = obtener('resultado-cliente');
  try {
    await llamarApi('/sesion/cerrar', 'POST');
    mostrarEstadoSesion(null);
    obtener('mis-pedidos').innerHTML =
      '<p class="empty-state">Iniciá sesión para ver tus pedidos.</p>';
    mostrarMensaje(aviso, 'Sesión cerrada.', true);
  } catch (error) {
    mostrarMensaje(aviso, error.message, false);
  }
});

obtener('boton-confirmar').addEventListener('click', async () => {
  const aviso = obtener('resultado-pedido');
  mostrarMensaje(aviso, 'Enviando pedido a la cocina...', true);

  try {
    const pedido = await llamarApi('/pedidos', 'POST', {
      items: leerCarrito()
    });

    mostrarMensaje(
      aviso,
      `Pedido #${pedido.id} recibido. Estado: ${nombreDelEstado(pedido.estado)}.`,
      true);
    guardarCarrito([]);
    actualizarContadorNav();
    mostrarCarrito();

    obtener('numero-pedido').value = pedido.id;
    mostrarSeguimiento(pedido);
    iniciarSeguimiento(pedido.id);
    await cargarMisPedidos();
    obtener('seguimiento').scrollIntoView({ behavior: 'smooth', block: 'start' });
  } catch (error) {
    mostrarMensaje(aviso, error.message, false);
  }
});

function nombreDelEstado(numero) {
  const nombres = ['Espera de confirmacion', 'En preparacion', 'En viaje', 'Entregado'];
  return nombres[numero] || 'Estado desconocido';
}

function nombreDelEstadoPedido(pedido) {
  if (pedido.conError) {
    return 'Con error';
  }
  if (pedido.estado === 0) {
    return pedido.confirmadoPorAdmin
      ? 'Confirmado; esperando Cocina'
      : 'Pendiente de confirmacion del administrador';
  }
  return nombreDelEstado(pedido.estado);
}

function mostrarSeguimiento(pedido) {
  const caja = obtener('resultado-seguimiento');
  const estado = nombreDelEstadoPedido(pedido);
  const detalle = pedido.conError
    ? 'Problema: ' + pedido.ultimoError
    : 'Pedido #' + pedido.id + ' · ' + formatearPrecio(pedido.total);
  caja.innerHTML = `<span class="tracking-icon">${pedido.conError ? '!' : '✓'}</span><span><strong>${escaparHtml(estado)}</strong>${escaparHtml(detalle)}</span>`;
  caja.classList.toggle('con-problema', pedido.conError);
}

async function actualizarPedidoEnSeguimiento() {
  if (pedidoEnSeguimiento === null) return;
  try {
    const pedido = await llamarApi('/pedidos/' + pedidoEnSeguimiento);
    mostrarSeguimiento(pedido);
    await cargarMisPedidos();
    if (pedido.estado === 3 || pedido.conError) {
      clearInterval(intervaloSeguimiento);
      intervaloSeguimiento = null;
    }
  } catch (error) {
    console.warn('No se pudo actualizar el seguimiento del pedido:', error.message);
  }
}

function iniciarSeguimiento(pedidoId) {
  pedidoEnSeguimiento = pedidoId;
  clearInterval(intervaloSeguimiento);
  intervaloSeguimiento = setInterval(actualizarPedidoEnSeguimiento, 2000);
}

obtener('formulario-seguimiento').addEventListener('submit', async evento => {
  evento.preventDefault();
  const caja = obtener('resultado-seguimiento');
  caja.classList.remove('con-problema');
  caja.innerHTML = '<span class="tracking-icon">...</span><span>Buscando tu pedido...</span>';

  try {
    const numero = Number(obtener('numero-pedido').value);
    const pedido = await llamarApi('/pedidos/' + numero);
    mostrarSeguimiento(pedido);
    iniciarSeguimiento(pedido.id);
  } catch (error) {
    caja.innerHTML = '<span class="tracking-icon">!</span><span></span>';
    caja.lastElementChild.textContent = error.message;
  }
});

obtener('formulario-buscar-cliente').addEventListener('submit', async evento => {
  evento.preventDefault();
  const aviso = obtener('resultado-buscar-cliente');

  try {
    const numero = Number(obtener('numero-cliente').value);
    const cliente = await llamarApi('/clientes/' + numero);
    mostrarMensaje(aviso, cliente.nombre + ' · ' + cliente.direccion, true);
  } catch (error) {
    mostrarMensaje(aviso, error.message, false);
  }
});

async function cargarMisPedidos() {
  const contenedor = obtener('mis-pedidos');
  if (!clienteActual) {
    contenedor.innerHTML =
      '<p class="empty-state">Iniciá sesión para ver tus pedidos.</p>';
    return;
  }

  try {
    const pedidos = await llamarApi('/pedidos/mios');
    if (!pedidos.length) {
      contenedor.innerHTML =
        '<p class="empty-state">Todavia no tenés pizzas pedidas.</p>';
      return;
    }

    contenedor.innerHTML = pedidos.map(pedido => `
      <article class="order-history-card">
        <h3>Pedido #${pedido.id} · ${escaparHtml(nombreDelEstadoPedido(pedido))}</h3>
        ${pedido.items.map(item => `
          <div class="order-history-item">
            <strong>${escaparHtml(item.nombrePizza)} × ${item.cantidad}</strong>
            <span>Pedido: ${escaparHtml(formatearFecha(item.fechaHoraPedido))}</span>
            <span>Entrega estimada: ${escaparHtml(formatearFecha(item.fechaHoraEntregaEstimada))}</span>
          </div>`).join('')}
        <p>Total: <strong>${formatearPrecio(pedido.total)}</strong></p>
        ${pedido.conError ? `<p class="form-result">${escaparHtml(pedido.ultimoError || 'Hubo un problema con el pedido.')}</p>` : ''}
      </article>`).join('');
  } catch (error) {
    contenedor.innerHTML =
      `<p class="empty-state">${escaparHtml(error.message)}</p>`;
  }
}

function formatearFecha(valor) {
  return new Intl.DateTimeFormat('es-AR', {
    dateStyle: 'short',
    timeStyle: 'short'
  }).format(new Date(valor));
}

function escaparHtml(valor) {
  return String(valor ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#039;');
}

async function iniciar() {
  try {
    menu = await llamarApi('/pizzas');
  } catch (error) {
    obtener('items-carrito').textContent = 'No pudimos cargar el menu: ' + error.message;
    return;
  }

  const carritoValido = leerCarrito().filter(
    item => menu.some(pizza => pizza.id === item.pizzaId));
  guardarCarrito(carritoValido);
  actualizarContadorNav();
  mostrarCarrito();

  try {
    mostrarEstadoSesion(await llamarApi('/sesion/actual'));
    await cargarMisPedidos();
  } catch (error) {
    mostrarEstadoSesion(null);
    if (error.status !== 401) {
      mostrarMensaje(obtener('resultado-cliente'), error.message, false);
    }
  }
}

iniciar();
