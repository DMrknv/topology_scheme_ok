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
-- Публичные операции мастерской. Только доверенный шлюз вызывает их с параметрами.
USE `dhotcenkov_prakt`;
SET NAMES utf8mb4 COLLATE utf8mb4_0900_as_cs;
DELIMITER $$
CREATE PROCEDURE rb_transport() SHOW SESSION STATUS LIKE 'Ssl_cipher'$$
-- Только для администратора установки (не публикуется как метод HTTPS).
CREATE PROCEDURE rb_create_operator(IN p_email VARCHAR(254), IN p_name VARCHAR(160), IN p_role VARCHAR(32), IN p_hash VARCHAR(60))
BEGIN
    DECLARE v_role INT;
    SELECT id INTO v_role FROM roles WHERE code=p_role;
    IF v_role IS NULL OR TRIM(p_name)='' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Проверьте имя и роль'; END IF;
    INSERT INTO users(role_id,email,full_name,password_hash) VALUES(v_role,LOWER(TRIM(p_email)),TRIM(p_name),p_hash);
END$$
-- Закрытый административный вызов. NULL отключает профиль; новый bcrypt меняет пароль.
CREATE PROCEDURE rb_reset_operator(IN p_email VARCHAR(254), IN p_hash VARCHAR(60))
BEGIN
    DECLARE v_user INT; DECLARE EXIT HANDLER FOR SQLEXCEPTION BEGIN ROLLBACK; RESIGNAL; END;
    START TRANSACTION; SELECT id INTO v_user FROM users WHERE email=LOWER(TRIM(p_email)) FOR UPDATE;
    IF v_user IS NULL THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Профиль не найден'; END IF;
    UPDATE users SET enabled=(p_hash IS NOT NULL),password_hash=COALESCE(p_hash,password_hash),login_attempts=0,login_window=NULL WHERE id=v_user;
    DELETE FROM app_sessions WHERE user_id=v_user; COMMIT;
END$$
-- Хеш получает только сервер PHP для password_verify; он никогда не уходит в EXE.
CREATE PROCEDURE rb_login_lookup(IN p_email VARCHAR(254))
BEGIN
    DECLARE EXIT HANDLER FOR SQLEXCEPTION BEGIN ROLLBACK; RESIGNAL; END;
    START TRANSACTION;
    UPDATE users SET login_attempts=IF(login_window IS NULL OR login_window<=UTC_TIMESTAMP()-INTERVAL 15 MINUTE,1,LEAST(login_attempts+1,11)),
        login_window=IF(login_window IS NULL OR login_window<=UTC_TIMESTAMP()-INTERVAL 15 MINUTE,UTC_TIMESTAMP(),login_window)
        WHERE email=LOWER(TRIM(p_email)) AND enabled=1;
    SELECT id,password_hash FROM users WHERE email=LOWER(TRIM(p_email)) AND enabled=1 AND login_attempts<=10;
    COMMIT;
END$$
CREATE PROCEDURE rb_login_issue(IN p_user INT, IN p_verified_hash VARCHAR(60))
BEGIN
    DECLARE v_role VARCHAR(32); DECLARE v_name VARCHAR(160); DECLARE v_token CHAR(64);
    DECLARE EXIT HANDLER FOR SQLEXCEPTION BEGIN ROLLBACK; RESIGNAL; END;
    START TRANSACTION;
    SELECT r.code,u.full_name INTO v_role,v_name FROM users u JOIN roles r ON u.role_id=r.id
        WHERE u.id=p_user AND u.enabled=1 AND u.password_hash=p_verified_hash AND u.login_attempts BETWEEN 1 AND 10 FOR UPDATE;
    IF v_role IS NULL THEN SIGNAL SQLSTATE '45001' SET MESSAGE_TEXT='Вход не подтверждён'; END IF;
    SET v_token=HEX(RANDOM_BYTES(32));
    DELETE FROM app_sessions WHERE expires_at<=UTC_TIMESTAMP();
    INSERT INTO app_sessions(token_digest,user_id,expires_at) VALUES(UNHEX(SHA2(v_token,256)),p_user,UTC_TIMESTAMP()+INTERVAL 12 HOUR);
    UPDATE users SET login_attempts=0,login_window=NULL WHERE id=p_user;
    COMMIT;
    SELECT v_token AS Token,v_role AS Role,v_name AS Name;
