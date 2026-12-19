from pathlib import Path
import subprocess

root = Path(r'E:\dayin\winforms-app')
engine = root / 'Engine.cs'
model = root / 'Model.cs'
original_engine = engine.read_text(encoding='utf-8')
original_model = model.read_text(encoding='utf-8')


def run_verify(tag):
    proc = subprocess.run(
        ['powershell', '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File',
         str(root / 'tests' / '_verify_build.ps1')],
        capture_output=True, text=True, encoding='utf-8', errors='replace')
    out = (proc.stdout or '') + (proc.stderr or '')
    lines = [l.strip() for l in out.splitlines() if 'FAIL' in l or 'VERIFY' in l]
    print('--- ' + tag + ' ---')
    for line in lines:
        # 控制台中文为 GBK，这里只看英文标记与数字
        print(line.encode('ascii', 'replace').decode('ascii'))
    print('RETURNCODE', proc.returncode)


try:
    # 负向 1：预览不加当前编辑标签（回退到旧行为：只有队列）
    old1 = 'if (current != null && current.elements.Count > 0) jobs.Add(current.Clone());'
    assert old1 in original_engine
    engine.write_text(original_engine.replace(old1, '// NEGATIVE: current label omitted', 1), encoding='utf-8')
    run_verify('negative: preview ignores current label')
    engine.write_text(original_engine, encoding='utf-8')

    # 负向 2：尺寸协调函数失效（回到标签可以超出纸面）
    old2 = '      if (paperW <= 0 || paperH <= 0) return false;'
    assert old2 in original_model
    model.write_text(original_model.replace(old2, '      return false; // NEGATIVE: no fit to paper', 1), encoding='utf-8')
    run_verify('negative: no label/paper fit')
    model.write_text(original_model, encoding='utf-8')
finally:
    engine.write_text(original_engine, encoding='utf-8')
    model.write_text(original_model, encoding='utf-8')
    print('Engine.cs / Model.cs restored')
