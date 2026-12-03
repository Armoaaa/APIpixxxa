-- Migracion no destructiva para bases creadas antes de agregar
-- fechas por pizza y el historial de pedidos.
USE 5to_PizzeriaDigital;

SET @agregar_confirmacion_admin = IF(
    EXISTS(
        SELECT 1
        FROM information_schema.columns
        WHERE table_schema = DATABASE()
          AND table_name = 'Pedido'
          AND column_name = 'ConfirmadoPorAdmin'
    ),
    'SELECT 1',
    -- Legacy orders already entered the previous automatic workflow.
    'ALTER TABLE Pedido ADD COLUMN ConfirmadoPorAdmin BOOLEAN NOT NULL DEFAULT TRUE'
);
PREPARE migracion FROM @agregar_confirmacion_admin;
EXECUTE migracion;
DEALLOCATE PREPARE migracion;

ALTER TABLE Pedido
    MODIFY COLUMN ConError BOOLEAN NOT NULL DEFAULT FALSE,
    MODIFY COLUMN ConfirmadoPorAdmin BOOLEAN NOT NULL DEFAULT FALSE;

SET @agregar_fecha_pedido = IF(
    EXISTS(
        SELECT 1
        FROM information_schema.columns
        WHERE table_schema = DATABASE()
          AND table_name = 'ItemPedido'
          AND column_name = 'FechaHoraPedido'
    ),
    'SELECT 1',
    'ALTER TABLE ItemPedido ADD COLUMN FechaHoraPedido DATETIME NULL'
);
PREPARE migracion FROM @agregar_fecha_pedido;
EXECUTE migracion;
DEALLOCATE PREPARE migracion;

SET @agregar_fecha_entrega = IF(
    EXISTS(
        SELECT 1
        FROM information_schema.columns
        WHERE table_schema = DATABASE()
          AND table_name = 'ItemPedido'
          AND column_name = 'FechaHoraEntregaEstimada'
    ),
    'SELECT 1',
    'ALTER TABLE ItemPedido ADD COLUMN FechaHoraEntregaEstimada DATETIME NULL'
);
PREPARE migracion FROM @agregar_fecha_entrega;
EXECUTE migracion;
DEALLOCATE PREPARE migracion;

UPDATE ItemPedido ip
LEFT JOIN Pedido p ON p.Id = ip.PedidoId
SET
    ip.FechaHoraPedido = COALESCE(
        ip.FechaHoraPedido,
        p.FechaCreacion,
        UTC_TIMESTAMP()
    ),
    ip.FechaHoraEntregaEstimada = COALESCE(
        ip.FechaHoraEntregaEstimada,
        DATE_ADD(
            COALESCE(ip.FechaHoraPedido, p.FechaCreacion, UTC_TIMESTAMP()),
            INTERVAL 2 MINUTE
        )
    );

ALTER TABLE ItemPedido
    MODIFY COLUMN FechaHoraPedido DATETIME NOT NULL,
    MODIFY COLUMN FechaHoraEntregaEstimada DATETIME NOT NULL;

DROP PROCEDURE IF EXISTS CrearPedido;
DROP PROCEDURE IF EXISTS ObtenerPedido;
DROP PROCEDURE IF EXISTS ObtenerPedidosCliente;
DROP PROCEDURE IF EXISTS ObtenerPedidosAdministracion;
DROP PROCEDURE IF EXISTS ConfirmarPedidoAdministrador;
DROP PROCEDURE IF EXISTS ObtenerClientes;
DROP PROCEDURE IF EXISTS ActualizarEstado;

DELIMITER //

CREATE PROCEDURE CrearPedido
(
    IN p_ClienteId INT,
    IN p_Items JSON,
    IN p_EnviadoACocina BOOLEAN
)
BEGIN
    DECLARE v_PedidoId INT;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    START TRANSACTION;

    IF NOT EXISTS (SELECT 1 FROM Cliente WHERE Id = p_ClienteId) THEN
        SIGNAL SQLSTATE '45000'
        SET MESSAGE_TEXT = 'No existe el cliente';
    END IF;

    IF p_Items IS NULL OR JSON_LENGTH(p_Items) = 0 THEN
        SIGNAL SQLSTATE '45000'
        SET MESSAGE_TEXT = 'El pedido debe incluir al menos una pizza';
    END IF;

    IF EXISTS
    (
        SELECT 1
        FROM JSON_TABLE(
            p_Items,
            '$[*]' COLUMNS (
                PizzaId INT PATH '$.PizzaId',
                Cantidad INT PATH '$.Cantidad'
            )
        ) AS jt
        LEFT JOIN Pizza p ON p.Id = jt.PizzaId
        WHERE p.Id IS NULL OR jt.Cantidad < 1 OR jt.Cantidad > 100
    )
    THEN
        SIGNAL SQLSTATE '45000'
        SET MESSAGE_TEXT = 'El pedido contiene una pizza o cantidad invalida';
    END IF;

    IF EXISTS
    (
        SELECT jt.PizzaId
        FROM JSON_TABLE(
            p_Items,
            '$[*]' COLUMNS (PizzaId INT PATH '$.PizzaId')
        ) AS jt
        GROUP BY jt.PizzaId
        HAVING COUNT(*) > 1
    )
    THEN
        SIGNAL SQLSTATE '45000'
        SET MESSAGE_TEXT = 'El pedido tiene pizzas duplicadas';
    END IF;

    INSERT INTO Pedido
        (ClienteId, FechaCreacion, Estado, ConError, ConfirmadoPorAdmin, UltimoError)
    VALUES
        (p_ClienteId, UTC_TIMESTAMP(), 0, FALSE, p_EnviadoACocina, NULL);
    SET v_PedidoId = LAST_INSERT_ID();

    INSERT INTO ItemPedido
    (
        PedidoId,
        PizzaId,
        NombrePizza,
        Cantidad,
        Subtotal,
        FechaHoraPedido,
        FechaHoraEntregaEstimada
    )
    SELECT
        v_PedidoId,
        jt.PizzaId,
        p.Nombre,
        jt.Cantidad,
        p.Precio * jt.Cantidad,
        UTC_TIMESTAMP(),
        DATE_ADD(UTC_TIMESTAMP(), INTERVAL 2 MINUTE)
    FROM JSON_TABLE(
        p_Items,
        '$[*]' COLUMNS (
            PizzaId INT PATH '$.PizzaId',
            Cantidad INT PATH '$.Cantidad'
        )
    ) AS jt
    INNER JOIN Pizza p ON p.Id = jt.PizzaId;

    COMMIT;
    CALL ObtenerPedido(v_PedidoId);
