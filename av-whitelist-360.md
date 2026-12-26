# 360 白名单 / 误报申诉提交资料（星野集标签打印）

> 更新：2026-12-26 · 当前版本 2026.12.26.46
> 被误报样本：XingYeJiLabel.exe（Trojan.Win64.SilverFox.ZAX，360 云端启发式误报）

## 渠道一：软件误报反馈页（最快，1~2 个工作日）

入口：http://sampleup.sd.360.cn/index.php

| 字段 | 填写内容 |
|---|---|
| 误报软件 | 上传 `XingYeJiLabel.zip`（126KB，解压出的 exe 也行，≤512M 不加密） |
| 误报截图 | 用 Win7 那张「360 安全大脑 Trojan.Win64.SilverFox.ZAX」照片即可 |
| 手机号码 | （你的手机号）+ 短信验证码 |
| Email | （建议填常用邮箱，结果会发到这里） |
| QQ | （你的 QQ 号，与 QQ 群群主一致） |
| 备注 | 见下方「备注文本」，整段复制粘贴 |

### 备注文本（直接复制）

```
软件《星野集标签打印》误报申诉。

软件信息：
- 官网：https://www.xingyeji.com/label/
- 开源仓库（MIT，全部源码可审查）：https://github.com/bxzxtx/xingyeji-label
- 当前版本：2026.12.26.46
- 被误报文件：XingYeJiLabel.exe，exe MD5 1088f58cabbe3bd22cd546b27a02cd35
- 误报提示：Trojan.Win64.SilverFox.ZAX（下载防护云查杀，压缩包 MD5 f9347f41fdf50704e81ceef0a0824793 为上一版）

功能与行为说明（行为与提示列表一一对应，无隐藏行为）：
1. 40×30mm 热敏标签打印工具，WinForms/.NET 3.5 单文件绿色程序，免安装；
2. 程序行为：本地读写 %APPDATA% 数据文件、本地打印（调用系统打印服务）、
   手动点击「检查更新」时访问一次 https://www.xingyeji.com/label4030-version.json、
   点击官网/申请页链接时用系统默认浏览器打开 URL；
3. 「读取注册表 MachineGuid + RSA 验签 + 写 HKCU」为离线授权注册功能：
   注册码=开发者 RSA 签发、本地验签，注册表仅存注册码与试用起点，无任何上传；
4. 全部源码开源（MIT），任何人可自行构建；历史样本 VirusTotal 69 引擎 65 放行、
   无一家识别出具体病毒家族。
```

## 渠道二：360 软件开放平台（治本，注册账户长期提交）

入口：https://open.soft.360.cn/report.php（注册开发者账户）

需要准备：
1. 软件名称：星野集标签打印；版本号 2026.12.26.46；
2. 官网：https://www.xingyeji.com/label/
3. 下载地址：https://www.xingyeji.com/xingyeji-label4030-win.zip
4. 软件说明：复制上方「备注文本」；
5. 软件截图：程序主界面（三栏：预设库/打印队列/预览）1~2 张、授权注册窗口 1 张；
6. 开发者身份材料（个人开发者一般需身份证照片，企业需营业执照）；
7. 联系邮箱 + QQ。

通过后加入 360 白名单，全线产品放行，以后每次更新可直接在平台提交新版本检测。

## 渠道三：备用（同批提交）

- 360 邮箱咨询：opensoft@360.cn（附上备注文本 + 截图 + zip 附件）
- 火绒：https://bbs.huorong.cn/ 误报申诉板块（火绒报毒率历来低，主要防以后）
- 腾讯电脑管家：https://bbs.guanjia.qq.com/ 误报反馈

## 提交后跟踪

- 结果会发到提交时填写的邮箱，1~2 个工作日；
- 在 360 客户端内已提交的「反馈误报」与本页提交互为补充，都可保留；
- 新哈希 2026.12.26.46（exe MD5 1088f58cabbe3bd22cd546b27a02cd35 / zip SHA256
  86b450b7b53959a5feae03f22a6dd9986a9dcc6c8a8a37d4f92ca900a92be6cd）如再次被标，
  把本次提交记录的截图留档，平台认证通过后即一劳永逸。
