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
