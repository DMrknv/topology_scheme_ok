-- Не изменяет строки, не создаёт пользователей, не раскрывает сеансы и хеши.
USE `dhotcenkov_prakt`;
SELECT VERSION() AS mysql_version,DATABASE() AS active_schema;
SELECT code,name FROM roles ORDER BY code;
SELECT COUNT(*) AS innodb_tables FROM information_schema.tables
    WHERE table_schema=DATABASE() AND table_type='BASE TABLE' AND engine='InnoDB';
SELECT routine_name FROM information_schema.routines
    WHERE routine_schema=DATABASE() AND routine_type='PROCEDURE' ORDER BY routine_name;
SELECT COUNT(*) AS operator_count FROM users;
