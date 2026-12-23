# -*- coding: utf-8 -*-
# 反射 System.Windows.Forms 接口，拿 RepositionEditingControlOnValueChange 真实参数顺序
import subprocess, sys

ps = r'''
Add-Type -AssemblyName System.Windows.Forms
$t = [System.Windows.Forms.IDataGridViewEditingControl]
$t.GetMethods() | ForEach-Object { Write-Output $_.ToString() }
'''
p = subprocess.Popen(['powershell', '-NoProfile', '-Command', ps],
                     stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
out = p.communicate()[0].decode('gbk', errors='replace')
sys.stdout.buffer.write(out.encode('utf-8'))
