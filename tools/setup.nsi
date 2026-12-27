; 星野集标签打印 — 标准 Windows 安装包（NSIS 3.x，Win7 SP1 兼容，可选择安装位置）
; 由 tools/build_variants.py 调用编译，载荷来自 dist-multi/（非单文件版）
!include "MUI2.nsh"

!ifndef APP_VERSION
  !define APP_VERSION "2026.12.27.48"
!endif
!ifndef ROOT
  !define ROOT ".."
!endif
!define APP_NAME "星野集标签打印"
!define APP_DIR "XingYeJiLabel"   ; 安装目录用英文：部分用户反馈中文路径不习惯/不兼容
!define APP_EXE "XingYeJiLabel.exe"
!define UNINST_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\XingYeJiLabel"

Name "${APP_NAME} ${APP_VERSION}"
OutFile "${ROOT}\XingYeJiLabel-Setup.exe"
InstallDir "$PROGRAMFILES\${APP_DIR}"
InstallDirRegKey HKLM "${UNINST_KEY}" "InstallLocation"
RequestExecutionLevel admin
ShowInstDetails show
ShowUninstDetails show
SetCompressor /SOLID lzma

VIProductVersion "${APP_VERSION}"
VIAddVersionKey "ProductName" "${APP_NAME}"
VIAddVersionKey "FileVersion" "${APP_VERSION}"
VIAddVersionKey "ProductVersion" "${APP_VERSION}"
VIAddVersionKey "FileDescription" "${APP_NAME} 安装程序"
VIAddVersionKey "LegalCopyright" "星野集"

!define MUI_ABORTWARNING
!define MUI_ICON "${ROOT}\app.ico"
!define MUI_UNICON "${ROOT}\app.ico"
!define MUI_DIRECTORYPAGE_TEXT_TOP "请选择 ${APP_NAME} 的安装位置（默认 $PROGRAMFILES\${APP_NAME}），可点「浏览」修改："

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APP_EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "立即运行 ${APP_NAME}"
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "SimpChinese"

Section "安装 ${APP_NAME}" SecMain
  SetOutPath "$INSTDIR"
  File "/oname=${APP_EXE}" "${ROOT}\dist-multi\${APP_EXE}"
  File "${ROOT}\dist-multi\XingYeJiLabel.Shared.dll"
  File "${ROOT}\dist-multi\XingYeJiLabel.exe.config"
  File "${ROOT}\dist-multi\app.ico"
  File "/oname=使用说明.txt" "${ROOT}\dist-multi\使用说明.txt"
  SetOutPath "$INSTDIR\fonts"
  File "${ROOT}\dist-multi\fonts\MaShanZheng-Regular.ttf"
  File "${ROOT}\dist-multi\fonts\OFL-MaShanZheng.txt"
  SetOutPath "$INSTDIR"

  WriteRegStr HKLM "${UNINST_KEY}" "DisplayName" "${APP_NAME} ${APP_VERSION}"
  WriteRegStr HKLM "${UNINST_KEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKLM "${UNINST_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${UNINST_KEY}" "DisplayIcon" "$INSTDIR\${APP_EXE},0"
  WriteRegStr HKLM "${UNINST_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKLM "${UNINST_KEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINST_KEY}" "NoRepair" 1
  WriteUninstaller "$INSTDIR\Uninstall.exe"

  CreateDirectory "$SMPROGRAMS\${APP_NAME}"
  CreateShortCut "$SMPROGRAMS\${APP_NAME}\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0
  CreateShortCut "$SMPROGRAMS\${APP_NAME}\卸载 ${APP_NAME}.lnk" "$INSTDIR\Uninstall.exe"
  CreateShortCut "$DESKTOP\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0
SectionEnd

Section "Uninstall"
  Delete "$DESKTOP\${APP_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\${APP_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\卸载 ${APP_NAME}.lnk"
  RMDir "$SMPROGRAMS\${APP_NAME}"
  Delete "$INSTDIR\${APP_EXE}"
  Delete "$INSTDIR\XingYeJiLabel.Shared.dll"
  Delete "$INSTDIR\XingYeJiLabel.exe.config"
  Delete "$INSTDIR\app.ico"
  Delete "$INSTDIR\使用说明.txt"
  Delete "$INSTDIR\fonts\MaShanZheng-Regular.ttf"
  Delete "$INSTDIR\fonts\OFL-MaShanZheng.txt"
  RMDir "$INSTDIR\fonts"
  Delete "$INSTDIR\Uninstall.exe"
  DeleteRegKey HKLM "${UNINST_KEY}"
  ; 保留 $INSTDIR 内可能存在的 XingYeJiLabel-data.json 用户数据，绝不静默删除
  RMDir "$INSTDIR"
SectionEnd
