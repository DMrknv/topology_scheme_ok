<?php
// Integration test ONLY on the disposable rb_integration database over a private Unix socket.
declare(strict_types=1);
require dirname(__DIR__).'/server/private/gateway.php';
if (PHP_SAPI!=='cli' || !getenv('REMBURO_TEST_SOCKET')) { exit(2); }
$db=new PDO('mysql:unix_socket='.getenv('REMBURO_TEST_SOCKET').';dbname=rb_integration;charset=utf8mb4','root',getenv('MYSQL_PWD')?:'',
    [PDO::ATTR_ERRMODE=>PDO::ERRMODE_EXCEPTION,PDO::ATTR_EMULATE_PREPARES=>false,PDO::ATTR_DEFAULT_FETCH_MODE=>PDO::FETCH_ASSOC]);
function check(bool $ok,string $test): void { if (!$ok) { throw new RuntimeException($test); } }
function reject(callable $action,string $code): void {
    try { $action(); } catch (PDOException|RequestError $e) { check((string)$e->getCode()===$code,'Unexpected exception: '.$e->getMessage()); return; }
    throw new RuntimeException('Operation was not rejected');
}
function invoke(string $action,string $token='',array $args=[]): mixed { global $db; return rb_dispatch($db,$action,$args,'Bearer '.$token); }
check($db->query('SELECT DATABASE()')->fetchColumn()==='rb_integration','unsafe database');
check((int)$db->query('SELECT COUNT(*) FROM users')->fetchColumn()===0,'installation must not create accounts');
check($db->query('SELECT code FROM roles ORDER BY code')->fetchAll(PDO::FETCH_COLUMN)===['duty','manager'],'two roles');
reject(fn()=>invoke('login','',['email'=>'absent@example.invalid','password'=>bin2hex(random_bytes(16))]),'401');
foreach (['manager','duty'] as $role) {
    $pw=bin2hex(random_bytes(16)); $email=$role.'@example.invalid';
    rb_call($db,'rb_create_operator',[$email,'CI '.$role,$role,password_hash($pw,PASSWORD_BCRYPT,['cost'=>12])]);
    reject(fn()=>invoke('read',str_repeat('0',64)),'45001');
    reject(fn()=>invoke('login','',['email'=>$email,'password'=>'invalid']),'401');
    $auth=invoke('login','',['email'=>$email,'password'=>$pw]); check($auth['Role']===$role,'authenticated role');
    $tokens[$role]=$auth['Token'];
}
$m=$tokens['manager']; $d=$tokens['duty']; $today=gmdate('Y-m-d'); $due=gmdate('Y-m-d',time()+5*86400);
check(invoke('read',$d)===['Devices'=>[],'Team'=>[],'Stock'=>[],'Orders'=>[]],'empty workshop');
foreach (['receive'=>['part'=>1,'qty'=>1],'tech'=>['name'=>'x','slots'=>2],'part'=>['article'=>'X','name'=>'X','price'=>1,'minimum'=>0],
    'report'=>['from'=>$today,'to'=>$due],'remove'=>['id'=>1],'import'=>['rows'=>[]]] as $action=>$args) {
    $args['role']='manager'; reject(fn()=>invoke($action,$d,$args),'45002');
}
reject(fn()=>invoke('rb_create_operator',$d),'404');
invoke('tech',$m,['name'=>'CI-мастер','slots'=>1]); invoke('part',$m,['article'=>'CI','name'=>'Датчик','price'=>480,'minimum'=>1]);
$s=invoke('read',$d); $tech=$s['Team'][0]['Id']; $part=$s['Stock'][0]['Id']; invoke('receive',$m,['part'=>$part,'qty'=>2]);
$row=['Serial'=>'ci-01','Brand'=>'CI','Model'=>'01','Category'=>'Прибор','Owner'=>'Клиент CI','Branch'=>'Сервис','WarrantyUntil'=>$due];
$id=invoke('save',$d,['id'=>0,'row'=>$row])['Id'];
reject(fn()=>invoke('import',$m,['rows'=>[array_replace($row,['Serial'=>'rollback']),$row]]),'23000');
check(count(invoke('read',$d)['Devices'])===1,'atomic import');
$job=invoke('open',$d,['id'=>$id,'fault'=>'Осмотр','priority'=>'Обычный','due'=>$due,'warranty'=>true])['Id'];
$current=invoke('read',$d); $order=$current['Orders'][0];
check($order['IsOpen'] && $order['CanEditProtocol'] && !$order['Overdue'] && $order['NextStages']===['Диагностика','Отменена'] &&
    (int)$current['Devices'][0]['ActiveOrderId']===(int)$job && $current['Devices'][0]['Condition']==='Принята','intake snapshot from DB');
