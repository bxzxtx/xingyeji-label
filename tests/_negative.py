import io, subprocess, sys, pathlib
root = pathlib.Path(r'E:\dayin\winforms-app')
engine = root / 'Model.cs'
orig = engine.read_text(encoding='utf-8')

# 负向对照：把 LabelJob.Cols 的分母故意改回“不减边距”的错误算法，
# 让 A4+40x30 拼版列数变化，验证 Verify 断言会变红。
needle = 'int c = (int)Math.Floor((paperW - marginLeft + g + 0.001) / (labelW + g));'
bad = 'int c = (int)Math.Floor((paperW + g + 0.001) / (labelW + g));'
assert needle in orig, 'needle not found'
engine.write_text(orig.replace(needle, bad, 1), encoding='utf-8')

ps = r'''& 'E:\dayin\winforms-app\tests\_verify_build.ps1' 2>&1 | Out-String | Write-Output'''
try:
    r = subprocess.run(['powershell', '-NoProfile', '-Command', ps],
                       capture_output=True, text=True, encoding='utf-8', errors='replace')
    out = r.stdout or ''
    print('RETURNCODE', r.returncode)
    for line in out.splitlines():
        if 'FAIL' in line or '拼版' in line or 'VERIFY' in line or 'aspect' in line.lower():
            print(line)
finally:
    engine.write_text(orig, encoding='utf-8')
    print('RESTORED', engine.read_text(encoding='utf-8') == orig)
