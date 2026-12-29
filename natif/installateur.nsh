; Installateur de Zapcut natif : une vidéo d'exemples de montage en haut, une seule bande en bas.
; La vidéo, l'image fixe et les boutons viennent de : Zapcut.exe --vitrine=natif/installateur
!define MUI_BGCOLOR "FFFFFF"
!define MUI_TEXTCOLOR "0C2A2E"

!ifndef BUILD_UNINSTALLER
  !include nsDialogs.nsh
  !define IMAGES "${PROJECT_DIR}\natif\installateur"
  !define FOND "161718"
  !define MUI_CUSTOMFUNCTION_GUIINIT fenetre
  ManifestDPIAware true
  AutoCloseWindow true
  Var caseBureau
  Var caseMenu
  Var bureau
  Var menu
  Var z        ; taille de l'écran : 100, 125, 150...
  Var zi       ; la taille d'image la plus proche
  Var cadre    ; où la vidéo se dessine
  Var grand
  Var petit
  Var ouvrir

  !macro Px SORTIE N
    IntOp ${SORTIE} ${N} * $z
    IntOp ${SORTIE} ${SORTIE} / 100
  !macroend
  !macro Place H X Y L HT
    !insertmacro Px $R1 ${X}
    !insertmacro Px $R2 ${Y}
    !insertmacro Px $R3 ${L}
    !insertmacro Px $R4 ${HT}
    System::Call 'user32::MoveWindow(p ${H}, i R1, i R2, i R3, i R4, i 1)'
  !macroend
  !macro Texte H POLICE COULEUR
    SendMessage ${H} ${WM_SETFONT} ${POLICE} 1
    SetCtlColors ${H} ${COULEUR} ${FOND}
  !macroend
  ; Le bouton corail : un vrai bouton Windows (clavier, lecteur d'écran), avec une image et des coins ronds.
  !macro Corail IMAGE TEXTE
    GetDlgItem $R5 $HWNDPARENT 1
    SendMessage $R5 ${WM_SETTEXT} 0 "STR:${TEXTE}"
    System::Call 'user32::GetWindowLong(p R5, i -16) i .R6'
    IntOp $R6 $R6 | 0x4000080 ; BS_BITMAP, et WS_CLIPSIBLINGS sans quoi la découpe ronde est ignorée
    System::Call 'user32::SetWindowLong(p R5, i -16, i R6)'
    System::Call 'uxtheme::SetWindowTheme(p R5, w " ", w " ")'
    System::Call 'user32::LoadImage(p 0, t "$PLUGINSDIR\${IMAGE}.bmp", i 0, i 0, i 0, i 0x10) p .R7'
    SendMessage $R5 0xF7 0 $R7
    IntOp $R3 168 * $zi
    IntOp $R3 $R3 / 100
    IntOp $R4 40 * $zi
    IntOp $R4 $R4 / 100
    !insertmacro Px $R1 776
    IntOp $R1 $R1 - $R3
    IntOp $R1 $R1 - 4
    !insertmacro Px $R2 478
    IntOp $R8 $R3 + 8
    IntOp $R9 $R4 + 8
    System::Call 'user32::MoveWindow(p R5, i R1, i R2, i R8, i R9, i 1)'
    IntOp $R8 $R3 + 5
    IntOp $R9 $R4 + 5
    !insertmacro Px $R6 14
    System::Call 'gdi32::CreateRoundRectRgn(i 4, i 4, i R8, i R9, i R6, i R6) p .R7'
    System::Call 'user32::SetWindowRgn(p R5, p R7, i 1)'
    ShowWindow $R5 ${SW_SHOW}
  !macroend
  !macro Taille N
    ${if} $zi == ${N}
      File /oname=$PLUGINSDIR\installer.bmp "${IMAGES}\installer-${N}.bmp"
      File /oname=$PLUGINSDIR\ouvrir.bmp "${IMAGES}\ouvrir-${N}.bmp"
    ${endif}
  !macroend
  !macro Cache ID
    GetDlgItem $0 $HWNDPARENT ${ID}
    ShowWindow $0 ${SW_HIDE}
    System::Call 'user32::MoveWindow(p r0, i -2000, i 0, i 10, i 10, i 0)'
  !macroend
  !macro Case VARIABLE NOM X L ETAT CLIC
    ${NSD_CreateCheckbox} 0 0 10 10 "${NOM}"
    Pop ${VARIABLE}
    System::Call 'uxtheme::SetWindowTheme(p ${VARIABLE}, w "DarkMode_Explorer", p 0)'
    SetCtlColors ${VARIABLE} F2F3F3 ${FOND}
    ${NSD_SetState} ${VARIABLE} ${ETAT}
    !insertmacro Place ${VARIABLE} ${X} 58 16 20
    ${NSD_CreateLabel} 0 0 10 10 "${NOM}"
    Pop $0
    !insertmacro Texte $0 $petit C2C6C8
    IntOp $R0 ${X} + 22
    !insertmacro Place $0 $R0 59 ${L} 20
    ${NSD_OnClick} $0 ${CLIC}
  !macroend
!endif

; Toujours pour la personne connectée : pas de question inutile.
!macro customInstallMode
  StrCpy $isForceCurrentInstall "1"
!macroend

; Les fonctions sont ici, car l'outil charge ses aides après ce fichier.
!macro customPageAfterChangeDir
  Function fenetre
    System::Call 'user32::GetDC(p 0) p .r0'
    System::Call 'gdi32::GetDeviceCaps(p r0, i 88) i .r1'
    System::Call 'user32::ReleaseDC(p 0, p r0)'
    IntOp $z $1 * 100
    IntOp $z $z / 96
    ; Un écran trop petit pour cette taille : la fenêtre rétrécit.
    System::Call 'user32::GetSystemMetrics(i 1) i .r1'
    IntOp $1 $1 * 100
    IntOp $1 $1 / 640
    ${if} $z > $1
      StrCpy $z $1
    ${endif}
    StrCpy $zi 200
    ${if} $z < 188
      StrCpy $zi 175
    ${endif}
    ${if} $z < 163
      StrCpy $zi 150
    ${endif}
    ${if} $z < 138
      StrCpy $zi 125
    ${endif}
    ${if} $z < 113
      StrCpy $zi 100
    ${endif}
    InitPluginsDir
    File /oname=$PLUGINSDIR\exemples.avi "${IMAGES}\exemples.avi"
    !insertmacro Taille 100
    !insertmacro Taille 125
    !insertmacro Taille 150
    !insertmacro Taille 175
    !insertmacro Taille 200
    ${if} $z < 113
      File /oname=$PLUGINSDIR\image.bmp "${IMAGES}\image-100.bmp"
    ${else}
      File /oname=$PLUGINSDIR\image.bmp "${IMAGES}\image-150.bmp"
    ${endif}
    CreateFont $grand "Segoe UI Semibold" 13 400
    CreateFont $petit "Segoe UI" 9 400

    ; La fenêtre : 800 sur 554, au milieu, barre de titre sombre.
    System::Call 'dwmapi::DwmSetWindowAttribute(p $HWNDPARENT, i 20, *i 1, i 4)'
    SetCtlColors $HWNDPARENT "" ${FOND}
    !insertmacro Px $R3 800
    !insertmacro Px $R4 554
    System::Call 'user32::GetWindowLong(p $HWNDPARENT, i -16) i .r0'
    System::Call '*(i 0, i 0, i R3, i R4) p .r1'
    System::Call 'user32::AdjustWindowRect(p r1, i r0, i 0)'
    System::Call '*$1(i .r2, i .r3, i .r4, i .r5)'
    System::Free $1
    IntOp $R3 $4 - $2
    IntOp $R4 $5 - $3
    System::Call 'user32::GetSystemMetrics(i 0) i .r0'
    System::Call 'user32::GetSystemMetrics(i 1) i .r1'
    IntOp $R1 $0 - $R3
    IntOp $R1 $R1 / 2
    IntOp $R2 $1 - $R4
    IntOp $R2 $R2 / 2
    System::Call 'user32::MoveWindow(p $HWNDPARENT, i R1, i R2, i R3, i R4, i 1)'

    ; L'habillage d'origine s'en va. Annuler et Précédent aussi : la croix suffit.
    !insertmacro Cache 2
    !insertmacro Cache 3
    !insertmacro Cache 1028
    !insertmacro Cache 1256
    !insertmacro Cache 1034
    !insertmacro Cache 1035
    !insertmacro Cache 1036
    !insertmacro Cache 1037
    !insertmacro Cache 1038
    !insertmacro Cache 1039
    !insertmacro Cache 1044
    !insertmacro Cache 1045
    !insertmacro Cache 1046
    GetDlgItem $0 $HWNDPARENT 1018
    !insertmacro Place $0 0 450 590 104

    ; L'image fixe d'abord, la vidéo par-dessus. Sans lecteur vidéo, ou si la personne a coupé les animations de Windows, l'image reste.
    System::Call 'user32::CreateWindowEx(i 0, t "STATIC", t "Exemples de montage faits avec Zapcut", i 0x5200000E, i 0, i 0, i 10, i 10, p $HWNDPARENT, p 0, p 0, p 0) p .s'
    Pop $cadre
    !insertmacro Px $R3 800
    !insertmacro Px $R4 450
    System::Call 'user32::LoadImage(p 0, t "$PLUGINSDIR\image.bmp", i 0, i R3, i R4, i 0x10) p .r0'
    SendMessage $cadre 0x172 0 $0
    !insertmacro Place $cadre 0 0 800 450
    StrCpy $1 1
    System::Call 'user32::SystemParametersInfo(i 0x1042, i 0, *i .r1, i 0)'
    ${if} $1 <> 0
      System::Call 'winmm::mciSendString(t `open "$PLUGINSDIR\exemples.avi" type avivideo alias zapcut parent $cadre style 1073741824`, t .r7, i 130, p 0) i .r0'
      ${if} $0 = 0
        !insertmacro Px $R3 800
        !insertmacro Px $R4 450
        System::Call 'winmm::mciSendString(t `put zapcut window at 0 0 $R3 $R4`, t .r7, i 130, p 0)'
        System::Call 'winmm::mciSendString(t `play zapcut repeat`, t .r7, i 130, p 0)'
      ${endif}
    ${endif}
  FunctionEnd

  ; Première installation : les deux icônes. Ensuite : ce que la personne a gardé.
  Function pageDepart
    ${if} ${isUpdated}
      Abort
    ${endif}
    ${if} $bureau == ""
      StrCpy $bureau ${BST_CHECKED}
      StrCpy $menu ${BST_CHECKED}
      ReadRegStr $0 HKCU "${INSTALL_REGISTRY_KEY}" InstallLocation
      ${if} $0 != ""
        ${ifNot} ${FileExists} "$DESKTOP\${SHORTCUT_NAME}.lnk"
          StrCpy $bureau ${BST_UNCHECKED}
        ${endif}
        ${ifNot} ${FileExists} "$SMPROGRAMS\${SHORTCUT_NAME}.lnk"
          StrCpy $menu ${BST_UNCHECKED}
        ${endif}
      ${endif}
    ${endif}
    nsDialogs::Create 1018
    Pop $0
    ${if} $0 == error
      Abort
    ${endif}
    SetCtlColors $0 "" ${FOND}
    ${NSD_CreateLabel} 0 0 10 10 "Monte plus vite avec Zapcut bêta"
    Pop $0
    !insertmacro Texte $0 $grand F2F3F3
    !insertmacro Place $0 24 16 560 30
    ; Windows ne sait pas écrire en clair à côté d'une case : la case garde son nom pour les lecteurs d'écran, le texte est à part.
    !insertmacro Case $caseBureau "Icône sur le bureau" 24 130 $bureau clicBureau
    !insertmacro Case $caseMenu "Icône dans le menu Démarrer" 184 200 $menu clicMenu
    !insertmacro Corail installer "Installer"
    ${NSD_SetFocus} $R5
    nsDialogs::Show
  FunctionEnd
  Function clicBureau
    Pop $0
    SendMessage $caseBureau ${BM_CLICK} 0 0
  FunctionEnd
  Function clicMenu
    Pop $0
    SendMessage $caseMenu ${BM_CLICK} 0 0
  FunctionEnd
  Function quitterDepart
    ${NSD_GetState} $caseBureau $bureau
    ${NSD_GetState} $caseMenu $menu
  FunctionEnd
  Page custom pageDepart quitterDepart

  Function progression
    GetDlgItem $0 $HWNDPARENT 1
    ShowWindow $0 ${SW_HIDE}
    FindWindow $9 "#32770" "" $HWNDPARENT
    SetCtlColors $9 "" ${FOND}
    !insertmacro Place $9 0 450 800 104
    GetDlgItem $0 $9 1027
    ShowWindow $0 ${SW_HIDE}
    GetDlgItem $0 $9 1016
    ShowWindow $0 ${SW_HIDE}
    GetDlgItem $0 $9 1006
    SendMessage $0 ${WM_SETTEXT} 0 "STR:Installation de Zapcut bêta"
    !insertmacro Texte $0 $grand F2F3F3
    !insertmacro Place $0 24 16 560 30
    GetDlgItem $0 $9 1004
    System::Call 'uxtheme::SetWindowTheme(p r0, w " ", w " ")'
    System::Call 'user32::GetWindowLong(p r0, i -20) i .r1'
    IntOp $1 $1 & 0xFFFDFDFF
    System::Call 'user32::SetWindowLong(p r0, i -20, i r1)'
    System::Call 'user32::GetWindowLong(p r0, i -16) i .r1'
    IntOp $1 $1 & 0xFF7FFFFF
    IntOp $1 $1 | 1
    System::Call 'user32::SetWindowLong(p r0, i -16, i r1)'
    System::Call 'user32::SetWindowPos(p r0, p 0, i 0, i 0, i 0, i 0, i 0x37)'
    SendMessage $0 0x409 0 0x4E6FFF
    SendMessage $0 0x2001 0 0x2F2D2B
    !insertmacro Place $0 24 64 752 6
  FunctionEnd
  !define MUI_PAGE_CUSTOMFUNCTION_SHOW progression
!macroend

!macro customFinishPage
  Function pageFin
    nsDialogs::Create 1018
    Pop $0
    ${if} $0 == error
      Abort
    ${endif}
    SetCtlColors $0 "" ${FOND}
    StrCpy $ouvrir 1
    ${NSD_CreateLabel} 0 0 10 10 "Zapcut bêta est prêt"
    Pop $0
    !insertmacro Texte $0 $grand F2F3F3
    !insertmacro Place $0 24 16 440 30
    ${NSD_CreateLabel} 0 0 10 10 "Pour découvrir, commence par l'exemple."
    Pop $0
    !insertmacro Texte $0 $petit C2C6C8
    !insertmacro Place $0 24 59 440 20
    ${NSD_CreateButton} 0 0 10 10 "Fermer"
    Pop $0
    System::Call 'uxtheme::SetWindowTheme(p r0, w "DarkMode_Explorer", p 0)'
    SendMessage $0 ${WM_SETFONT} $petit 1
    SetCtlColors $0 "" ${FOND}
    !insertmacro Place $0 482 32 100 40
    ${NSD_OnClick} $0 clicFermer
    !insertmacro Corail ouvrir "Ouvrir Zapcut"
    ${NSD_SetFocus} $R5
    nsDialogs::Show
  FunctionEnd
  Function clicFermer
    Pop $0
    StrCpy $ouvrir 0
    SendMessage $HWNDPARENT ${WM_COMMAND} 1 0
  FunctionEnd
  Function quitterFin
    ${if} $ouvrir = 1
      StrCpy $1 ""
      ${if} ${isUpdated}
        StrCpy $1 "--updated"
      ${endif}
      HideWindow
      ${StdUtils.ExecShellAsUser} $0 "$launchLink" "open" "$1"
    ${endif}
  FunctionEnd
  Page custom pageFin quitterFin
!macroend

; Applique le choix. Une mise à jour ou une installation silencieuse n'y passe pas : elle garde les icônes telles quelles.
!macro customInstall
  ${if} $bureau != ""
    ${if} $bureau == ${BST_CHECKED}
      ${ifNot} ${FileExists} "$newDesktopLink"
        CreateShortCut "$newDesktopLink" "$appExe" "" "$appExe" 0 "" "" "${APP_DESCRIPTION}"
        WinShell::SetLnkAUMI "$newDesktopLink" "${APP_ID}"
      ${endif}
    ${else}
      WinShell::UninstShortcut "$newDesktopLink"
      Delete "$newDesktopLink"
    ${endif}
    ${if} $menu == ${BST_CHECKED}
      ${ifNot} ${FileExists} "$newStartMenuLink"
        CreateShortCut "$newStartMenuLink" "$appExe" "" "$appExe" 0 "" "" "${APP_DESCRIPTION}"
        WinShell::SetLnkAUMI "$newStartMenuLink" "${APP_ID}"
      ${endif}
      StrCpy $launchLink "$newStartMenuLink"
    ${else}
      WinShell::UninstShortcut "$newStartMenuLink"
      Delete "$newStartMenuLink"
      StrCpy $launchLink "$appExe"
    ${endif}
    ClearErrors
    System::Call 'Shell32::SHChangeNotify(i 0x8000000, i 0, i 0, i 0)'
  ${endif}
!macroend
