; Installateur de Zapcut natif : clair, court, en français, avec les icônes au choix.
!define MUI_BGCOLOR "FFFFFF"
!define MUI_TEXTCOLOR "0C2A2E"

!ifndef BUILD_UNINSTALLER
  !include nsDialogs.nsh
  !define MUI_FINISHPAGE_TITLE "Zapcut est installé"
  !define MUI_FINISHPAGE_TEXT "Au premier lancement, Zapcut te guide pour ton premier montage."
  !define MUI_FINISHPAGE_RUN_TEXT "Ouvrir Zapcut maintenant"
  Var caseBureau
  Var caseMenu
  Var bureau
  Var menu
!endif

!macro customWelcomePage
  !define MUI_WELCOMEPAGE_TITLE "Monte plus vite"
  !define MUI_WELCOMEPAGE_TEXT "Zapcut coupe les silences, prépare une première version et pose les effets. Toi, tu affines.$\r$\n$\r$\nBon à savoir :$\r$\n$\r$\n•  L'installation ne demande pas de droits administrateur.$\r$\n•  Tes vidéos restent sur ton PC.$\r$\n•  L'IA est facultative.$\r$\n•  Tu peux désinstaller Zapcut quand tu veux depuis Windows.$\r$\n$\r$\nClique sur Suivant pour l'installer."
  !insertmacro MUI_PAGE_WELCOME
!macroend

; Toujours pour la personne connectée : pas de question inutile.
!macro customInstallMode
  StrCpy $isForceCurrentInstall "1"
!macroend

; Les fonctions sont ici, car l'outil charge ses aides après ce fichier.
!macro customPageAfterChangeDir
  ; Première installation : les deux icônes. Ensuite : ce que la personne a gardé.
  Function pageIcones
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
    !insertmacro MUI_HEADER_TEXT "Où veux-tu tes icônes ?" "Tu pourras les enlever ou les déplacer quand tu veux."
    nsDialogs::Create 1018
    Pop $0
    ${if} $0 == error
      Abort
    ${endif}
    ${NSD_CreateCheckbox} 0 12u 100% 14u "Mettre une icône sur le &bureau"
    Pop $caseBureau
    ${NSD_SetState} $caseBureau $bureau
    ${NSD_CreateCheckbox} 0 34u 100% 14u "Mettre une icône dans le menu &Démarrer"
    Pop $caseMenu
    ${NSD_SetState} $caseMenu $menu
    ${NSD_CreateLabel} 0 62u 100% 24u "Zapcut s'installe pour toi seulement, sans droits administrateur."
    Pop $0
    ${NSD_SetFocus} $caseBureau
    nsDialogs::Show
  FunctionEnd
  Function quitterIcones
    ${NSD_GetState} $caseBureau $bureau
    ${NSD_GetState} $caseMenu $menu
  FunctionEnd
  Page custom pageIcones quitterIcones
  !define MUI_PAGE_HEADER_TEXT "Installation de Zapcut"
  !define MUI_PAGE_HEADER_SUBTEXT "Encore un instant, tout se met en place."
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
