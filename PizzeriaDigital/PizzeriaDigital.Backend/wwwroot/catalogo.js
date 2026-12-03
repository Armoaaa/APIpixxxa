// =====================================================
// catalogo.js
//
// Página index.html
//
// Las pizzas NO están escritas manualmente acá.
//
// El menú se obtiene desde:
//
// MySQL
//   ↓
// PizzaRepository
//   ↓
// PizzaController
//   ↓
// GET /api/pizzas
//   ↓
// Este archivo
//
// Por lo tanto, cualquier pizza nueva agregada
// a la base de datos aparecerá automáticamente.
// =====================================================


// =====================================================
// MENÚ
// =====================================================

let menu = [];


// =====================================================
// CARGAR MENÚ DESDE LA API
// =====================================================

async function cargarMenu() {

  const grilla = obtener('grilla-menu');


  try {

    // ================================================
    // Pedimos las pizzas directamente al Backend.
    //
    // GET /api/pizzas
    // ================================================

    menu = await llamarApi('/pizzas');


    // Nos aseguramos de que realmente recibimos
    // una lista.

    if (!Array.isArray(menu)) {

      throw new Error(
        'La API no devolvio una lista de pizzas.'
      );

    }

    // ================================================
    // Actualizar cantidad de pizzas
    // ================================================

    actualizarCantidadPizzas();


    // ================================================
    // Mostrar pizzas
    // ================================================

    mostrarMenu();

    if (!obtener('panel-administrador').hidden) {
      mostrarOpcionesPizzasAdministrador();
    }

  } catch (error) {

    console.error(
      'Error cargando el menu:',
      error
    );


    grilla.innerHTML = `

      <p class="loading">

        No pudimos cargar el menu:

        ${escapeHtml(error.message)}

      </p>

    `;


    // Si no se pudo cargar, mostramos 0.

    actualizarCantidadPizzas();

  }

}

async function mostrarPanelAdministrador() {
  try {
    const sesion = await llamarApi('/sesion/actual');
    if (sesion.rol !== 'Administrador') {
      return;
    }

    obtener('panel-administrador').hidden = false;
    mostrarOpcionesPizzasAdministrador();
    configurarAccionesAdministrador();
    await Promise.all([
      cargarClientesAdministrador(sesion.id),
      cargarPedidosAdministrador()
    ]);
  } catch (error) {
    if (error.status !== 401) {
      console.error('No se pudo cargar el panel de administración:', error);
    }
  }
}

function configurarAccionesAdministrador() {
  const formularioPizza = obtener('formulario-nueva-pizza');
  if (!formularioPizza.dataset.configurado) {
    formularioPizza.dataset.configurado = 'true';
    formularioPizza.addEventListener('submit', async evento => {
      evento.preventDefault();
      const aviso = obtener('resultado-nueva-pizza');
      mostrarMensaje(aviso, 'Guardando pizza en la base de datos...', true);

      try {
        const pizza = await llamarApi('/pizzas', 'POST', {
          nombre: obtener('pizza-nombre').value.trim(),
          tamano: obtener('pizza-tamano').value.trim(),
          precio: Number(obtener('pizza-precio').value),
          ingredientes: obtener('pizza-ingredientes').value
            .split(',')
            .map(ingrediente => ingrediente.trim())
            .filter(ingrediente => ingrediente.length > 0)
        });

        formularioPizza.reset();
        mostrarMensaje(aviso, `${pizza.nombre} se agregó al menú.`, true);
        await cargarMenu();
      } catch (error) {
        mostrarMensaje(aviso, error.message, false);
      }
    });
  }

  const botonActualizar = obtener('actualizar-pedidos-admin');
  if (!botonActualizar.dataset.configurado) {
    botonActualizar.dataset.configurado = 'true';
    botonActualizar.addEventListener('click', cargarPedidosAdministrador);
  }

  const formularioPedido = obtener('formulario-pedido-admin');
  if (!formularioPedido.dataset.configurado) {
    formularioPedido.dataset.configurado = 'true';
    formularioPedido.addEventListener('submit', crearPedidoAdministrador);
  }

}

