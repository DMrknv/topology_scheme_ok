<?php
declare(strict_types=1);

function rb_database(): PDO {
    $cfg = require __DIR__ . '/config.example.php';
    if (is_file(__DIR__ . '/config.local.php')) {
        $cfg = array_replace($cfg, require __DIR__ . '/config.local.php');
    }
    $password = getenv('REMBURO_DB_PASSWORD') ?: $cfg['password'];
    if ($password === '') { throw new RuntimeException('Database password not configured'); }
    $options = [PDO::ATTR_ERRMODE => PDO::ERRMODE_EXCEPTION, PDO::ATTR_EMULATE_PREPARES => false,
        PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC, PDO::ATTR_TIMEOUT => 8,
        PDO::MYSQL_ATTR_MULTI_STATEMENTS => false];
    // A private Unix socket is an explicit alternative for co-located PHP/MySQL and tests.
    if (!empty($cfg['socket'])) {
        $endpoint = 'unix_socket=' . $cfg['socket'];
    } else {
        $endpoint = 'host=' . $cfg['host'] . ';port=3306';
        if (!is_readable($cfg['ca'])) { throw new RuntimeException('Trusted CA missing'); }
        $options[PDO::MYSQL_ATTR_SSL_CA] = $cfg['ca'];
        $options[PDO::MYSQL_ATTR_SSL_VERIFY_SERVER_CERT] = true;
    }
    $db = new PDO('mysql:' . $endpoint . ';dbname=' . $cfg['database'] . ';charset=utf8mb4', $cfg['user'], $password, $options);
    if (empty($cfg['socket']) && empty(rb_call($db,'rb_transport',[])[0][0]['Value'])) {
        throw new RuntimeException('MySQL TLS required');
    }
    return $db;
}

// Procedure names come exclusively from server code. All values are bound, never interpolated.
function rb_call(PDO $db, string $procedure, array $values): array {
    $marks = implode(',', array_fill(0, count($values), '?'));
    $q = $db->prepare("CALL $procedure($marks)");
    try {
        foreach (array_values($values) as $i => $v) {
            $type = $v === null ? PDO::PARAM_NULL : (is_bool($v) || is_int($v) ? PDO::PARAM_INT : PDO::PARAM_STR);
            $q->bindValue($i + 1, is_bool($v) ? (int)$v : $v, $type);
        }
        $q->execute(); $sets = [];
        do { if ($q->columnCount() > 0) { $sets[] = $q->fetchAll(); } } while ($q->nextRowset());
        return $sets;
    } finally { $q->closeCursor(); }
}
