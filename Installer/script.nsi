# INCLUDES
!include MUI2.nsh ;Modern interface
!include LogicLib.nsh ;nsDialogs
!include "DotNet.nsh"

# INIT
Name "OnTopReplicaPlusPlus"
InstallDir "$LOCALAPPDATA\OnTopReplicaPlusPlus"
OutFile "OnTopReplicaPlusPlus-Setup.exe"
RequestExecutionLevel user

# REFS
!define REG_UNINSTALL "Software\Microsoft\Windows\CurrentVersion\Uninstall\OnTopReplicaPlusPlus"
!define START_LINK_DIR "$STARTMENU\Programs\OnTopReplicaPlusPlus"
!define START_LINK_RUN "$STARTMENU\Programs\OnTopReplicaPlusPlus\OnTopReplicaPlusPlus.lnk"
!define START_LINK_UNINSTALLER "$STARTMENU\Programs\OnTopReplicaPlusPlus\Uninstall OnTopReplicaPlusPlus.lnk"
!define UNINSTALLER_NAME "OnTopReplicaPlusPlus-Uninstall.exe"
!define WEBSITE_LINK "https://github.com/sinmentis/OnTopReplicaPlusPlus"

# GRAPHICS
!define MUI_ICON "..\OriginalAssets\new-flat-icon.ico"
!define MUI_UNICON "..\OriginalAssets\new-flat-icon.ico"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_RIGHT
!define MUI_HEADERIMAGE_BITMAP "header.bmp"
!define MUI_HEADERIMAGE_UNBITMAP "header.bmp"
#!define MUI_WELCOMEFINISHPAGE_BITMAP "banner.bmp"
#!define MUI_UNWELCOMEFINISHPAGE_BITMAP "banner.bmp"

# TEXT AND SETTINGS
!define MUI_PAGE_HEADER_TEXT "OnTopReplicaPlusPlus"

!define MUI_FINISHPAGE_RUN "$INSTDIR\OnTopReplicaPlusPlus.exe"
;!define MUI_FINISHPAGE_RUN_TEXT "Run OnTopReplicaPlusPlus now."

;Do not skip to finish automatially
!define MUI_FINISHPAGE_NOAUTOCLOSE
!define MUI_UNFINISHPAGE_NOAUTOCLOSE

# PAGE DEFINITIONS
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

# LANGUAGES
!insertmacro MUI_LANGUAGE "English"

# INITIALIZATION AND ERROR CHECKING
Function .onInit
  ${HasDotNet4} $R0
  ${If} $R0 == 1
	;noop
  ${Else}
	MessageBox MB_OKCANCEL|MB_ICONEXCLAMATION "Microsoft .NET Framework 4.0 appears not to be installed.$\n$\nOnTopReplicaPlusPlus requires .NET 4.0 to run: please install it before running the installer.$\n$\nDo you wish to proceed anyway?" IDOK proceedAnyway
		Abort ".NET 4.0 required to install"
	proceedAnyway:
  ${EndIf}
FunctionEnd

# CALLBACKS
Function RegisterApplication
	;Register uninstaller into Add/Remove panel (for local user only)
	WriteRegStr HKCU "${REG_UNINSTALL}" "DisplayName" "OnTopReplicaPlusPlus"
	WriteRegStr HKCU "${REG_UNINSTALL}" "DisplayIcon" "$\"$INSTDIR\OnTopReplicaPlusPlus.exe$\""
	WriteRegStr HKCU "${REG_UNINSTALL}" "Publisher" "Lorenz Cuno Klopfenstein"
	WriteRegStr HKCU "${REG_UNINSTALL}" "DisplayVersion" "3.5"
	WriteRegDWord HKCU "${REG_UNINSTALL}" "EstimatedSize" 992 ;KB
	WriteRegStr HKCU "${REG_UNINSTALL}" "HelpLink" "${WEBSITE_LINK}"
	WriteRegStr HKCU "${REG_UNINSTALL}" "URLInfoAbout" "${WEBSITE_LINK}"
	WriteRegStr HKCU "${REG_UNINSTALL}" "InstallLocation" "$\"$INSTDIR$\""
	WriteRegStr HKCU "${REG_UNINSTALL}" "InstallSource" "$\"$EXEDIR$\""
	WriteRegDWord HKCU "${REG_UNINSTALL}" "NoModify" 1
	WriteRegDWord HKCU "${REG_UNINSTALL}" "NoRepair" 1
	WriteRegStr HKCU "${REG_UNINSTALL}" "UninstallString" "$\"$INSTDIR\${UNINSTALLER_NAME}$\""
	WriteRegStr HKCU "${REG_UNINSTALL}" "Comments" "Uninstalls OnTopReplicaPlusPlus."

	;Links
	SetShellVarContext current
	CreateDirectory "${START_LINK_DIR}"
	CreateShortCut "${START_LINK_RUN}" "$INSTDIR\OnTopReplicaPlusPlus.exe"
	CreateShortCut "${START_LINK_UNINSTALLER}" "$INSTDIR\${UNINSTALLER_NAME}"

	;Fix link with AppID
	ExecWait '"$INSTDIR\PostInstaller.exe" "${START_LINK_RUN}" "OnTopReplicaPlusPlus.MainForm"' $0
	DetailPrint "Post installation shortcut fix (returned $0)."
