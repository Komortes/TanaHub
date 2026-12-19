!macro NSIS_HOOK_POSTINSTALL
  ReadEnvStr $0 "TANAHUB_DATA_DIRECTORY"
  FileOpen $1 "$INSTDIR\probe.txt" w
  FileWriteUTF16LE $1 'dir=$0$\r$\nmode=$UpdateMode, passive=$PassiveMode$\r$\n'
  StrCpy $CMDLINE '$CMDLINE --tanahub-update-profile="$0."'
  ${GetOptions} $CMDLINE "/ARGS" $R0
  FileWriteUTF16LE $1 'new=$CMDLINE$\r$\nargs=$R0$\r$\n'
  FileClose $1
!macroend
