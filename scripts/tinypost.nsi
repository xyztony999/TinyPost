; TinyPost Windows installer (NSIS 3, per-user install, no admin required)
; Passed by scripts/package-release.py:
;   /DVERSION=0.2.0 /DSOURCE_DIR=<win-x64 publish dir> /DOUTFILE=<setup exe> /DICON=<ico>

Unicode true
!include "MUI2.nsh"

!ifndef VERSION
  !define VERSION "0.0.0"
!endif
!ifndef SOURCE_DIR
  !error "SOURCE_DIR is required"
!endif
!ifndef OUTFILE
  !define OUTFILE "TinyPost-${VERSION}-win-x64-setup.exe"
!endif

Name "TinyPost"
Caption "TinyPost ${VERSION} Setup"
OutFile "${OUTFILE}"
InstallDir "$LOCALAPPDATA\Programs\TinyPost"
InstallDirRegKey HKCU "Software\TinyPost" "InstallDir"
RequestExecutionLevel user
SetCompressor /SOLID lzma

!ifdef ICON
  Icon "${ICON}"
  UninstallIcon "${ICON}"
!endif

!define MUI_ABORTWARNING
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\TinyPost.WinUI.exe"
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "SimpChinese"

Section "TinyPost" SecMain
  SectionIn RO
  SetShellVarContext current
  SetOutPath "$INSTDIR"
  File /r "${SOURCE_DIR}\*.*"
  WriteUninstaller "$INSTDIR\uninstall.exe"

  CreateDirectory "$SMPROGRAMS\TinyPost"
  CreateShortCut "$SMPROGRAMS\TinyPost\TinyPost.lnk" "$INSTDIR\TinyPost.WinUI.exe"
  CreateShortCut "$SMPROGRAMS\TinyPost\Uninstall TinyPost.lnk" "$INSTDIR\uninstall.exe"
  CreateShortCut "$DESKTOP\TinyPost.lnk" "$INSTDIR\TinyPost.WinUI.exe"

  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\TinyPost" "DisplayName" "TinyPost"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\TinyPost" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\TinyPost" "Publisher" "TinyPost"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\TinyPost" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\TinyPost" "DisplayIcon" "$INSTDIR\TinyPost.WinUI.exe"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\TinyPost" "UninstallString" '"$INSTDIR\uninstall.exe"'
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\TinyPost" "NoModify" 1
  WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\TinyPost" "NoRepair" 1
  WriteRegStr HKCU "Software\TinyPost" "InstallDir" "$INSTDIR"
SectionEnd

Section "Uninstall"
  SetShellVarContext current
  Delete "$DESKTOP\TinyPost.lnk"
  Delete "$SMPROGRAMS\TinyPost\TinyPost.lnk"
  Delete "$SMPROGRAMS\TinyPost\Uninstall TinyPost.lnk"
  RMDir "$SMPROGRAMS\TinyPost"
  RMDir /r "$INSTDIR"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\TinyPost"
  DeleteRegKey HKCU "Software\TinyPost"
SectionEnd
