-- РемБюро · MySQL Community Server 8.0.21+ / InnoDB.
-- Для уже созданной, пустой базы хостинга. DDL фиксируется пооперационно; остановка при первой ошибке.
USE `dhotcenkov_prakt`;
-- Нельзя накладывать эту структуру на рабочую/старую схему.
CREATE TEMPORARY TABLE rb_empty_schema_guard (is_empty INT NOT NULL CHECK (is_empty=1));
INSERT INTO rb_empty_schema_guard SELECT NOT EXISTS(SELECT 1 FROM information_schema.tables WHERE table_schema=DATABASE())
    AND NOT EXISTS(SELECT 1 FROM information_schema.routines WHERE routine_schema=DATABASE());
DROP TEMPORARY TABLE rb_empty_schema_guard;
-- Параметры процедур наследуют кодировку базы, а не отдельных таблиц.
ALTER DATABASE CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_as_cs;
SET NAMES utf8mb4 COLLATE utf8mb4_0900_as_cs;

CREATE TABLE roles (
    id INT AUTO_INCREMENT PRIMARY KEY,
    code VARCHAR(32) NOT NULL UNIQUE CHECK (code IN ('manager','duty')),
    name VARCHAR(100) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
CREATE TABLE users (
    id INT AUTO_INCREMENT PRIMARY KEY,
    role_id INT NOT NULL,
    full_name VARCHAR(160) NOT NULL,
    email VARCHAR(254) NOT NULL UNIQUE,
    password_hash VARCHAR(60) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    enabled BOOLEAN NOT NULL DEFAULT TRUE,
    login_window DATETIME, login_attempts SMALLINT UNSIGNED NOT NULL DEFAULT 0,
    CHECK (email = LOWER(TRIM(email)) AND LOCATE('@',email) > 1),
    CHECK (CHAR_LENGTH(password_hash) = 60 AND REGEXP_LIKE(password_hash,
        '^[$]2[aby][$](0[4-9]|[12][0-9]|3[01])[$][./A-Za-z0-9]{53}$', 'c')),
    FOREIGN KEY (role_id) REFERENCES roles(id) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
-- Только системные роли. Ни одного пользователя, мастера, прибора или заказа при установке.
INSERT INTO roles(code,name) VALUES ('manager','Менеджер'),('duty','Дежурный');
CREATE TABLE app_sessions (
    token_digest BINARY(32) PRIMARY KEY,
    user_id INT NOT NULL,
    expires_at DATETIME NOT NULL,
    KEY (expires_at), FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
CREATE TABLE technicians (
    id INT AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(160) NOT NULL UNIQUE CHECK (TRIM(name) <> ''),
    daily_limit SMALLINT NOT NULL CHECK (daily_limit BETWEEN 1 AND 24)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
CREATE TABLE workshops (
    id INT AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(100) NOT NULL UNIQUE,
    address VARCHAR(255)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
CREATE TABLE appliance_models (
    id INT AUTO_INCREMENT PRIMARY KEY,
    category VARCHAR(80) NOT NULL,
    brand VARCHAR(80) NOT NULL,
    model VARCHAR(100) NOT NULL,
    UNIQUE (category, brand, model)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
CREATE TABLE clients (
    id INT AUTO_INCREMENT PRIMARY KEY,
    alias VARCHAR(160) NOT NULL UNIQUE,
    phone VARCHAR(32) UNIQUE,
    email VARCHAR(254) UNIQUE CHECK (email = LOWER(TRIM(email)) AND LOCATE('@',email) > 1)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
CREATE TABLE appliances (
    id INT AUTO_INCREMENT PRIMARY KEY,
    model_id INT NOT NULL,
    workshop_id INT NOT NULL,
    owner_id INT NOT NULL,
    serial VARCHAR(80) NOT NULL UNIQUE CHECK (serial <> '' AND serial = UPPER(TRIM(serial))),
    warranty_until DATE,
    FOREIGN KEY (model_id) REFERENCES appliance_models(id) ON DELETE RESTRICT,
    FOREIGN KEY (workshop_id) REFERENCES workshops(id) ON DELETE RESTRICT,
    FOREIGN KEY (owner_id) REFERENCES clients(id) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
CREATE TABLE repair_intakes (
    id INT AUTO_INCREMENT PRIMARY KEY,
    appliance_id INT NOT NULL,
    client_id INT NOT NULL,
    received_at DATETIME NOT NULL DEFAULT (UTC_TIMESTAMP()),
    fault TEXT NOT NULL CHECK (TRIM(fault) <> ''),
    UNIQUE (id, appliance_id),
    FOREIGN KEY (appliance_id) REFERENCES appliances(id) ON DELETE RESTRICT,
    FOREIGN KEY (client_id) REFERENCES clients(id) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
CREATE TABLE work_orders (
    id INT AUTO_INCREMENT PRIMARY KEY,
    intake_id INT NOT NULL UNIQUE,
    appliance_id INT NOT NULL,
    number VARCHAR(32) NOT NULL UNIQUE,
    status ENUM('Принята','Диагностика','В ремонте','Готова','Выдана','Отменена') NOT NULL DEFAULT 'Принята',
    priority ENUM('Обычный','Срочный') NOT NULL DEFAULT 'Обычный',
    due_on DATE NOT NULL,
    issued_at DATETIME,
    cancel_reason VARCHAR(500),
    -- В UNIQUE допустимо несколько NULL (закрытые заказы), но только один открытый на прибор.
    open_appliance_id INT GENERATED ALWAYS AS
        (CASE WHEN status NOT IN ('Выдана','Отменена') THEN appliance_id END) STORED,
    UNIQUE KEY one_open_order (open_appliance_id),
    KEY orders_by_appliance (appliance_id,id), KEY orders_due (due_on), KEY orders_issued (issued_at),
    FOREIGN KEY (intake_id, appliance_id) REFERENCES repair_intakes(id, appliance_id) ON DELETE RESTRICT,
    CHECK ((status = 'Выдана') = (issued_at IS NOT NULL)),
    CHECK ((status = 'Отменена' AND NULLIF(TRIM(cancel_reason), '') IS NOT NULL) OR
           (status <> 'Отменена' AND cancel_reason IS NULL))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
CREATE TABLE work_slots (
    id INT AUTO_INCREMENT PRIMARY KEY,
    order_id INT NOT NULL UNIQUE,
    technician_id INT NOT NULL,
    planned_on DATE NOT NULL,
    slot_no SMALLINT NOT NULL CHECK (slot_no > 0),
    UNIQUE (technician_id, planned_on, slot_no),
    FOREIGN KEY (order_id) REFERENCES work_orders(id) ON DELETE CASCADE,
    FOREIGN KEY (technician_id) REFERENCES technicians(id) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
CREATE TABLE warranty_cases (
    id INT AUTO_INCREMENT PRIMARY KEY,
    order_id INT NOT NULL UNIQUE,
    basis VARCHAR(255) NOT NULL CHECK (TRIM(basis) <> ''),
    accepted_on DATE NOT NULL DEFAULT (UTC_DATE()),
    FOREIGN KEY (order_id) REFERENCES work_orders(id) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
CREATE TABLE service_rates (
    id INT AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(120) NOT NULL UNIQUE,
    base_price DECIMAL(12,2) NOT NULL CHECK (base_price >= 0)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
CREATE TABLE protocols (
    id INT AUTO_INCREMENT PRIMARY KEY,
    order_id INT NOT NULL UNIQUE,
    rate_id INT,
    diagnosis TEXT NOT NULL DEFAULT (''),
    works TEXT NOT NULL DEFAULT (''),
    labor_amount DECIMAL(12,2) NOT NULL DEFAULT 0 CHECK (labor_amount >= 0),
    closed_at DATETIME,
    FOREIGN KEY (order_id) REFERENCES work_orders(id) ON DELETE RESTRICT,
    FOREIGN KEY (rate_id) REFERENCES service_rates(id) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
CREATE TABLE checklist_items (
    id INT AUTO_INCREMENT PRIMARY KEY,
    protocol_id INT NOT NULL,
    sort_no SMALLINT NOT NULL CHECK (sort_no > 0),
    label VARCHAR(255) NOT NULL,
    checked BOOLEAN NOT NULL DEFAULT FALSE CHECK (checked IN (0,1)),
    UNIQUE (protocol_id, sort_no),
    FOREIGN KEY (protocol_id) REFERENCES protocols(id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
CREATE TABLE spare_parts (
    id INT AUTO_INCREMENT PRIMARY KEY,
    article VARCHAR(32) NOT NULL UNIQUE,
    name VARCHAR(160) NOT NULL,
    price DECIMAL(12,2) NOT NULL CHECK (price >= 0),
    stock INT NOT NULL CHECK (stock >= 0),
    minimum INT NOT NULL DEFAULT 0 CHECK (minimum >= 0)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
CREATE TABLE parts_usage (
    id INT AUTO_INCREMENT PRIMARY KEY,
    protocol_id INT NOT NULL,
    part_id INT NOT NULL,
    quantity INT NOT NULL CHECK (quantity > 0),
    unit_price DECIMAL(12,2) NOT NULL DEFAULT 0 CHECK (unit_price >= 0),
    FOREIGN KEY (protocol_id) REFERENCES protocols(id) ON DELETE RESTRICT,
    FOREIGN KEY (part_id) REFERENCES spare_parts(id) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
CREATE TABLE status_history (
    id INT AUTO_INCREMENT PRIMARY KEY,
    order_id INT NOT NULL,
    author_id INT NOT NULL,
    old_status ENUM('Принята','Диагностика','В ремонте','Готова','Выдана','Отменена'),
    new_status ENUM('Принята','Диагностика','В ремонте','Готова','Выдана','Отменена') NOT NULL,
    reason VARCHAR(500) NOT NULL CHECK (TRIM(reason) <> ''),
    changed_at DATETIME NOT NULL DEFAULT (UTC_TIMESTAMP()),
    UNIQUE KEY once_per_stage (order_id, new_status),
    KEY history_by_order (order_id, changed_at),
    FOREIGN KEY (order_id) REFERENCES work_orders(id) ON DELETE RESTRICT,
    FOREIGN KEY (author_id) REFERENCES users(id) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
CREATE TABLE notes (
    id INT AUTO_INCREMENT PRIMARY KEY,
    order_id INT NOT NULL,
    author_id INT NOT NULL,
    recorded_at DATETIME NOT NULL DEFAULT (UTC_TIMESTAMP()),
    title VARCHAR(160) NOT NULL,
    body TEXT NOT NULL,
    FOREIGN KEY (order_id) REFERENCES work_orders(id) ON DELETE CASCADE,
    FOREIGN KEY (author_id) REFERENCES users(id) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;
CREATE TABLE notifications (
    id INT AUTO_INCREMENT PRIMARY KEY,
    user_id INT NOT NULL,
    kind ENUM('Срок','Склад','Назначение') NOT NULL,
    message TEXT NOT NULL,
    is_read BOOLEAN NOT NULL DEFAULT FALSE CHECK (is_read IN (0,1)),
    FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_as_cs;

-- Единый маршрут: проверка перехода и список действий для окна используют одно представление.
CREATE SQL SECURITY INVOKER VIEW stage_routes AS
SELECT steps.stage, steps.advance, 'Отменена' AS cancel FROM (
    SELECT 'Принята' AS stage, 'Диагностика' AS advance
    UNION ALL SELECT 'Диагностика', 'В ремонте'
    UNION ALL SELECT 'В ремонте', 'Готова'
    UNION ALL SELECT 'Готова', 'Выдана'
) steps;

DELIMITER $$
CREATE PROCEDURE check_slot(IN p_order INT, IN p_tech INT, IN p_place SMALLINT)
SQL SECURITY INVOKER
BEGIN
    DECLARE v_order INT;
    DECLARE v_capacity SMALLINT;
    SELECT id INTO v_order FROM work_orders WHERE id=p_order AND status NOT IN ('Выдана','Отменена') FOR UPDATE;
    IF v_order IS NULL THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Нужен открытый заказ'; END IF;
    SELECT daily_limit INTO v_capacity FROM technicians WHERE id=p_tech FOR SHARE;
    IF v_capacity IS NULL OR p_place > v_capacity THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='У мастера нет такого места в графике';
    END IF;
END$$
CREATE TRIGGER validate_slot_insert BEFORE INSERT ON work_slots FOR EACH ROW
    CALL check_slot(NEW.order_id, NEW.technician_id, NEW.slot_no)$$
CREATE TRIGGER validate_slot_update BEFORE UPDATE ON work_slots FOR EACH ROW
    CALL check_slot(NEW.order_id, NEW.technician_id, NEW.slot_no)$$
CREATE TRIGGER keep_booked_slots BEFORE UPDATE ON technicians FOR EACH ROW
BEGIN
    IF NEW.daily_limit < OLD.daily_limit AND EXISTS (SELECT 1 FROM work_slots
        WHERE technician_id=OLD.id AND slot_no > NEW.daily_limit FOR SHARE) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Перенесите назначения перед уменьшением лимита';
    END IF;
END$$

CREATE PROCEDURE check_warranty(IN p_order INT, IN p_accepted DATE)
SQL SECURITY INVOKER
BEGIN
    IF NOT EXISTS (SELECT 1 FROM work_orders o JOIN repair_intakes i ON i.id=o.intake_id
        JOIN appliances a ON a.id=i.appliance_id WHERE o.id=p_order
        AND DATE(i.received_at) <= a.warranty_until AND DATE(i.received_at) <= p_accepted FOR SHARE) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Гарантия не подтверждена на дату приёмки';
    END IF;
END$$
CREATE TRIGGER validate_warranty_insert BEFORE INSERT ON warranty_cases FOR EACH ROW
    CALL check_warranty(NEW.order_id, NEW.accepted_on)$$
CREATE TRIGGER validate_warranty_update BEFORE UPDATE ON warranty_cases FOR EACH ROW
    CALL check_warranty(NEW.order_id, NEW.accepted_on)$$

CREATE TRIGGER snapshot_price BEFORE INSERT ON parts_usage FOR EACH ROW
BEGIN
    DECLARE v_order INT;
    DECLARE v_price DECIMAL(12,2);
    SELECT o.id INTO v_order FROM protocols p JOIN work_orders o ON o.id=p.order_id
        WHERE p.id=NEW.protocol_id AND p.closed_at IS NULL AND o.status IN ('Принята','Диагностика','В ремонте') FOR UPDATE;
    IF v_order IS NULL THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Нет открытого протокола'; END IF;
    SELECT price INTO v_price FROM spare_parts WHERE id=NEW.part_id FOR UPDATE;
    IF v_price IS NULL THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Нет такой запчасти'; END IF;
    SET NEW.unit_price = v_price;
END$$
CREATE TRIGGER debit_stock AFTER INSERT ON parts_usage FOR EACH ROW
BEGIN
    UPDATE spare_parts SET stock=stock-NEW.quantity WHERE id=NEW.part_id AND stock >= NEW.quantity;
    IF ROW_COUNT() <> 1 THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Недостаточно деталей на складе'; END IF;
END$$
CREATE TRIGGER preserve_usage_update BEFORE UPDATE ON parts_usage FOR EACH ROW
    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Проведённый расход не редактируется'$$
CREATE TRIGGER preserve_usage_delete BEFORE DELETE ON parts_usage FOR EACH ROW
    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Проведённый расход не удаляется'$$
CREATE TRIGGER preserve_history_update BEFORE UPDATE ON status_history FOR EACH ROW
    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='История не редактируется'$$
CREATE TRIGGER preserve_history_delete BEFORE DELETE ON status_history FOR EACH ROW
    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='История не удаляется'$$
CREATE TRIGGER preserve_protocol_update BEFORE UPDATE ON protocols FOR EACH ROW
BEGIN
    IF OLD.closed_at IS NOT NULL THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Протокол уже закрыт'; END IF;
END$$
CREATE TRIGGER preserve_protocol_delete BEFORE DELETE ON protocols FOR EACH ROW
BEGIN
    IF OLD.closed_at IS NOT NULL THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Протокол уже закрыт'; END IF;
END$$

-- Событие и его эффекты — один INSERT в InnoDB, в том числе при autocommit=1.
CREATE TRIGGER prepare_stage BEFORE INSERT ON status_history FOR EACH ROW
BEGIN
    DECLARE v_previous VARCHAR(20);
    SELECT status INTO v_previous FROM work_orders WHERE id=NEW.order_id FOR UPDATE;
    IF v_previous IS NULL THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Заказ не найден'; END IF;
    IF NEW.new_status='Принята' AND v_previous='Принята' THEN
        SET NEW.old_status = NULL;
    ELSE
        IF NOT EXISTS (SELECT 1 FROM stage_routes r WHERE r.stage=v_previous AND NEW.new_status IN (r.advance,r.cancel)) THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Недопустимый переход статуса';
        END IF;
        IF NEW.new_status <> 'Отменена' AND NOT EXISTS (SELECT 1 FROM work_slots WHERE order_id=NEW.order_id FOR SHARE) THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Не назначен мастер';
        END IF;
        IF NEW.new_status='В ремонте' AND NOT EXISTS (SELECT 1 FROM protocols WHERE order_id=NEW.order_id AND TRIM(diagnosis) <> '' FOR SHARE) THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Нет заключения диагностики';
        END IF;
        IF NEW.new_status='Готова' AND NOT EXISTS (SELECT 1 FROM protocols WHERE order_id=NEW.order_id AND TRIM(works) <> '' FOR SHARE) THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Не описаны выполненные работы';
        END IF;
        SET NEW.old_status = v_previous;
    END IF;
END$$
CREATE TRIGGER apply_stage AFTER INSERT ON status_history FOR EACH ROW
BEGIN
    IF NEW.old_status IS NOT NULL THEN
        IF NEW.new_status IN ('Готова','Отменена') THEN
            UPDATE protocols SET closed_at=NEW.changed_at WHERE order_id=NEW.order_id AND closed_at IS NULL;
        END IF;
        UPDATE work_orders SET status=NEW.new_status,
            issued_at=IF(NEW.new_status='Выдана', NEW.changed_at, NULL),
            cancel_reason=IF(NEW.new_status='Отменена', NEW.reason, NULL) WHERE id=NEW.order_id;
        IF NEW.new_status IN ('Выдана','Отменена') THEN DELETE FROM work_slots WHERE order_id=NEW.order_id; END IF;
    END IF;
END$$
CREATE PROCEDURE change_stage(IN p_order INT, IN p_next VARCHAR(20), IN p_author INT,
                              IN p_reason VARCHAR(500), IN p_at DATETIME)
SQL SECURITY INVOKER
    INSERT INTO status_history (order_id, author_id, new_status, reason, changed_at)
    VALUES (p_order, p_author, p_next, p_reason, COALESCE(p_at, UTC_TIMESTAMP()))$$
DELIMITER ;

CREATE SQL SECURITY INVOKER VIEW order_totals AS
SELECT o.id AS order_id, o.number, o.status, o.issued_at, w.id IS NOT NULL AS warranty,
       COALESCE(p.labor_amount, 0) AS labor, COALESCE(m.cost, 0) AS materials,
       CASE WHEN w.id IS NOT NULL THEN 0 ELSE COALESCE(p.labor_amount, 0) + COALESCE(m.cost, 0) END AS payable
FROM work_orders o LEFT JOIN protocols p ON p.order_id=o.id
LEFT JOIN warranty_cases w ON w.order_id=o.id
LEFT JOIN (SELECT protocol_id, SUM(quantity * unit_price) AS cost FROM parts_usage GROUP BY protocol_id) m ON m.protocol_id=p.id;