FunctionEnd

Function un.DeregisterApplication
	;Deregister uninstaller from Add/Remove panel
	DeleteRegKey HKCU "${REG_UNINSTALL}"

	;Start menu links
	SetShellVarContext current
	RMDir /r "${START_LINK_DIR}"
FunctionEnd

# INSTALL SECTIONS
Section "!OnTopReplicaPlusPlus" OnTopReplicaPlusPlus
	SectionIn RO

	SetOutPath $INSTDIR
	SetOverwrite on

	;Ensure that old VistaControls.dll is removed
	Delete "$INSTDIR\VistaControls.dll"

	;Main installation
	File "..\src\OnTopReplicaPlusPlus\bin\Release\OnTopReplicaPlusPlus.exe"
	File "..\src\OnTopReplicaPlusPlus\bin\Release\OnTopReplicaPlusPlus.exe.config"
	File "..\src\OnTopReplicaPlusPlus\bin\Release\WindowsFormsAero.dll"

	;Text stuff
	File "..\src\OnTopReplicaPlusPlus\bin\Release\CREDITS.txt"
	File "..\src\OnTopReplicaPlusPlus\bin\Release\LICENSE.txt"

	;Post installer
	File "..\src\PostInstaller\bin\Release\PostInstaller.exe"
	File "..\src\PostInstaller\bin\Release\PostInstaller.exe.config"

	;Install localization files
	SetOutPath "$INSTDIR\it"
	File "..\src\OnTopReplicaPlusPlus\bin\Release\it\OnTopReplicaPlusPlus.resources.dll"
	SetOutPath "$INSTDIR\cs"
	File "..\src\OnTopReplicaPlusPlus\bin\Release\cs\OnTopReplicaPlusPlus.resources.dll"
	SetOutPath "$INSTDIR\da"
	File "..\src\OnTopReplicaPlusPlus\bin\Release\da\OnTopReplicaPlusPlus.resources.dll"
	SetOutPath "$INSTDIR\de"
	File "..\src\OnTopReplicaPlusPlus\bin\Release\de\OnTopReplicaPlusPlus.resources.dll"
	SetOutPath "$INSTDIR\es"
	File "..\src\OnTopReplicaPlusPlus\bin\Release\es\OnTopReplicaPlusPlus.resources.dll"
	SetOutPath "$INSTDIR\pl"
	File "..\src\OnTopReplicaPlusPlus\bin\Release\pl\OnTopReplicaPlusPlus.resources.dll"
	SetOutPath "$INSTDIR\pt-BR"
	File "..\src\OnTopReplicaPlusPlus\bin\Release\pt-BR\OnTopReplicaPlusPlus.resources.dll"

	;Uninstaller
	WriteUninstaller "$INSTDIR\${UNINSTALLER_NAME}"
	Call RegisterApplication
SectionEnd

Section "Uninstall"
	;Remove whole directory (settings.json and logs live here too)
	RMDir /r "$INSTDIR"

	;Remove local AppData folder (settings and logs), in case it differs from INSTDIR
	RMDir /r "$LOCALAPPDATA\OnTopReplicaPlusPlus"

	;Remove uninstaller
	Call un.DeregisterApplication
SectionEnd
