// =====================================================
//  pedido.js  ->  página pedido.html
//  Datos del cliente, carrito, confirmar el pedido y seguimiento.
//  Las pizzas se eligen en el catálogo (index.html).
// =====================================================

let menu = [];            // las pizzas disponibles (para mostrar nombre y precio)
let clienteId = null;
let modoRegistro = false;

// ---------- Carrito ----------

function mostrarCarrito() {
  const carrito = leerCarrito();
  let filas = '';
  let total = 0;

  for (const item of carrito) {
    const pizza = menu.find(p => p.id === item.pizzaId);
    if (!pizza) continue;   // si la pizza ya no existe en el menú, la salteamos

    total += pizza.precio * item.cantidad;

    filas += `
      <div class="cart-row">
        <strong>${pizza.nombre}</strong>
        <small>${item.cantidad} x ${formatearPrecio(pizza.precio)}</small>
        <div class="cart-actions">
          <button type="button" aria-label="Quitar una unidad" data-quitar="${pizza.id}">−</button>
          <span>${item.cantidad}</span>
          <button type="button" aria-label="Agregar una unidad" data-sumar="${pizza.id}">+</button>
        </div>
      </div>`;
  }

  if (filas === '') {
    filas = '<p class="empty-state">Todavia no elegiste pizzas.<br><a href="index.html#menu">Ir al catalogo →</a></p>';
  }

  const cantidad = contarPizzas(carrito);
  obtener('items-carrito').innerHTML = filas;
  obtener('contador-carrito').textContent = cantidad;
  obtener('total-carrito').textContent = formatearPrecio(total);

  obtener('boton-confirmar').disabled = cantidad === 0;

  // Botones − y + de cada fila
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

// ---------- Cuenta ----------

obtener('alternar-acceso').addEventListener('click', () => {
  modoRegistro = !modoRegistro;
  obtener('campos-registro').hidden = !modoRegistro;
  obtener('cliente-nombre').required = modoRegistro;
  obtener('cliente-direccion').required = modoRegistro;
  obtener('titulo-acceso').textContent = modoRegistro ? 'Crear tu cuenta' : 'Ingresá a tu cuenta';
  obtener('boton-acceso').innerHTML = modoRegistro ? 'Crear cuenta <span>→</span>' : 'Iniciar sesión <span>→</span>';
  obtener('alternar-acceso').textContent = modoRegistro ? 'Ya tengo una cuenta' : 'Crear una cuenta';
  obtener('cliente-password').autocomplete = modoRegistro ? 'new-password' : 'current-password';
});

obtener('formulario-acceso').addEventListener('submit', async evento => {
  evento.preventDefault();   // evita que la página se recargue
  const aviso = obtener('resultado-cliente');
  mostrarMensaje(aviso, modoRegistro ? 'Creando tu cuenta...' : 'Iniciando sesión...', true);

  try {
    const sesion = await llamarApi('/acceso/' + (modoRegistro ? 'registro' : 'login'), 'POST', {
      email: obtener('cliente-email').value.trim(), password: obtener('cliente-password').value,
      ...(modoRegistro ? { nombre: obtener('cliente-nombre').value.trim(), telefono: obtener('cliente-telefono').value.trim(), direccion: obtener('cliente-direccion').value.trim() } : {})
    });
    sessionStorage.setItem('pizzeria-token', sesion.token);
    clienteId = sesion.cliente?.id || sesion.clienteId;
    mostrarMensaje(aviso, 'Sesión iniciada. Ya podés confirmar pedidos.', true);
    obtener('cerrar-sesion').hidden = false;
    obtener('alternar-acceso').hidden = true;
    obtener('formulario-acceso').querySelectorAll('input, #boton-acceso').forEach(control => control.disabled = true);
    cargarMisPedidos();
    mostrarCarrito();
  } catch (error) {
    mostrarMensaje(aviso, error.message, false);
  }
});

obtener('cerrar-sesion').addEventListener('click', () => { sessionStorage.removeItem('pizzeria-token'); location.reload(); });

async function cargarMisPedidos() {
  if (!sessionStorage.getItem('pizzeria-token')) return;
  try {
    const pedidos = await llamarApi('/acceso/pedidos');
    obtener('lista-pedidos').innerHTML = pedidos.length ? pedidos.map(p => `<div class="cart-row"><strong>Pedido #${p.id}</strong><small>${nombreDelEstado(p.estado)} · ${formatearPrecio(p.total)}</small><button class="text-link" type="button" data-ver-pedido="${p.id}">Ver estado</button></div>`).join('') : 'Todavía no tenés pedidos.';
    document.querySelectorAll('[data-ver-pedido]').forEach(b => b.addEventListener('click', () => consultarPedido(Number(b.dataset.verPedido))));
  } catch { sessionStorage.removeItem('pizzeria-token'); }
}

// ---------- Paso 2: confirmar el pedido ----------

obtener('boton-confirmar').addEventListener('click', async () => {
  const aviso = obtener('resultado-pedido');
  if (!sessionStorage.getItem('pizzeria-token')) {
    mostrarMensaje(aviso, 'Iniciá sesión o creá una cuenta para confirmar y ver tus pedidos.', false);
    obtener('formulario-acceso').scrollIntoView({ behavior: 'smooth', block: 'center' });
    obtener('cliente-email').focus();
    return;
  }
  mostrarMensaje(aviso, 'Enviando pedido a la cocina...', true);

  try {
    const pedido = await llamarApi('/pedidos', 'POST', {
      clienteId: clienteId,
      items: leerCarrito()
    });

    mostrarMensaje(aviso, 'Pedido #' + pedido.id + ' recibido. Estado: ' + nombreDelEstado(pedido.estado) + '.', true);

    // El pedido ya se envió: vaciamos el carrito y mostramos el seguimiento.
    guardarCarrito([]);
    actualizarContadorNav();
    mostrarCarrito();

    obtener('numero-pedido').value = pedido.id;
    mostrarSeguimiento(pedido);
    obtener('seguimiento').scrollIntoView({ behavior: 'smooth', block: 'start' });
    cargarMisPedidos();
  } catch (error) {
    mostrarMensaje(aviso, error.message, false);
  }
});

async function consultarPedido(numero) {
  try { const pedido = await llamarApi('/pedidos/' + numero); obtener('numero-pedido').value = numero; mostrarSeguimiento(pedido); obtener('seguimiento').scrollIntoView({ behavior: 'smooth' }); }
  catch (error) { mostrarMensaje(obtener('resultado-pedido'), error.message, false); }
}

// ---------- Seguimiento de un pedido ----------

function nombreDelEstado(numero) {
  const nombres = ['Espera de confirmacion', 'En preparacion', 'En viaje', 'Entregado'];
  return nombres[numero] || 'Estado desconocido';
}

function mostrarSeguimiento(pedido) {
  const caja = obtener('resultado-seguimiento');
  const estado = nombreDelEstado(pedido.estado);

  let detalle = 'Pedido #' + pedido.id + ' · ' + formatearPrecio(pedido.total);
  if (pedido.conError) {
    detalle = 'Problema: ' + pedido.ultimoError;
  }

  const icono = pedido.conError ? '!' : '✓';
  caja.innerHTML = `<span class="tracking-icon">${icono}</span><span><strong>${estado}</strong>${detalle}</span>`;
  caja.classList.toggle('con-problema', pedido.conError);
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
  } catch (error) {
    caja.innerHTML = '<span class="tracking-icon">!</span><span></span>';
    caja.lastElementChild.textContent = error.message;
  }
});

// ---------- Inicio ----------

async function iniciar() {
  try {
    menu = await llamarApi('/pizzas');
  } catch (error) {
    obtener('items-carrito').innerHTML =
      '<p class="empty-state">No pudimos cargar el menu: ' + error.message + '</p>';
    return;
  }

  // Sacamos del carrito las pizzas que ya no existan en el menú.
  const carritoValido = leerCarrito().filter(item => menu.some(p => p.id === item.pizzaId));
  guardarCarrito(carritoValido);

  actualizarContadorNav();
  mostrarCarrito();
  if (sessionStorage.getItem('pizzeria-token')) {
    obtener('cerrar-sesion').hidden = false; obtener('alternar-acceso').hidden = true;
    obtener('formulario-acceso').querySelectorAll('input, #boton-acceso').forEach(control => control.disabled = true);
    obtener('resultado-cliente').textContent = 'Ya iniciaste sesión.'; cargarMisPedidos();
  }
}

iniciar();