async function cargarClientesAdministrador(clienteActualId) {
  const selector = obtener('admin-cliente');
  selector.innerHTML = '<option value="">Cargando clientes...</option>';

  try {
    const clientes = await llamarApi('/clientes/administracion');
    selector.innerHTML = '<option value="">Elegí un cliente</option>' +
      clientes.map(cliente =>
        `<option value="${cliente.id}">${escapeHtml(cliente.nombre)} · ${escapeHtml(cliente.email)}</option>`
      ).join('');

    if (clientes.some(cliente => Number(cliente.id) === Number(clienteActualId))) {
      selector.value = String(clienteActualId);
    }
  } catch (error) {
    selector.innerHTML = '<option value="">No se pudieron cargar los clientes</option>';
    mostrarMensaje(obtener('resultado-pedido-admin'), error.message, false);
  }
}

function mostrarOpcionesPizzasAdministrador() {
  const selector = obtener('admin-pizzas');
  if (!selector) {
    return;
  }

  if (menu.length === 0) {
    selector.innerHTML = '<p class="empty-state">No hay pizzas para agregar al pedido.</p>';
    return;
  }

  selector.innerHTML = menu.map(pizza => `
    <label>
      <span>${escapeHtml(pizza.nombre)} · ${formatearPrecio(pizza.precio)}</span>
      <input type="number" min="0" max="100" value="0" data-admin-pizza="${pizza.id}"
        aria-label="Cantidad de ${escapeHtml(pizza.nombre)}">
    </label>
  `).join('');
}

async function cargarPedidosAdministrador() {
  const lista = obtener('lista-pedidos-admin');
  lista.innerHTML = '<p class="loading">Cargando pedidos...</p>';

  try {
    const pedidos = await llamarApi('/pedidos/administracion');
    if (pedidos.length === 0) {
      lista.innerHTML = '<p class="empty-state">Todavía no hay pedidos de clientes.</p>';
      return;
    }

    lista.innerHTML = pedidos.map(pedido => {
      const estado = pedido.conError
        ? 'Con error'
        : (pedido.estado === 0 && pedido.confirmadoPorAdmin
          ? 'Confirmado; esperando Cocina'
          : (['Pendiente de confirmación', 'En preparación', 'En viaje', 'Entregado'][pedido.estado]
            || 'Estado desconocido'));
      const productos = pedido.items.map(item =>
        `<li>${escapeHtml(item.nombrePizza)} × ${item.cantidad}</li>`
      ).join('');
      const detalleError = pedido.conError
        ? `<p class="form-result">Error: ${escapeHtml(pedido.ultimoError)}</p>`
        : '';
      const botonConfirmar = pedido.estado === 0 &&
          !pedido.conError &&
          !pedido.confirmadoPorAdmin
        ? `<button class="button button-dark" type="button" data-confirmar-pedido="${pedido.id}">Confirmar pedido</button>`
        : '';

      return `
        <article class="admin-order-card">
          <h3>Pedido #${pedido.id} · ${escapeHtml(pedido.clienteNombre || 'Cliente')}</h3>
          <p>${escapeHtml(pedido.clienteEmail || '')} · ${new Date(pedido.fechaCreacion).toLocaleString('es-AR')}</p>
          <p>Estado: ${escapeHtml(estado)}${pedido.confirmadoPorAdmin && !pedido.conError ? ' · Confirmado' : ''}</p>
          <ul>${productos}</ul>
          <p>Total: ${formatearPrecio(pedido.total)}</p>
          ${detalleError}
          ${botonConfirmar}
        </article>`;
    }).join('');

    lista.querySelectorAll('[data-confirmar-pedido]').forEach(boton => {
      boton.addEventListener('click', async () => {
        const pedidoId = Number(boton.dataset.confirmarPedido);
        boton.disabled = true;
        try {
          await llamarApi(`/pedidos/${pedidoId}/confirmar`, 'POST');
          mostrarMensaje(
            obtener('resultado-confirmacion-admin'),
            `Pedido #${pedidoId} confirmado y enviado a Cocina.`,
            true);
          await cargarPedidosAdministrador();
        } catch (error) {
          mostrarMensaje(
            obtener('resultado-confirmacion-admin'),
            error.message,
            false);
          boton.disabled = false;
        }
      });
    });
  } catch (error) {
    lista.innerHTML = `<p class="form-result">${escapeHtml(error.message)}</p>`;
  }
}

