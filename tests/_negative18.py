# -*- coding: utf-8 -*-
# 负向对照 18：验证「卡片字号调小」断言真的会失败。
# 把字号改回旧值（8f→9f、7.5f→8.5f），确认断言变红，再还原。
import io, subprocess

ROOT = r'E:\dayin\winforms-app'
LOGIC = ROOT + r'\MainForm.Logic.cs'
BUILD = ROOT + r'\tests\_verify_build.ps1'

src = io.open(LOGIC, encoding='utf-8').read()
old = '      using (Font fHead = new Font("Microsoft YaHei", 8f, FontStyle.Bold))\n      using (Font fInfo = new Font("Microsoft YaHei", 7.5f))'
bad = '      using (Font fHead = new Font("Microsoft YaHei", 9f, FontStyle.Bold))\n      using (Font fInfo = new Font("Microsoft YaHei", 8.5f))'
assert old in src, 'anchor missing'
patched = src.replace(old, bad, 1)

io.open(LOGIC, 'w', encoding='utf-8', newline='').write(patched)
try:
    r = subprocess.run(['powershell', '-ExecutionPolicy', 'Bypass', '-File', BUILD],
                       capture_output=True, timeout=120)
    out = (r.stdout or b'').decode('utf-8', 'replace') + (r.stderr or b'').decode('utf-8', 'replace')
    fails = [ln for ln in out.splitlines() if 'FAIL' in ln]
    print('NEGATIVE18 expect FAIL:')
    for ln in fails[:6]:
        print('  ' + ln.strip())
    print('RESULT:', 'RED (good)' if fails else 'GREEN (BAD)')
finally:
    io.open(LOGIC, 'w', encoding='utf-8', newline='').write(src)
    print('restored')
