"""Create a source-only handoff of the VS solution; the Windows EXE stays separate."""
import hashlib
from pathlib import Path
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

ROOT = Path(__file__).resolve().parents[1]
DIRECTORIES = ['desktop', 'tests', 'tools', 'samples', 'docs']
EXTENSIONS = {'.csproj', '.cs', '.xaml', '.ico', '.manifest', '.ps1', '.py', '.txt', '.csv',
              '.md', '.pdf', '.drawio', '.png', '.puml', '.yml'}


def main():
    release = ROOT / 'release'
    exe = release / 'RemBuro.exe'
    if not exe.is_file():
        raise SystemExit('Build the Release EXE with tools/build.ps1 before packaging.')
    files = [ROOT / name for name in ['RemBuro.sln', 'README.md', '.gitignore', '.github/workflows/desktop.yml']]
    for folder in DIRECTORIES:
        for path in (ROOT / folder).rglob('*'):
            if path.is_file() and path.suffix.lower() in EXTENSIONS and not any(
                    part.lower() in {'bin', 'obj', '__pycache__', '.vs', '.venv'} for part in path.relative_to(ROOT).parts):
                files.append(path)
    archive = release / 'RemBuro-Solution.zip'
    with ZipFile(archive, 'w') as out:
        for path in sorted(files):
            entry = ZipInfo('RemBuro/' + path.relative_to(ROOT).as_posix())
            entry.external_attr = 0o644 << 16
            out.writestr(entry, path.read_bytes(), compress_type=ZIP_DEFLATED, compresslevel=9)
    with (release / 'SHA256SUMS').open('w', encoding='ascii', newline='\n') as sums:
        for path in [exe, archive, ROOT / 'docs/RemBuro-Desktop.pdf']:
            sums.write(hashlib.sha256(path.read_bytes()).hexdigest() + '  ' + path.relative_to(ROOT).as_posix() + '\n')
    print(f'{archive.name}: {len(files)} source/documentation files; EXE published separately.')


if __name__ == '__main__':
    main()