async function crearPedidoAdministrador(evento) {
  evento.preventDefault();
  const aviso = obtener('resultado-pedido-admin');
  const clienteId = Number(obtener('admin-cliente').value);
  const items = Array.from(
    obtener('admin-pizzas').querySelectorAll('[data-admin-pizza]'))
    .map(input => ({
      pizzaId: Number(input.dataset.adminPizza),
      cantidad: Number(input.value)
    }))
    .filter(item => item.cantidad > 0);

  if (!clienteId) {
    mostrarMensaje(aviso, 'Elegí un cliente para el pedido.', false);
    return;
  }
  if (items.length === 0) {
    mostrarMensaje(aviso, 'Agregá al menos una pizza al pedido.', false);
    return;
  }

  mostrarMensaje(aviso, 'Creando y confirmando el pedido...', true);
  try {
    const pedido = await llamarApi('/pedidos/administracion', 'POST', {
      clienteId,
      items
    });
    obtener('admin-pizzas').querySelectorAll('[data-admin-pizza]')
      .forEach(input => { input.value = '0'; });
    mostrarMensaje(
      aviso,
      `Pedido #${pedido.id} creado y enviado a Cocina.`,
      true);
    await cargarPedidosAdministrador();
  } catch (error) {
    mostrarMensaje(aviso, error.message, false);
  }
}



// =====================================================
// ACTUALIZAR CANTIDAD DE PIZZAS
// =====================================================
//
// Esto modifica:
//
// <strong id="cantidad-pizzas">
//
// de index.html.
//
// Antes estaba escrito manualmente como:
//
// 5
//
// Ahora viene directamente de la BD.
// =====================================================

function actualizarCantidadPizzas() {

  const elemento =
    obtener('cantidad-pizzas');


  if (!elemento) {
    return;
  }


  elemento.textContent =
    menu.length;

}



// =====================================================
// MOSTRAR MENÚ
// =====================================================

