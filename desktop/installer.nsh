; Installateur Zapcut : clair, court, en français.
!define MUI_BGCOLOR "FFFFFF"
!define MUI_TEXTCOLOR "0C2A2E"

!ifndef BUILD_UNINSTALLER
  !define MUI_FINISHPAGE_TITLE "Zapcut est installé"
  !define MUI_FINISHPAGE_TITLE_3LINES
  !define MUI_FINISHPAGE_TEXT "Tu le retrouveras sur ton bureau et dans le menu Démarrer.$\r$\n$\r$\nPour ton premier montage :$\r$\n$\r$\n1. Ajoute tes vidéos.$\r$\n2. Clique sur « Couper les silences » ou « Montage automatique ».$\r$\n3. Exporte.$\r$\n$\r$\nZapcut te préviendra quand une mise à jour sort."
  !define MUI_FINISHPAGE_RUN_TEXT "Ouvrir Zapcut maintenant"
!endif

!macro customWelcomePage
  !define MUI_WELCOMEPAGE_TITLE "Monte plus vite"
  !define MUI_WELCOMEPAGE_TITLE_3LINES
  !define MUI_WELCOMEPAGE_TEXT "Zapcut coupe les silences, prépare une première version et pose les effets. Toi, tu affines.$\r$\n$\r$\nBon à savoir :$\r$\n$\r$\n•  L'installation ne demande pas de droits administrateur.$\r$\n•  Tes vidéos restent sur ton PC.$\r$\n•  L'IA est facultative.$\r$\n•  Tu peux désinstaller Zapcut quand tu veux depuis Windows.$\r$\n$\r$\nClique sur Suivant pour l'installer."
  !insertmacro MUI_PAGE_WELCOME
!macroend

; Toujours pour la personne connectée : pas de question inutile.
!macro customInstallMode
  StrCpy $isForceCurrentInstall "1"
!macroend

!macro customPageAfterChangeDir
  !define MUI_PAGE_HEADER_TEXT "Installation de Zapcut"
  !define MUI_PAGE_HEADER_SUBTEXT "Encore un instant, tout se met en place."
!macroend
