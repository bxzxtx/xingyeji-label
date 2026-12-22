# -*- coding: utf-8 -*-
# Repack XingYeJiLabel.zip with the freshly built exe; verify md5 parity; report zip SHA256.
import zipfile, hashlib, os, sys

exe = r'E:\dayin\winforms-app\XingYeJiLabel.exe'
zip_path = r'E:\dayin\winforms-app\XingYeJiLabel.zip'

disk_md5 = hashlib.md5(open(exe, 'rb').read()).hexdigest()

tmp = zip_path + '.tmp'
with zipfile.ZipFile(tmp, 'w', zipfile.ZIP_DEFLATED) as z:
    z.write(exe, 'XingYeJiLabel.exe')
os.replace(tmp, zip_path)

with zipfile.ZipFile(zip_path) as z:
    names = z.namelist()
    inner = z.read('XingYeJiLabel.exe')
    bad = z.testzip()

zip_md5 = hashlib.md5(inner).hexdigest()
zip_sha256 = hashlib.sha256(open(zip_path, 'rb').read()).hexdigest()

print('ZIP-ENTRIES   :', names)
print('ZIP-TESTZIP   :', 'OK' if bad is None else 'CORRUPT: %s' % bad)
print('EXE-DISK-MD5  :', disk_md5)
print('EXE-ZIP-MD5   :', zip_md5)
print('MD5-MATCH     :', disk_md5 == zip_md5)
print('ZIP-SHA256    :', zip_sha256)
print('ZIP-SIZE      :', os.path.getsize(zip_path), 'bytes')
if not (disk_md5 == zip_md5 and bad is None and names == ['XingYeJiLabel.exe']):
    sys.exit('REPACK FAILED')
print('REPACK OK')
