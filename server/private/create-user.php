<?php
declare(strict_types=1);
// Administrator-only CLI outside the web root. Passwords never appear in process arguments.
if (PHP_SAPI !== 'cli') { http_response_code(404); exit; }
require __DIR__ . '/database.php';
$action=$argv[1] ?? ''; $email=$argv[2] ?? '';
$create=$argc===4 && in_array($action,['manager','duty'],true) && trim($argv[3])!=='';
if ((!$create && !($argc===3 && in_array($action,['reset','disable'],true))) || !preg_match('/^[^\s@]+@[^\s@]+\.[^\s@]+$/D',$email)) {
    fwrite(STDERR,"php create-user.php manager|duty email \"Имя\"\nphp create-user.php reset|disable email\n"); exit(2);
}
try {
    $db=rb_database();
    if ($action==='disable') { rb_call($db,'rb_reset_operator',[$email,null]); echo "Вход отключён, сеансы отозваны.\n"; exit; }
    $password=bin2hex(random_bytes(16)); $hash=password_hash($password,PASSWORD_BCRYPT,['cost'=>12]);
    if ($create) { rb_call($db,'rb_create_operator',[$email,$argv[3],$action,$hash]); }
    else { rb_call($db,'rb_reset_operator',[$email,$hash]); }
    fwrite(STDOUT,"Передайте новый пароль сотруднику приватно: $password\n");
} catch (Throwable $e) { fwrite(STDERR,"Операция отклонена. Проверьте подключение, права и e-mail.\n"); exit(1); }
