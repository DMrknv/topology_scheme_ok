<?php
declare(strict_types=1);
ini_set('display_errors','0');
header('Content-Type: application/json; charset=UTF-8');
header('Cache-Control: no-store');
header('X-Content-Type-Options: nosniff');
require_once dirname(__DIR__) . '/private/gateway.php';

try {
    if (empty($_SERVER['HTTPS']) || $_SERVER['HTTPS']==='off') { throw new RequestError('Требуется HTTPS.',403); }
    if ($_SERVER['REQUEST_METHOD']!=='POST') { header('Allow: POST'); throw new RequestError('Требуется POST.',405); }
    $raw=file_get_contents('php://input',false,null,0,4194305);
    if (strlen($raw)>4194304) { throw new RequestError('Запрос слишком велик.',413); }
    $req=json_decode($raw,true,32,JSON_THROW_ON_ERROR);
    if (!is_array($req) || !is_string($req['action'] ?? null) || !is_array($req['args'] ?? null)) { throw new RequestError('Неверный запрос.',400); }
    $result=rb_dispatch(rb_database(),$req['action'],$req['args'],$_SERVER['HTTP_AUTHORIZATION'] ?? '');
    echo json_encode(['data'=>$result], JSON_THROW_ON_ERROR|JSON_UNESCAPED_UNICODE);
} catch (Throwable $e) {
    $status=503; $message='Служба мастерской недоступна. Проверьте установку и соединение с БД.';
    if ($e instanceof RequestError) { $status=$e->getCode(); $message=$e->getMessage(); }
    elseif ($e instanceof JsonException) { $status=400; $message='Некорректный JSON.'; }
    elseif ($e instanceof PDOException) {
        $state=$e->errorInfo[0] ?? ''; $code=$e->errorInfo[1] ?? 0;
        if (in_array($state,['45000','45001','45002'],true)) {
            $status=['45000'=>409,'45001'=>401,'45002'=>403][$state]; $message=$e->errorInfo[2];
        } elseif ($state==='23000' || str_starts_with($state,'22') || in_array($code,[3819,1265,1406],true)) {
            $status=409; $message='Проверьте значения, уникальность номера и связанные записи.';
        }
    }
    http_response_code($status); echo json_encode(['error'=>$message],JSON_UNESCAPED_UNICODE);
}