END //

CREATE PROCEDURE ObtenerPedido(IN p_Id INT)
BEGIN
    SELECT
        p.Id,
        p.ClienteId,
        p.FechaCreacion,
        p.Estado,
        p.ConfirmadoPorAdmin AS EnviadoACocina,
        p.ConError,
        p.UltimoError,
        COALESCE(SUM(ip.Subtotal), 0) AS Total
    FROM Pedido p
    LEFT JOIN ItemPedido ip ON ip.PedidoId = p.Id
    WHERE p.Id = p_Id
    GROUP BY
        p.Id,
        p.ClienteId,
        p.FechaCreacion,
        p.Estado,
        p.ConfirmadoPorAdmin,
        p.ConError,
        p.UltimoError;

    SELECT
        PedidoId,
        PizzaId,
        NombrePizza,
        Cantidad,
        Subtotal,
        FechaHoraPedido,
        FechaHoraEntregaEstimada
    FROM ItemPedido
    WHERE PedidoId = p_Id;
END //

CREATE PROCEDURE ObtenerPedidosCliente(IN p_ClienteId INT)
BEGIN
    SELECT
        p.Id,
        p.ClienteId,
        p.FechaCreacion,
        p.Estado,
        p.ConfirmadoPorAdmin AS EnviadoACocina,
        p.ConError,
        p.UltimoError,
        ip.PizzaId,
        ip.NombrePizza,
        ip.Cantidad,
        ip.Subtotal,
        ip.FechaHoraPedido,
        ip.FechaHoraEntregaEstimada
    FROM Pedido p
    INNER JOIN ItemPedido ip ON ip.PedidoId = p.Id
    WHERE p.ClienteId = p_ClienteId
    ORDER BY p.FechaCreacion DESC, p.Id DESC, ip.PizzaId;
END //

CREATE PROCEDURE ObtenerPedidosAdministracion()
BEGIN
    SELECT
        p.Id,
        p.ClienteId,
        c.Nombre AS ClienteNombre,
        c.Email AS ClienteEmail,
        p.FechaCreacion,
        p.Estado,
        p.ConfirmadoPorAdmin AS EnviadoACocina,
        p.ConError,
        p.UltimoError,
        ip.PizzaId,
        ip.NombrePizza,
        ip.Cantidad,
        ip.Subtotal,
        ip.FechaHoraPedido,
        ip.FechaHoraEntregaEstimada
    FROM Pedido p
    INNER JOIN Cliente c ON c.Id = p.ClienteId
    INNER JOIN ItemPedido ip ON ip.PedidoId = p.Id
    ORDER BY p.FechaCreacion DESC, p.Id DESC, ip.PizzaId;
END //

CREATE PROCEDURE ConfirmarPedidoAdministrador(IN p_Id INT)
BEGIN
    UPDATE Pedido
    SET ConfirmadoPorAdmin = TRUE
    WHERE Id = p_Id
      AND Estado = 0
      AND ConError = FALSE
      AND ConfirmadoPorAdmin = FALSE;

    SELECT ROW_COUNT() AS FilasAfectadas;
END //

CREATE PROCEDURE ObtenerClientes()
BEGIN
    SELECT Id, Nombre, Telefono, Direccion, Email, Rol
    FROM Cliente
    ORDER BY Nombre, Id;
END //

CREATE PROCEDURE ActualizarEstado
(
    IN p_Id INT,
    IN p_NuevoEstado INT
)
BEGIN
    DECLARE v_EstadoActual INT DEFAULT NULL;

    IF p_NuevoEstado NOT BETWEEN 0 AND 3 THEN
        SIGNAL SQLSTATE '45000'
        SET MESSAGE_TEXT = 'EstadoPedido invalido';
    END IF;

    SELECT Estado
    INTO v_EstadoActual
    FROM Pedido
    WHERE Id = p_Id;

    IF v_EstadoActual IS NULL THEN
        SIGNAL SQLSTATE '45000'
        SET MESSAGE_TEXT = 'Pedido inexistente';
    END IF;

    IF p_NuevoEstado NOT IN (v_EstadoActual, v_EstadoActual + 1) THEN
        SIGNAL SQLSTATE '45000'
        SET MESSAGE_TEXT = 'Transicion de estado invalida';
    END IF;

    UPDATE Pedido
    SET Estado = p_NuevoEstado,
        ConError = FALSE,
        UltimoError = NULL
    WHERE Id = p_Id;
END //

DELIMITER ;
