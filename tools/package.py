"""Assemble public release files. Never recurse into database/ or server/ (hosting secrets)."""
import hashlib
from pathlib import Path
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

ROOT = Path(__file__).resolve().parents[1]
DIRECTORIES = ['desktop','tests','tools','samples','docs']
EXTENSIONS = {'.csproj','.cs','.xaml','.ico','.manifest','.ps1','.py','.txt','.csv','.md','.pdf','.drawio','.png','.puml'}
SERVER_FILES = ['release/RemBuro-MySQL8.sql','database/README.md','database/schema.sql','database/procedures.sql','database/verify.sql',
                'server/public/index.php','server/private/database.php','server/private/gateway.php','server/private/create-user.php',
                'server/private/config.example.php','docs/diagrams/er.png','docs/diagrams/er.puml']


def archive(target, names, prefix=''):
    with ZipFile(target,'w') as out:
        for name in sorted(set(names)):
            info = ZipInfo(prefix + name); info.external_attr = 0o644 << 16
            out.writestr(info,(ROOT/name).read_bytes(),compress_type=ZIP_DEFLATED,compresslevel=9)


def main():
    release=ROOT/'release'; exe=release/'RemBuro.exe'; sql=release/'RemBuro-MySQL8.sql'
    if not exe.is_file(): raise SystemExit('Build the Windows EXE first')
    sql.write_bytes(b''.join((ROOT/'database'/f).read_bytes() for f in ['schema.sql','procedures.sql']))
    server=release/'RemBuro-Server.zip'; archive(server,SERVER_FILES)
    files=['RemBuro.sln','README.md','.gitignore','.github/workflows/desktop.yml','.github/workflows/database.yml','tests/gateway.php',*SERVER_FILES]
    for folder in DIRECTORIES:
        for p in (ROOT/folder).rglob('*'):
            if p.is_file() and p.suffix.lower() in EXTENSIONS and not any(s.lower() in {'bin','obj','__pycache__','.vs','.venv'} for s in p.relative_to(ROOT).parts):
                files.append(p.relative_to(ROOT).as_posix())
    source=release/'RemBuro-Solution.zip'; archive(source,files,'RemBuro/')
    targets=[exe,server,sql,source,ROOT/'docs/RemBuro-Desktop.pdf']
    (release/'SHA256SUMS').write_bytes(''.join(hashlib.sha256(p.read_bytes()).hexdigest()+'  '+p.relative_to(ROOT).as_posix()+'\n' for p in targets).encode('ascii'))

if __name__=='__main__': main()