END$$
CREATE PROCEDURE rb_authorize(IN p_token VARCHAR(64), IN p_manager BOOLEAN, OUT p_user INT)
BEGIN
    DECLARE v_role VARCHAR(32);
    SET p_user=NULL;
    SELECT u.id,r.code INTO p_user,v_role FROM app_sessions s JOIN users u ON u.id=s.user_id JOIN roles r ON r.id=u.role_id
        WHERE s.token_digest=UNHEX(SHA2(p_token,256)) AND s.expires_at>UTC_TIMESTAMP() AND u.enabled=1 FOR SHARE;
    IF p_user IS NULL THEN SIGNAL SQLSTATE '45001' SET MESSAGE_TEXT='Требуется повторный вход'; END IF;
    IF p_manager AND v_role<>'manager' THEN SIGNAL SQLSTATE '45002' SET MESSAGE_TEXT='Эта операция доступна только менеджеру'; END IF;
END$$
CREATE PROCEDURE rb_logout(IN p_token VARCHAR(64))
    DELETE FROM app_sessions WHERE token_digest=UNHEX(SHA2(p_token,256))$$

CREATE PROCEDURE rb_snapshot(IN p_token VARCHAR(64))
BEGIN
    DECLARE actor INT;
    DECLARE EXIT HANDLER FOR SQLEXCEPTION BEGIN ROLLBACK; RESIGNAL; END;
    SET TRANSACTION ISOLATION LEVEL REPEATABLE READ;
    START TRANSACTION WITH CONSISTENT SNAPSHOT;
    CALL rb_authorize(p_token,FALSE,actor);
    SELECT a.id AS Id,a.serial AS Serial,m.category AS Category,m.brand AS Brand,m.model AS Model,c.alias AS Owner,w.name AS Branch,
        a.warranty_until AS WarrantyUntil, IF(latest.open_appliance_id IS NULL,NULL,latest.id) AS ActiveOrderId,
        CASE latest.status WHEN 'Выдана' THEN 'Исправна' WHEN 'Отменена' THEN 'Без ремонта' ELSE COALESCE(latest.status,'На учёте') END AS `Condition`
        FROM appliances a JOIN appliance_models m ON m.id=a.model_id JOIN clients c ON c.id=a.owner_id JOIN workshops w ON w.id=a.workshop_id
        LEFT JOIN work_orders latest ON latest.id=(SELECT MAX(last_job.id) FROM work_orders last_job WHERE last_job.appliance_id=a.id)
        ORDER BY a.id;
    SELECT id AS Id,name AS Name,daily_limit AS Slots FROM technicians ORDER BY id;
    SELECT id AS Id,name AS Name,article AS Article,price AS Price,stock AS Stock,minimum AS Minimum,stock<=minimum AS NeedsRestock FROM spare_parts ORDER BY id;
    SELECT o.id AS Id,o.number AS Number,o.appliance_id AS DeviceId,i.fault AS Fault,i.received_at AS Received,o.priority AS Priority,
        o.status AS Status,o.due_on AS Due,o.issued_at AS IssuedAt,t.warranty AS Warranty,t.labor AS Labor,t.materials AS Materials,t.payable AS Total,
        p.diagnosis AS Diagnosis,p.works AS Works,s.technician_id AS TechId,s.planned_on AS Planned,
        o.open_appliance_id IS NOT NULL AS IsOpen, p.closed_at IS NULL AS CanEditProtocol,
        o.open_appliance_id IS NOT NULL AND o.due_on<UTC_DATE() AS Overdue,
        IF(o.open_appliance_id IS NULL,NULL,DATEDIFF(UTC_DATE(),i.received_at)) AS DaysInService,
        IF(r.stage IS NULL,JSON_ARRAY(),JSON_ARRAY(r.advance,r.cancel)) AS NextStages
        FROM work_orders o JOIN repair_intakes i ON i.id=o.intake_id JOIN order_totals t ON t.order_id=o.id
        JOIN protocols p ON p.order_id=o.id LEFT JOIN work_slots s ON s.order_id=o.id LEFT JOIN stage_routes r ON r.stage=o.status ORDER BY o.id;
    SELECT p.order_id AS OrderId,u.part_id AS PartId,u.quantity AS Quantity,u.unit_price AS UnitPrice
        FROM parts_usage u JOIN protocols p ON p.id=u.protocol_id ORDER BY u.id;
    SELECT OrderId,AtTime,Action,Reason FROM (
        SELECT h.order_id AS OrderId,h.changed_at AS AtTime,CONCAT(h.new_status,' · ',u.full_name) AS Action,h.reason AS Reason,0 AS kind,h.id
            FROM status_history h JOIN users u ON h.author_id=u.id
        UNION ALL SELECT n.order_id,n.recorded_at,CONCAT(n.title,' · ',u.full_name),n.body,1,n.id FROM notes n JOIN users u ON n.author_id=u.id
    ) events ORDER BY AtTime,kind,id;
    COMMIT;