function mostrarMenu() {

  const grilla =
    obtener('grilla-menu');


  // ================================================
  // Si la base de datos no tiene pizzas
  // ================================================

  if (menu.length === 0) {

    grilla.innerHTML = `

      <p class="loading">

        No hay pizzas disponibles
        en este momento.

      </p>

    `;

    return;

  }


  let tarjetas = '';



  // =================================================
  // Crear una tarjeta por cada pizza
  // =================================================

  menu.forEach((pizza, posicion) => {


    // ================================================
    // Imagen
    // ================================================
    //
    // Si en BD tenemos:
    //
    // Nombre = "Napolitana"
    //
    // busca:
    //
    // /imagenes/Napolitana.png
    //
    // Si no existe, usa Pizza.png.
    // ================================================

    const rutaImagen =
      '/imagenes/' +
      encodeURIComponent(pizza.nombre) +
      '.png';



    // ================================================
    // Ingredientes
    // ================================================

    let ingredientes = '';


    if (
      Array.isArray(pizza.ingredientes) &&
      pizza.ingredientes.length > 0
    ) {

      ingredientes =
        pizza.ingredientes
          .map(ingrediente =>
            escapeHtml(ingrediente)
          )
          .join(' · ');

    } else {

      ingredientes =
        'Sin ingredientes especificados';

    }



    // ================================================
    // Numero visual de la tarjeta
    // ================================================

    const numero =
      String(posicion + 1).padStart(2, '0');



    // ================================================
    // Crear tarjeta
    // ================================================

    tarjetas += `

      <article class="pizza-card">


        <span class="pizza-number">

          ${numero} / ${escapeHtml(pizza.tamano)}

        </span>



        <!-- ==========================================
             IMAGEN
             ========================================== -->

        <div class="pizza-image">

          <img
            src="${rutaImagen}"
            alt="Pizza ${escapeHtml(pizza.nombre)}"
            onerror="this.onerror=null; this.src='/imagenes/Pizza.png';"
          >

        </div>



        <!-- ==========================================
             NOMBRE
             ========================================== -->

        <h3>

          ${escapeHtml(pizza.nombre)}

        </h3>



        <!-- ==========================================
             INGREDIENTES
             ========================================== -->

        <p>

          ${ingredientes}

        </p>



        <!-- ==========================================
             PRECIO Y BOTON
             ========================================== -->

        <div class="pizza-bottom">


          <span class="price">

            ${formatearPrecio(pizza.precio)}

          </span>



          <button
            class="add-button"
            type="button"
            aria-label="Agregar ${escapeHtml(pizza.nombre)}"
            data-agregar="${pizza.id}"
          >

            +

          </button>


        </div>

      </article>

    `;

  });



  // =================================================
  // Insertar tarjetas en la página
  // =================================================

  grilla.innerHTML =
    tarjetas;



  // =================================================
  // Eventos de los botones "+"
  // =================================================

  const botones =
    document.querySelectorAll(
      '[data-agregar]'
    );


  botones.forEach(boton => {

    boton.addEventListener(
      'click',
      () => alTocarAgregar(boton)
    );

  });

}



// =====================================================
// ESCAPAR TEXTO HTML
// =====================================================
//
// Esto evita que un nombre o ingrediente guardado
// en la BD pueda romper el HTML.
// =====================================================

function escapeHtml(valor) {

  const texto =
    String(valor ?? '');


  return texto
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#039;');

}



// =====================================================
// AGREGAR PIZZA AL CARRITO
// =====================================================

function alTocarAgregar(boton) {


  const pizzaId =
    Number(
      boton.dataset.agregar
    );


  // ================================================
  // El ID utilizado es el ID de la BD.
  // ================================================

  cambiarCantidad(
    pizzaId,
    1
  );


  actualizarContadorNav();


  actualizarBarraInferior();


  avisarQueSeAgrego(
    boton
  );

}



// =====================================================
// ANIMACIÓN DEL BOTÓN
// =====================================================

function avisarQueSeAgrego(boton) {


  boton.textContent =
    '✓';


  boton.classList.add(
    'agregado'
  );


  setTimeout(() => {

    boton.textContent =
      '+';


    boton.classList.remove(
      'agregado'
    );

  }, 700);

}



// =====================================================
// BARRA INFERIOR DEL CARRITO
// =====================================================

function actualizarBarraInferior() {


  const cantidad =
    contarPizzas(
      leerCarrito()
    );


  const barra =
    obtener('barra-carrito');


  const texto =
    obtener('barra-texto');


  if (!barra || !texto) {
    return;
  }


  // Mostrar u ocultar barra.

  barra.hidden =
    cantidad === 0;


  // Texto.

  texto.textContent =
    cantidad === 1
      ? '1 pizza en tu pedido'
      : cantidad + ' pizzas en tu pedido';

}



// =====================================================
// INICIO
// =====================================================

async function iniciarCatalogo() {


  actualizarBarraInferior();


  await cargarMenu();
  await mostrarPanelAdministrador();

}



// =====================================================
// EJECUTAR
// =====================================================

iniciarCatalogo();