# -*- coding: utf-8 -*-
# 负向对照 19：验证「按钮 30px + 全部 8.5pt」断言真的会失败。
# 把按钮高度/字体改回旧值（30→26、8.5f→9f），确认断言变红，再还原。
import io, subprocess

ROOT = r'E:\dayin\winforms-app'
LOGIC = ROOT + r'\MainForm.Logic.cs'
BUILD = ROOT + r'\tests\_verify_build.ps1'

src = io.open(LOGIC, encoding='utf-8').read()
patched = src.replace('Height = 30,', 'Height = 26,')
patched = patched.replace('Font = new Font("Microsoft YaHei", ChipFontSize(text))', 'Font = new Font("Microsoft YaHei", 9f)')
assert patched != src, 'no change made'

io.open(LOGIC, 'w', encoding='utf-8', newline='').write(patched)
try:
    r = subprocess.run(['powershell', '-ExecutionPolicy', 'Bypass', '-File', BUILD],
                       capture_output=True, timeout=120)
    out = (r.stdout or b'').decode('utf-8', 'replace') + (r.stderr or b'').decode('utf-8', 'replace')
    fails = [ln for ln in out.splitlines() if 'FAIL' in ln]
    print('NEGATIVE19 expect FAIL:')
    for ln in fails[:6]:
        print('  ' + ln.strip())
    print('RESULT:', 'RED (good)' if fails else 'GREEN (BAD)')
finally:
    io.open(LOGIC, 'w', encoding='utf-8', newline='').write(src)
    print('restored')