END$$

-- Внутренняя операция без COMMIT: импорт и одиночное сохранение используют одни правила.
CREATE PROCEDURE rb_device_row(IN p_id INT, IN p_row JSON, OUT p_saved INT)
BEGIN
    DECLARE v_serial,v_category,v_brand,v_model,v_owner,v_branch VARCHAR(255); DECLARE v_date DATE;
    DECLARE v_client,v_site,v_type INT;
    IF p_id IS NULL OR p_id<0 OR p_row IS NULL OR JSON_TYPE(p_row)<>'OBJECT' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Неверная карточка'; END IF;
    SELECT Serial,Category,Brand,Model,Owner,Branch,WarrantyUntil INTO v_serial,v_category,v_brand,v_model,v_owner,v_branch,v_date
        FROM JSON_TABLE(p_row,'$' COLUMNS(Serial VARCHAR(1024) PATH '$.Serial' ERROR ON EMPTY,Category VARCHAR(1024) PATH '$.Category' ERROR ON EMPTY,
          Brand VARCHAR(1024) PATH '$.Brand' ERROR ON EMPTY,Model VARCHAR(1024) PATH '$.Model' ERROR ON EMPTY,Owner VARCHAR(1024) PATH '$.Owner' ERROR ON EMPTY,
          Branch VARCHAR(1024) PATH '$.Branch' ERROR ON EMPTY,WarrantyUntil DATE PATH '$.WarrantyUntil' NULL ON EMPTY ERROR ON ERROR)) j;
    IF COALESCE(LEAST(CHAR_LENGTH(TRIM(v_serial)),CHAR_LENGTH(TRIM(v_category)),CHAR_LENGTH(TRIM(v_brand)),CHAR_LENGTH(TRIM(v_model)),
        CHAR_LENGTH(TRIM(v_owner)),CHAR_LENGTH(TRIM(v_branch))),0)=0 THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Заполните поля карточки техники'; END IF;
    IF p_id>0 AND NOT EXISTS(SELECT 1 FROM appliances WHERE id=p_id FOR UPDATE) THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Прибор не найден'; END IF;
    INSERT INTO clients(alias) VALUES(TRIM(v_owner)) ON DUPLICATE KEY UPDATE id=LAST_INSERT_ID(id); SET v_client=LAST_INSERT_ID();
    INSERT INTO workshops(name) VALUES(TRIM(v_branch)) ON DUPLICATE KEY UPDATE id=LAST_INSERT_ID(id); SET v_site=LAST_INSERT_ID();
    INSERT INTO appliance_models(category,brand,model) VALUES(TRIM(v_category),TRIM(v_brand),TRIM(v_model)) ON DUPLICATE KEY UPDATE id=LAST_INSERT_ID(id); SET v_type=LAST_INSERT_ID();
    IF p_id=0 THEN
        INSERT INTO appliances(model_id,workshop_id,owner_id,serial,warranty_until) VALUES(v_type,v_site,v_client,UPPER(TRIM(v_serial)),v_date);
        SET p_saved=LAST_INSERT_ID();
    ELSE
        UPDATE appliances SET model_id=v_type,workshop_id=v_site,owner_id=v_client,serial=UPPER(TRIM(v_serial)),warranty_until=v_date WHERE id=p_id;
        SET p_saved=p_id;
    END IF;