reject(fn()=>invoke('stage',$d,['id'=>$job,'stage'=>'Выдана','reason'=>'Пропуск стадий']),'45000');
reject(fn()=>invoke('stage',$d,['id'=>$job,'stage'=>'Диагностика','reason'=>'Нет назначения']),'45000');
reject(fn()=>invoke('open',$d,['id'=>$id,'fault'=>'Осмотр','priority'=>'Обычный','due'=>$due,'warranty'=>false]),'23000');
invoke('assign',$d,['id'=>$job,'tech'=>$tech,'day'=>$due]);
$stage=fn($name)=>invoke('stage',$d,['id'=>$job,'stage'=>$name,'reason'=>'Осмотр']); $stage('Диагностика');
reject(fn()=>invoke('stage',$d,['id'=>$job,'stage'=>'В ремонте','reason'=>'Нет диагноза']),'45000');
// A second appliance has no warranty. A refused move may not erase its old assignment.
invoke('import',$m,['rows'=>[array_replace($row,['Serial'=>'ci-02','WarrantyUntil'=>null]),array_replace($row,['Serial'=>'ci-03'])]]);
$devices=invoke('read',$d)['Devices']; $id2=$devices[1]['Id']; invoke('remove',$m,['id'=>$devices[2]['Id']]);
$args=['id'=>$id2,'fault'=>'Ремонт','priority'=>'Срочный','due'=>$due,'warranty'=>false];
reject(fn()=>invoke('open',$d,array_replace($args,['warranty'=>true])),'45000'); $paid=invoke('open',$d,$args)['Id'];
invoke('assign',$d,['id'=>$paid,'tech'=>$tech,'day'=>$today]);
reject(fn()=>invoke('assign',$d,['id'=>$paid,'tech'=>$tech,'day'=>$due]),'45000');
check(invoke('read',$d)['Orders'][1]['Planned']===$today,'failed move rolled back');
invoke('protocol',$d,['id'=>$job,'diagnosis'=>'Датчик','works'=>'Замена','labor'=>1200]); $stage('В ремонте');
reject(fn()=>invoke('consume',$d,['id'=>$job,'part'=>$part,'qty'=>3]),'45000');
invoke('consume',$d,['id'=>$job,'part'=>$part,'qty'=>1]); $stage('Готова'); $stage('Выдана');
$s=invoke('read',$d); $o=$s['Orders'][0]; check((int)$s['Stock'][0]['Stock']===1 && $o['Warranty'] && (float)$o['Materials']===480.0 && (float)$o['Total']===0.0 && $o['TechId']===null && count($o['Parts'])===1 && count($o['History'])>=5,'warranty repair');
check((int)invoke('report',$m,['from'=>$today,'to'=>$due])[0]['Value']===1,'manager report');
check(!$o['IsOpen'] && !$o['CanEditProtocol'] && $o['NextStages']===[] && $s['Devices'][0]['Condition']==='Исправна' &&
    $s['Devices'][0]['ActiveOrderId']===null && $s['Stock'][0]['NeedsRestock'],'closed snapshot and stock threshold');
reject(fn()=>invoke('protocol',$d,['id'=>$job,'diagnosis'=>'Архив','works'=>'','labor'=>0]),'45000');
invoke('protocol',$d,['id'=>$paid,'diagnosis'=>'Датчик','works'=>'Замена','labor'=>1200]);
invoke('consume',$d,['id'=>$paid,'part'=>$part,'qty'=>1]);
foreach (['Диагностика','В ремонте','Готова','Выдана'] as $next) { invoke('stage',$d,['id'=>$paid,'stage'=>$next,'reason'=>'Оформлено']); }
$s=invoke('read',$m); check((float)$s['Orders'][1]['Total']===1680.0 && (int)$s['Stock'][0]['Stock']===0,'paid repair');
$report=array_column(invoke('report',$m,['from'=>$today,'to'=>$due]),'Value','Name');
check((int)$report['Выдано заказов']===2 && (int)$report['Из них по гарантии']===1 &&
    $report['Выручка к получению']===$report['Гарантийные затраты'],'paid and warranty in report');
// Password rotation revokes every old session. Disabling the profile then prevents new logins.
$new=bin2hex(random_bytes(16)); rb_call($db,'rb_reset_operator',['duty@example.invalid',password_hash($new,PASSWORD_BCRYPT,['cost'=>12])]);
reject(fn()=>invoke('read',$d),'45001'); $d=invoke('login','',['email'=>'duty@example.invalid','password'=>$new])['Token'];
invoke('logout',$d); reject(fn()=>invoke('read',$d),'45001');
rb_call($db,'rb_reset_operator',['duty@example.invalid',null]);
reject(fn()=>invoke('login','',['email'=>'duty@example.invalid','password'=>$new]),'401');
$db->exec('UPDATE app_sessions SET expires_at=UTC_TIMESTAMP()-INTERVAL 1 MINUTE'); reject(fn()=>invoke('read',$m),'45001');
echo "OK: empty install; login; both roles; denied calls; atomic import and scheduling; paid/warranty repairs; report; reset, disable, logout and expiration\n";
