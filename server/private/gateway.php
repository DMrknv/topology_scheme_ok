<?php
declare(strict_types=1);
require_once __DIR__ . '/database.php';

final class RequestError extends RuntimeException {}
function rb_snapshot_rows(array $sets): array {
    [$devices,$team,$parts,$orders,$usage,$history] = $sets;
    $indexed = [];
    foreach ($parts as $i=>$part) { $parts[$i]['NeedsRestock'] = (bool)$part['NeedsRestock']; }
    foreach ($orders as $o) {
        foreach (['Warranty','IsOpen','CanEditProtocol','Overdue'] as $flag) { $o[$flag] = (bool)$o[$flag]; }
        $o['NextStages'] = json_decode($o['NextStages'],true,8,JSON_THROW_ON_ERROR);
        $o['Parts'] = []; $o['History'] = []; $indexed[$o['Id']] = $o;
    }
    foreach ($usage as $u) { $indexed[$u['OrderId']]['Parts'][] = $u; }
    foreach ($history as $h) { $h['At'] = $h['AtTime']; $indexed[$h['OrderId']]['History'][] = $h; }
    return ['Devices'=>$devices,'Team'=>$team,'Stock'=>$parts,'Orders'=>array_values($indexed)];
}
function rb_dispatch(PDO $db, string $action, array $input, string $bearer): mixed {
    if ($action === 'login') {
        $email = $input['email'] ?? ''; $password = $input['password'] ?? '';
        if (!is_string($email) || !is_string($password) || strlen($email)>254 || strlen($password)>72 || $password==='') {
            throw new RequestError('Неверный e-mail или пароль.',401);
        }
        $user = rb_call($db,'rb_login_lookup',[$email])[0][0] ?? null;
        // Constant work for unknown/disabled/rate-limited accounts. Not an account or login secret.
        $dummy = '$2y$12$92IXUNpkjO0rOQ5byMi.Ye4oKoEa3Ro9llC/.og/at2uheWG/igi.';
        if (!password_verify($password,$user['password_hash'] ?? $dummy) || !$user) {
            throw new RequestError('Неверный e-mail или пароль.',401);
        }
        return rb_call($db,'rb_login_issue',[$user['id'],$user['password_hash']])[0][0];
    }
    if (!preg_match('/^Bearer ([A-F0-9]{64})$/D',$bearer,$match)) { throw new RequestError('Требуется вход.',401); }
    // No public route for provisioning, issuing sessions, table access or internal helper procedures.
    $routes = [
        'read'=>['rb_snapshot',[]], 'logout'=>['rb_logout',[]],
        'save'=>['rb_save_device',['id','row']], 'remove'=>['rb_delete_device',['id']],
        'import'=>['rb_import_devices',['rows']], 'open'=>['rb_open_order',['id','fault','priority','due','warranty']],
        'assign'=>['rb_assign',['id','tech','day']], 'stage'=>['rb_stage',['id','stage','reason']],
        'protocol'=>['rb_protocol',['id','diagnosis','works','labor']], 'consume'=>['rb_consume',['id','part','qty']],
        'receive'=>['rb_receive',['part','qty']], 'part'=>['rb_add_part',['article','name','price','minimum']],
        'tech'=>['rb_add_tech',['name','slots']], 'report'=>['rb_report',['from','to']],
    ];
    if (!isset($routes[$action])) { throw new RequestError('Неизвестная операция.',404); }
    [$routine,$keys]=$routes[$action]; $values=[$match[1]];
    foreach ($keys as $key) {
        if (!array_key_exists($key,$input)) { throw new RequestError('Отсутствует параметр запроса.',400); }
        $v=$input[$key];
        if ($key==='row' || $key==='rows') {
            if (!is_array($v)) { throw new RequestError('Неверный формат записи.',400); }
            $v=json_encode($v,JSON_THROW_ON_ERROR|JSON_UNESCAPED_UNICODE);
        } elseif (is_array($v)) { throw new RequestError('Неверный тип параметра.',400); }
        $values[]=$v;
    }
    $sets=rb_call($db,$routine,$values);
    if ($action==='read') { return rb_snapshot_rows($sets); }
    if ($action==='report') { return $sets[0]; }
    return $sets[0][0] ?? (object)[];
}