END$$
CREATE PROCEDURE rb_save_device(IN p_token VARCHAR(64),IN p_id INT,IN p_row JSON)
BEGIN
    DECLARE actor,saved INT; DECLARE EXIT HANDLER FOR SQLEXCEPTION BEGIN ROLLBACK; RESIGNAL; END;
    START TRANSACTION; CALL rb_authorize(p_token,FALSE,actor); CALL rb_device_row(p_id,p_row,saved); COMMIT; SELECT saved AS Id;
END$$
CREATE PROCEDURE rb_import_devices(IN p_token VARCHAR(64),IN p_rows JSON)
BEGIN
    DECLARE actor,saved INT; DECLARE i INT DEFAULT 0; DECLARE EXIT HANDLER FOR SQLEXCEPTION BEGIN ROLLBACK; RESIGNAL; END;
    START TRANSACTION; CALL rb_authorize(p_token,TRUE,actor);
    IF p_rows IS NULL OR JSON_TYPE(p_rows)<>'ARRAY' OR JSON_LENGTH(p_rows) NOT BETWEEN 1 AND 2000 THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Импорт: от 1 до 2000 приборов'; END IF;
    WHILE i<JSON_LENGTH(p_rows) DO CALL rb_device_row(0,JSON_EXTRACT(p_rows,CONCAT('$[',i,']')),saved); SET i=i+1; END WHILE;
    COMMIT;
END$$
CREATE PROCEDURE rb_delete_device(IN p_token VARCHAR(64),IN p_id INT)
BEGIN
    DECLARE actor INT; DECLARE EXIT HANDLER FOR SQLEXCEPTION BEGIN ROLLBACK; RESIGNAL; END;
    START TRANSACTION; CALL rb_authorize(p_token,TRUE,actor); DELETE FROM appliances WHERE id=p_id;
    IF ROW_COUNT()<>1 THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Прибор не найден'; END IF; COMMIT;
END$$
CREATE PROCEDURE rb_open_order(IN p_token VARCHAR(64),IN p_device INT,IN p_fault VARCHAR(800),IN p_priority VARCHAR(20),IN p_due DATE,IN p_warranty BOOLEAN)
BEGIN
    DECLARE actor,owner,intake,job INT; DECLARE EXIT HANDLER FOR SQLEXCEPTION BEGIN ROLLBACK; RESIGNAL; END;
    START TRANSACTION; CALL rb_authorize(p_token,FALSE,actor);
    SELECT owner_id INTO owner FROM appliances WHERE id=p_device FOR UPDATE;
    IF owner IS NULL OR NULLIF(TRIM(p_fault),'') IS NULL OR p_due IS NULL OR p_due<UTC_DATE() OR p_priority NOT IN ('Обычный','Срочный') THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Проверьте прибор, неисправность, приоритет и срок'; END IF;
    INSERT INTO repair_intakes(appliance_id,client_id,fault) VALUES(p_device,owner,TRIM(p_fault)); SET intake=LAST_INSERT_ID();
    INSERT INTO work_orders(intake_id,appliance_id,number,priority,due_on) VALUES(intake,p_device,CONCAT('ЗН-',LPAD(intake,GREATEST(4,CHAR_LENGTH(intake)),'0')),p_priority,p_due); SET job=LAST_INSERT_ID();
    IF p_warranty THEN INSERT INTO warranty_cases(order_id,basis) VALUES(job,'Гарантия подтверждена при приёмке'); END IF;
    INSERT INTO protocols(order_id) VALUES(job); CALL change_stage(job,'Принята',actor,'Приёмка в мастерскую',NULL);
    COMMIT; SELECT job AS Id;
