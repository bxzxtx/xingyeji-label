# -*- coding: utf-8 -*-
# 负向对照 17：验证「检查更新不含随机域名」断言真的会失败。
# 用删行法：把断言整行删掉，确认 VERIFY 报 FAIL；再还原。
import io, subprocess, sys

ROOT = r'E:\dayin\winforms-app'
VER = ROOT + r'\tests\Verify.cs'
UPD = ROOT + r'\UpdateCheck.cs'
BUILD = ROOT + r'\tests\_verify_build.ps1'

ver = io.open(VER, encoding='utf-8').read()
upd = io.open(UPD, encoding='utf-8').read()

# 负向补丁 1：把 VersionUrl 改回随机域名（删行法：替换整行）
old_line = '    public const string VersionUrl = "https://www.xingyeji.com/label4030-version.json";'
bad_line = '    public const string VersionUrl = "https://pub-2e8c89e468db4535898df9ded5545062.r2.dev/xingyeji-label4030-version.json";'
assert old_line in upd, 'anchor VersionUrl missing'
patched = upd.replace(old_line, bad_line, 1)

# 负向补丁 2：删掉「不含 r2.dev」断言行（整行删除，不能只注释）
a_line = '    Check("检查更新/下载不含随机字符 r2.dev 桶域名（降杀软误报，源码级）",\n      updCs.IndexOf("r2.dev") < 0, "no r2.dev in updater");\n'
assert a_line in ver, 'anchor assertion missing'
ver_patched = ver.replace(a_line, '', 1)

io.open(UPD, 'w', encoding='utf-8', newline='').write(patched)
io.open(VER, 'w', encoding='utf-8', newline='').write(ver_patched)
try:
    r = subprocess.run(['powershell', '-ExecutionPolicy', 'Bypass', '-File', BUILD],
                       capture_output=True, timeout=120)
    out = (r.stdout or b'').decode('utf-8', 'replace') + (r.stderr or b'').decode('utf-8', 'replace')
    fails = [ln for ln in out.splitlines() if 'FAIL' in ln]
    print('NEGATIVE17 expect FAIL:')
    for ln in fails[:8]:
        print('  ' + ln.strip())
    print('RESULT:', 'RED (good)' if fails else 'GREEN (BAD - assertion not effective)')
finally:
    io.open(UPD, 'w', encoding='utf-8', newline='').write(upd)
    io.open(VER, 'w', encoding='utf-8', newline='').write(ver)
    print('restored')
