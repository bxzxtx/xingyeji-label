# 星野集标签打印 (XingYeJi Label)

Windows 绿色单文件标签打印工具，面向烘焙 / 餐饮场景的食品保质期标签打印。免安装、无运行时依赖，下载解压即用。

- 官网与下载：<https://www.xingyeji.com/label/>
- 运行环境：Windows 7 SP1 及以上（.NET Framework 3.5 / 4.0）
- 单文件 exe，数据保存在本地 JSON，不联网上传任何数据

## 主要功能

- 食品保质期标签设计与打印（生产日期 / 开封日期 / 保质期自动计算）
- 内置常见食品保质期预设（面包、酱料、乳品、半成品等），可自定义扩展
- 轮盘式数字 / 下拉选择控件，触屏和鼠标都好用
- 批量打印与打印队列管理

## 构建

无需 Visual Studio，只需 Windows 自带的 .NET 编译器（csc.exe，随 .NET Framework 3.5/4.0 提供）：

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

产物为根目录下的 `XingYeJiLabel.exe`。

## 测试

仓库带有一套源码级断言（Verify）+ 运行时冒烟测试（Smoke）+ 20 个负向对照脚本（每个断言都有"旧行为副本"证明它真的会失败，而不是永远成立的摆设）：

```powershell
# 源码级断言 + 编译验证
powershell -ExecutionPolicy Bypass -File tests/_verify_build.ps1

# 运行时冒烟
powershell -ExecutionPolicy Bypass -File tests/smoke_dll.ps1
```

## 代码签名

`sign.ps1` 提供 Authenticode 签名（PFX 文件或证书库 thumbprint 两种模式，兼容 Certum SimplySign 云签）；在运行 `build.ps1` 前设置 `XINGYEJI_SIGN_THUMBPRINT`（或 `XINGYEJI_SIGN_PFX` + `XINGYEJI_SIGN_PFX_PASS`）环境变量即可在编译后自动签名。

## 关于杀毒软件误报

本程序**不包含任何恶意代码**。第三方多引擎扫描（VirusTotal，2026-12）中 69 家引擎 65 家放行，无一家识别出已知恶意家族，其余 4 家均为机器学习启发式的低置信度"异常"评分。

部分国产杀软对「未签名 + 单文件」的exe会给出激进判定。如果你遇到报毒：

1. 请先核对下载页公布的 SHA256，确认拿到的是官方包；
2. 可将 exe 提交杀软官方误报平台（如 360：open.soft.360.cn）；
3. 也可自行从源码构建——本项目全部源码就在这个仓库里，构建过程只用 Windows 自带编译器，无需信任任何二进制。

## 许可证

[MIT](LICENSE) —— 本软件免费提供，任何人可自由使用、修改、分发。