END$$
CREATE PROCEDURE rb_assign(IN p_token VARCHAR(64),IN p_order INT,IN p_tech INT,IN p_day DATE)
BEGIN
    DECLARE actor,job,capacity INT; DECLARE place INT DEFAULT 1;
    DECLARE EXIT HANDLER FOR SQLEXCEPTION BEGIN ROLLBACK; RESIGNAL; END;
    START TRANSACTION; CALL rb_authorize(p_token,FALSE,actor);
    SELECT id INTO job FROM work_orders WHERE id=p_order AND status NOT IN ('Выдана','Отменена') FOR UPDATE;
    IF job IS NULL THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Нужен открытый заказ'; END IF;
    DELETE FROM work_slots WHERE order_id=job;
    IF p_tech IS NOT NULL THEN
        SELECT daily_limit INTO capacity FROM technicians WHERE id=p_tech FOR UPDATE;
        IF p_day IS NULL OR p_day<UTC_DATE() OR capacity IS NULL THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Проверьте мастера и дату'; END IF;
        WHILE place<=capacity AND EXISTS(SELECT 1 FROM work_slots WHERE technician_id=p_tech AND planned_on=p_day AND slot_no=place FOR UPDATE) DO SET place=place+1; END WHILE;
        INSERT INTO work_slots(order_id,technician_id,planned_on,slot_no) VALUES(job,p_tech,p_day,place);
    END IF;
    INSERT INTO notes(order_id,author_id,title,body) VALUES(job,actor,'График',IF(p_tech IS NULL,'Назначение снято',CONCAT('Мастер №',p_tech,' · ',p_day))); COMMIT;
END$$
CREATE PROCEDURE rb_stage(IN p_token VARCHAR(64),IN p_order INT,IN p_status VARCHAR(20),IN p_reason VARCHAR(500))
BEGIN
    DECLARE actor INT; DECLARE EXIT HANDLER FOR SQLEXCEPTION BEGIN ROLLBACK; RESIGNAL; END;
    START TRANSACTION; CALL rb_authorize(p_token,FALSE,actor); CALL change_stage(p_order,p_status,actor,p_reason,NULL); COMMIT;
END$$
CREATE PROCEDURE rb_protocol(IN p_token VARCHAR(64),IN p_order INT,IN p_diagnosis VARCHAR(2000),IN p_works VARCHAR(2000),IN p_labor DECIMAL(12,2))
BEGIN
    DECLARE actor,doc INT; DECLARE EXIT HANDLER FOR SQLEXCEPTION BEGIN ROLLBACK; RESIGNAL; END;
    START TRANSACTION; CALL rb_authorize(p_token,FALSE,actor);
    SELECT id INTO doc FROM protocols WHERE order_id=p_order AND closed_at IS NULL FOR UPDATE;
    IF doc IS NULL OR p_labor NOT BETWEEN 0 AND 1000000 THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Нет открытого протокола или неверна стоимость'; END IF;
    UPDATE protocols SET diagnosis=TRIM(p_diagnosis),works=TRIM(p_works),labor_amount=p_labor WHERE id=doc;
    INSERT INTO notes(order_id,author_id,title,body) VALUES(p_order,actor,'Протокол','Сохранены результаты диагностики и работ'); COMMIT;
END$$
CREATE PROCEDURE rb_consume(IN p_token VARCHAR(64),IN p_order INT,IN p_part INT,IN p_qty INT)
BEGIN
    DECLARE actor,doc INT; DECLARE EXIT HANDLER FOR SQLEXCEPTION BEGIN ROLLBACK; RESIGNAL; END;
    START TRANSACTION; CALL rb_authorize(p_token,FALSE,actor);
    SELECT id INTO doc FROM protocols WHERE order_id=p_order;
    INSERT INTO parts_usage(protocol_id,part_id,quantity) VALUES(doc,p_part,p_qty);
    INSERT INTO notes(order_id,author_id,title,body) VALUES(p_order,actor,'Расход',CONCAT('Позиция №',p_part,' × ',p_qty)); COMMIT;
