from pathlib import Path
import subprocess

root = Path(r'E:\dayin\winforms-app')
engine = root / 'Engine.cs'
printsvc = root / 'PrintService.cs'
main = root / 'MainForm.cs'
files = {p: p.read_text(encoding='utf-8') for p in (engine, printsvc, main)}


def run_verify(tag):
    proc = subprocess.run(
        ['powershell', '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File',
         str(root / 'tests' / '_verify_build.ps1')],
        capture_output=True, text=True, encoding='utf-8', errors='replace')
    out = (proc.stdout or '') + (proc.stderr or '')
    print('--- ' + tag + ' ---')
    for line in out.splitlines():
        if 'FAIL' in line or 'VERIFY' in line:
            print(line.strip().encode('ascii', 'replace').decode('ascii'))
    print('RETURNCODE', proc.returncode)


def restore():
    for p, text in files.items():
        p.write_text(text, encoding='utf-8')


try:
    # 负向 1：打印页去掉 PageUnit=Pixel（回到默认 Display => 放大 3.6 倍）
    old1 = 'e.Graphics.PageUnit = GraphicsUnit.Pixel;'
    assert old1 in files[printsvc]
    printsvc.write_text(files[printsvc].replace(old1, '// NEGATIVE: no PageUnit', 1), encoding='utf-8')
    run_verify('negative: missing PageUnit=Pixel')
    restore()

    # 负向 2：顶部工具条没放打印机下拉
    old2 = 'bar.Items.Add(new ToolStripControlHost(cmbPrinter));'
    assert old2 in files[main]
    main.write_text(files[main].replace(old2, '// NEGATIVE: no top printer', 1), encoding='utf-8')
    run_verify('negative: printer not on top toolbar')
    restore()

    # 负向 3：恢复默认又调 ReadLayoutUI 覆盖
    old3 = 'd.layout.Reset(); BindLayout(); RefreshPreview(); Save();'
    assert old3 in files[main]
    main.write_text(files[main].replace(old3,
        'd.layout.Reset(); ReadLayoutUI(); BindLayout(); RefreshPreview(); Save();', 1),
        encoding='utf-8')
    run_verify('negative: reset overwritten by ReadLayoutUI')
    restore()

    # 负向 4：队列 +/− 按钮移除
    old4 = 'Name = "Plus"'
    assert old4 in files[main]
    main.write_text(files[main].replace(old4, 'Name = "PlusNEG"', 1), encoding='utf-8')
    run_verify('negative: no plus button')
    restore()
finally:
    restore()
    print('All files restored')
