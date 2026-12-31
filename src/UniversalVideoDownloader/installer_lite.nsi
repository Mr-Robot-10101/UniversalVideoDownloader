; YouTube Shorts Downloader (Lightweight Native WPF) - NSIS Setup Script
Unicode True

!include "MUI2.nsh"

!define APP_NAME "YouTube Shorts Downloader"
!define APP_EXE "YouTubeShortsDownloader.exe"
!define APP_VERSION "2.0.0"
!define APP_PUBLISHER "YouTube Shorts Downloader"
!define UNINST_REG_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\YouTubeShortsDownloader"
!define APP_REG_KEY "Software\YouTubeShortsDownloader"

Name "${APP_NAME}"
OutFile "..\..\dist\YouTubeShortsDownloader_Setup.exe"
InstallDir "$LOCALAPPDATA\Programs\YouTube Shorts Downloader"
InstallDirRegKey HKCU "${APP_REG_KEY}" "InstallDir"
RequestExecutionLevel user

SetCompressor /SOLID lzma
SetCompressorDictSize 32

!define MUI_ICON "Assets\app_icon.ico"
!define MUI_UNICON "Assets\app_icon.ico"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APP_EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "Launch ${APP_NAME}"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH

!insertmacro MUI_LANGUAGE "English"

Section "Install" SecMain
    SetOutPath "$INSTDIR"

    nsExec::ExecToStack 'taskkill /F /IM "${APP_EXE}"'
    Pop $0

    File /r /x "*.pdb" "bin\Release\net48\*.*"
    File "tools\yt-dlp.exe"
    File "Assets\app_icon.ico"

    WriteUninstaller "$INSTDIR\Uninstall.exe"

    WriteRegStr HKCU "${APP_REG_KEY}" "InstallDir" "$INSTDIR"

    WriteRegStr HKCU "${UNINST_REG_KEY}" "DisplayName" "${APP_NAME}"
    WriteRegStr HKCU "${UNINST_REG_KEY}" "DisplayVersion" "${APP_VERSION}"
    WriteRegStr HKCU "${UNINST_REG_KEY}" "Publisher" "${APP_PUBLISHER}"
    WriteRegStr HKCU "${UNINST_REG_KEY}" "DisplayIcon" "$INSTDIR\${APP_EXE}"
    WriteRegStr HKCU "${UNINST_REG_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegStr HKCU "${UNINST_REG_KEY}" "InstallLocation" "$INSTDIR"
    WriteRegDWORD HKCU "${UNINST_REG_KEY}" "NoModify" 1
    WriteRegDWORD HKCU "${UNINST_REG_KEY}" "NoRepair" 1

    CreateDirectory "$SMPROGRAMS\${APP_NAME}"
    CreateShortcut "$SMPROGRAMS\${APP_NAME}\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\app_icon.ico" 0
    CreateShortcut "$SMPROGRAMS\${APP_NAME}\Uninstall ${APP_NAME}.lnk" "$INSTDIR\Uninstall.exe" "" "$INSTDIR\app_icon.ico" 0

    CreateShortcut "$DESKTOP\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\app_icon.ico" 0
SectionEnd

Section "Uninstall"
    nsExec::ExecToStack 'taskkill /F /IM "${APP_EXE}"'
    Pop $0

    Delete "$DESKTOP\${APP_NAME}.lnk"
    RMDir /r "$SMPROGRAMS\${APP_NAME}"
    RMDir /r "$INSTDIR"

    DeleteRegKey HKCU "${UNINST_REG_KEY}"
    DeleteRegKey HKCU "${APP_REG_KEY}"
SectionEnd