END$$
CREATE PROCEDURE rb_receive(IN p_token VARCHAR(64),IN p_part INT,IN p_qty INT)
BEGIN
    DECLARE actor INT; DECLARE EXIT HANDLER FOR SQLEXCEPTION BEGIN ROLLBACK; RESIGNAL; END;
    START TRANSACTION; CALL rb_authorize(p_token,TRUE,actor);
    UPDATE spare_parts SET stock=stock+p_qty WHERE id=p_part AND p_qty>0 AND stock<=1000000-p_qty;
    IF ROW_COUNT()<>1 THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Проверьте артикул и количество'; END IF; COMMIT;
END$$
CREATE PROCEDURE rb_add_part(IN p_token VARCHAR(64),IN p_article VARCHAR(32),IN p_name VARCHAR(160),IN p_price DECIMAL(12,2),IN p_min INT)
BEGIN
    DECLARE actor INT; DECLARE EXIT HANDLER FOR SQLEXCEPTION BEGIN ROLLBACK; RESIGNAL; END;
    START TRANSACTION; CALL rb_authorize(p_token,TRUE,actor);
    IF TRIM(p_article)='' OR TRIM(p_name)='' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Введите артикул и название'; END IF;
    INSERT INTO spare_parts(article,name,price,stock,minimum) VALUES(TRIM(p_article),TRIM(p_name),p_price,0,p_min); COMMIT;
END$$
CREATE PROCEDURE rb_add_tech(IN p_token VARCHAR(64),IN p_name VARCHAR(160),IN p_slots INT)
BEGIN
    DECLARE actor INT; DECLARE EXIT HANDLER FOR SQLEXCEPTION BEGIN ROLLBACK; RESIGNAL; END;
    START TRANSACTION; CALL rb_authorize(p_token,TRUE,actor);
    INSERT INTO technicians(name,daily_limit) VALUES(TRIM(p_name),p_slots); COMMIT;
END$$
CREATE PROCEDURE rb_report(IN p_token VARCHAR(64),IN p_from DATE,IN p_to DATE)
BEGIN
    DECLARE actor INT;
    CALL rb_authorize(p_token,TRUE,actor);
    IF p_from IS NULL OR p_to IS NULL OR p_to<p_from THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Некорректный период'; END IF;
    WITH totals AS (SELECT COUNT(*) n,COALESCE(SUM(warranty),0) w,COALESCE(SUM(labor),0) l,COALESCE(SUM(materials),0) m,
        COALESCE(SUM(payable),0) due,COALESCE(SUM(IF(warranty,labor+materials,0)),0) wc FROM order_totals
        WHERE issued_at>=p_from AND issued_at<p_to+INTERVAL 1 DAY)
    SELECT 'Выдано заказов' AS Name,CAST(n AS CHAR) AS Value FROM totals
    UNION ALL SELECT 'Из них по гарантии',w FROM totals
    UNION ALL SELECT 'Выручка к получению',CONCAT(FORMAT(due,2,'ru_RU'),' ₽') FROM totals
    UNION ALL SELECT 'Работы',CONCAT(FORMAT(l,2,'ru_RU'),' ₽') FROM totals
    UNION ALL SELECT 'Материалы',CONCAT(FORMAT(m,2,'ru_RU'),' ₽') FROM totals
    UNION ALL SELECT 'Гарантийные затраты',CONCAT(FORMAT(wc,2,'ru_RU'),' ₽') FROM totals
    UNION ALL SELECT CONCAT('В плане · ',t.name),CONCAT(COUNT(s.id),' заявок') FROM technicians t LEFT JOIN work_slots s
        ON s.technician_id=t.id AND s.planned_on BETWEEN p_from AND p_to GROUP BY t.id,t.name;
END$$
DELIMITER ;
