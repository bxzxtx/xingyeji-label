from pathlib import Path
import subprocess

root = Path(r'E:\dayin\winforms-app')
model = root / 'Model.cs'
main = root / 'MainForm.cs'
orig_model = model.read_text(encoding='utf-8')
orig_main = main.read_text(encoding='utf-8')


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


try:
    # 负向 1：保质期天数解析失效（回到 int.TryParse("7 天") 失败 = 0 天）
    old1 = ('    public static int ParseShelfDays(string text)\n'
            '    {\n'
            '      if (string.IsNullOrEmpty(text)) return 0;')
    assert old1 in orig_model
    model.write_text(orig_model.replace(old1,
        '    public static int ParseShelfDays(string text)\n    {\n      return 0; // NEGATIVE', 1),
        encoding='utf-8')
    run_verify('negative: shelf days always 0')
    model.write_text(orig_model, encoding='utf-8')

    # 负向 2：某一处下拉退回普通 ComboBox（滚轮又会改参数）
    assert 'new WheelCombo' in orig_main
    main.write_text(orig_main.replace('new WheelCombo', 'new ComboBox', 1), encoding='utf-8')
    run_verify('negative: plain ComboBox left in layout page')
    main.write_text(orig_main, encoding='utf-8')

    # 负向 3：排版表退回单列
    assert 'Table2(12)' in orig_main
    main.write_text(orig_main.replace('Table2(12)', 'Table(12)', 1), encoding='utf-8')
    run_verify('negative: layout table back to single column')
    main.write_text(orig_main, encoding='utf-8')
finally:
    model.write_text(orig_model, encoding='utf-8')
    main.write_text(orig_main, encoding='utf-8')
    print('Model.cs / MainForm.cs restored')
